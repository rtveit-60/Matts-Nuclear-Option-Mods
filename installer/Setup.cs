using System; using System.Collections.Generic; using System.Diagnostics; using System.Drawing; using System.IO; using System.IO.Compression; using System.Linq; using System.Reflection; using System.Security.Cryptography; using System.Text.RegularExpressions; using System.Threading; using System.Windows.Forms; using Microsoft.Win32;

// One mod inside this setup. The list comes from the embedded "mods.txt", so the same code makes the full installer and each standalone.
class Mod
{
    public string Id, Name, Version, Folder, Dll, Pack, PackPrefix; public long Size;
    public string Label { get { return Name + " " + Version + (Size > 5000000 ? " (" + Size / 1000000 + " MB)" : ""); } }
}

// Puts the chosen mods into Nuclear Option, with the loaders they need when those are missing, and takes them out again.
static class Setup
{
    public const string Build = "11f64f2adfb3"; // the game version the mods were tested on
    const string ReadMe = "READ ME.txt", OldReadMe = "READ ME - testers.txt", Licences = "Licences.txt";
    public static readonly Mod[] Mods = Text("mods.txt").Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(l => l.Split('|')).Select(p => new Mod { Id = p[0], Name = p[1], Version = p[2], Folder = p[3], Dll = p[4], Pack = p[5], PackPrefix = p[6], Size = long.Parse(p[7]) }).ToArray();
    public static readonly string Title = Text("title.txt").Trim(), Notice = Text("notice.txt").Trim(); // the notice the game's licence asks every mod to show
    public class Stop : Exception { public Stop(string m) : base(m) { } }
    static Stream Res(string n) { var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(n); if (s == null) throw new Stop("This setup file is damaged. Download it again."); return s; }
    static string Text(string n) { using (var r = new StreamReader(Res(n))) return r.ReadToEnd(); }
    static string Hash(Stream s) { using (var h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(s)).Replace("-", ""); }
    static bool Same(string a, string b) { return a.Equals(b, StringComparison.OrdinalIgnoreCase); }

    public static bool IsGame(string g) { try { return !string.IsNullOrWhiteSpace(g) && File.Exists(Path.Combine(g, "NuclearOption.exe")) && Directory.Exists(Path.Combine(g, "NuclearOption_Data")); } catch { return false; } }
    public static string Find()
    {
        var roots = new List<string>();
        foreach (var k in new[] { @"HKEY_CURRENT_USER\Software\Valve\Steam|SteamPath", @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam|InstallPath" }) { var p = k.Split('|'); try { var v = Registry.GetValue(p[0], p[1], null) as string; if (v != null) roots.Add(v.Replace('/', '\\')); } catch { } }
        foreach (var r in roots.ToArray()) try { var f = Path.Combine(r, "steamapps", "libraryfolders.vdf"); if (File.Exists(f)) foreach (Match m in Regex.Matches(File.ReadAllText(f), "\"path\"\\s+\"([^\"]+)\"")) roots.Add(m.Groups[1].Value.Replace("\\\\", "\\")); } catch { }
        foreach (var r in roots) { var g = Path.Combine(r, "steamapps", "common", "Nuclear Option"); if (IsGame(g)) return g; }
        return "";
    }
    static void Check(string g, Mod[] mods)
    {
        if (mods.Length == 0) throw new Stop("Nothing is ticked. Tick at least one mod.");
        if (!IsGame(g)) throw new Stop("Nuclear Option is not in this folder. Choose the folder that holds NuclearOption.exe.");
        if (Process.GetProcessesByName("NuclearOption").Length > 0) throw new Stop("Nuclear Option is running. Close it and try again.");
    }
    static void Put(string res, string to, Action<string> say)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(to)); var tmp = to + ".new"; string want, got;
        try
        {
            using (var i = Res(res)) using (var o = File.Create(tmp)) i.CopyTo(o, 1 << 20); using (var i = Res(res)) want = Hash(i); using (var o = File.OpenRead(tmp)) got = Hash(o);
            if (want != got) throw new Stop("A file was not written correctly: " + to); if (File.Exists(to)) File.Delete(to); File.Move(tmp, to);
        }
        finally { if (File.Exists(tmp)) File.Delete(tmp); }
        say("  " + Path.GetFileName(to));
    }
    static bool IsPack(Mod m, string f) { var n = Path.GetFileName(f); return m.PackPrefix != "" && n.StartsWith(m.PackPrefix, StringComparison.OrdinalIgnoreCase) && n.EndsWith(".nobp", StringComparison.OrdinalIgnoreCase); }
    static bool Belongs(Mod m, string f) { return Same(Path.GetFileName(f), m.Dll) || IsPack(m, f); }

    public static void Install(string g, Mod[] mods, Action<string> say)
    {
        Check(g, mods); g = Path.GetFullPath(g); var bep = Path.Combine(g, "BepInEx"); var core = Path.Combine(bep, "core"); var plug = Path.Combine(bep, "plugins");
        if (File.Exists(Path.Combine(core, "BepInEx.Core.dll"))) throw new Stop("This game has BepInEx 6. These mods need BepInEx 5, so nothing was changed.");
        long need = 100000000 + mods.Sum(m => m.Size) * 5 / 2; // the loader keeps an unpacked copy of each package too
        if (new DriveInfo(Path.GetPathRoot(g)).AvailableFreeSpace < need) throw new Stop("Not enough space on the drive: about " + (need / 1e9).ToString("0.0") + " GB is needed.");
        var there = Directory.Exists(plug) ? Directory.GetFiles(plug, "*", SearchOption.AllDirectories) : new string[0];
        var odd = there.Where(f => mods.Any(m => Belongs(m, f) && !Same(Path.GetDirectoryName(f), Path.Combine(plug, m.Folder)))).ToArray();
        if (odd.Length > 0) throw new Stop("Another copy of these mods is already there and would load twice. Remove it first:\r\n" + string.Join("\r\n", odd));
        var hash = Path.Combine(g, "build-hash.txt"); if (!File.Exists(hash) || File.ReadAllText(hash).Trim() != Build) say("Note: your game is a different version from the one these mods were tested on (" + Build + "). They may not work.");

        if (File.Exists(Path.Combine(core, "BepInEx.dll")) && File.Exists(Path.Combine(g, "winhttp.dll"))) say("BepInEx is already there, left as it is.");
        else
        {
            say("Adding BepInEx 5.4.23.5"); using (var z = new ZipArchive(Res("bepinex.zip"), ZipArchiveMode.Read)) foreach (var e in z.Entries)
            {
                if (e.Name == "") continue; var to = Path.GetFullPath(Path.Combine(g, e.FullName)); if (!to.StartsWith(g.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)) throw new Stop("This setup file is damaged. Download it again.");
                Directory.CreateDirectory(Path.GetDirectoryName(to)); e.ExtractToFile(to, true);
            }
        }
        if (there.Any(f => Regex.IsMatch(Path.GetFileName(f), @"^(NO)?Blueprinter.*\.dll$", RegexOptions.IgnoreCase))) say("Blueprinter is already there, left as it is."); else { say("Adding Blueprinter 2.2.2"); Put("blueprinter.dll", Path.Combine(plug, "Blueprinter", "Blueprinter_2.2.2.dll"), say); }
        foreach (var m in mods)
        {
            say("Adding " + m.Label); var dir = Path.Combine(plug, m.Folder);
            if (m.Pack != "") Put(m.Id + ".nobp", Path.Combine(dir, m.Pack), say); Put(m.Id + ".dll", Path.Combine(dir, m.Dll), say);
            foreach (var f in Directory.GetFiles(dir)) if (IsPack(m, f) && !Same(Path.GetFileName(f), m.Pack)) { File.Delete(f); say("  older version removed: " + Path.GetFileName(f)); }
            if (File.Exists(Path.Combine(dir, OldReadMe))) File.Delete(Path.Combine(dir, OldReadMe));
            File.WriteAllText(Path.Combine(dir, ReadMe), Text(m.Id + ".txt").TrimEnd() + "\r\n\r\nNOTICE\r\n" + Notice + "\r\n"); File.WriteAllText(Path.Combine(dir, Licences), Text("licences.txt"));
        }
        say(""); say("Done. Start Nuclear Option as usual.");
    }
    public static void Remove(string g, Mod[] mods, Action<string> say)
    {
        Check(g, mods); g = Path.GetFullPath(g); var plug = Path.Combine(g, "BepInEx", "plugins"); int n = 0;
        foreach (var m in mods)
        {
            var p = Path.Combine(plug, m.Folder); if (!Directory.Exists(p)) continue; int k = 0;
            foreach (var f in Directory.GetFiles(p)) if (Belongs(m, f) || new[] { ReadMe, OldReadMe, Licences }.Any(x => Same(x, Path.GetFileName(f)))) { File.Delete(f); k++; }
            if (!Directory.EnumerateFileSystemEntries(p).Any()) Directory.Delete(p); if (k > 0) say("Removed " + m.Name); n += k;
        }
        say(n == 0 ? "Nothing to remove. Nothing was changed." : "Done. BepInEx, Blueprinter and your settings are still there.");
    }
    public static string Why(Exception e) { return e is Stop ? e.Message : e is UnauthorizedAccessException ? "Windows did not allow writing to the game folder. Right-click this setup, choose \"Run as administrator\", and try again.\r\n(" + e.Message + ")" : "It did not finish: " + e.Message; }

    [STAThread] static int Main(string[] a)
    {
        if (a.Length >= 2 && (a[0] == "/install" || a[0] == "/remove")) // for scripts: /install "game folder" ["log file" [h84,h77,infantry]]
        {
            var log = new List<string>(); int code = 0;
            try
            {
                var pick = Mods; if (a.Length > 3) { var ids = a[3].Split(','); var bad = ids.Where(i => !Mods.Any(m => m.Id == i)).ToArray(); if (bad.Length > 0) throw new Stop("Not in this setup: " + string.Join(", ", bad)); pick = Mods.Where(m => ids.Contains(m.Id)).ToArray(); }
                if (a[0] == "/install") Install(a[1], pick, log.Add); else Remove(a[1], pick, log.Add);
            }
            catch (Exception e) { log.Add(Why(e)); code = 1; }
            if (a.Length > 2) File.WriteAllLines(a[2], log); return code;
        }
        Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false); Form w = new Window();
        if (a.Length == 3 && a[0] == "/picture") w = new NoticeWindow(); // /picture "file" notice: the notice window instead
        if (a.Length >= 2 && a[0] == "/picture") { w.Show(); Application.DoEvents(); using (var b = new Bitmap(w.Width, w.Height)) { w.DrawToBitmap(b, new Rectangle(Point.Empty, w.Size)); b.Save(a[1]); } return 0; }
        Application.Run(w); return 0;
    }
}
class Window : Form
{
    TextBox path, log; Button install, remove, browse; List<CheckBox> ticks = new List<CheckBox>(); bool busy;
    public Window()
    {
        bool many = Setup.Mods.Length > 1; int y = 14;
        AutoScaleMode = AutoScaleMode.Dpi; AutoScaleDimensions = new SizeF(96, 96); Text = Setup.Title; Font = new Font("Segoe UI", 9.5f); FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false; StartPosition = FormStartPosition.CenterScreen;
        Controls.Add(new Label { Text = many ? "Tick the mods you want, then press Install. Close Nuclear Option first." : "Adds " + Setup.Mods[0].Label + " to Nuclear Option. Close the game first.", Location = new Point(16, y), Size = new Size(588, 22) }); y += 30;
        if (many) { foreach (var m in Setup.Mods) { var c = new CheckBox { Text = m.Label, Tag = m, Checked = true, Location = new Point(20, y), Size = new Size(580, 26) }; ticks.Add(c); Controls.Add(c); y += 28; } y += 8; }
        Controls.Add(new Label { Text = "Game folder", Location = new Point(16, y), AutoSize = true }); y += 22;
        path = new TextBox { Text = Setup.Find(), Location = new Point(16, y), Width = 480 }; browse = new Button { Text = "Browse...", Location = new Point(504, y - 2), Size = new Size(100, 29) }; y += 38;
        install = new Button { Text = "Install", Location = new Point(16, y), Size = new Size(140, 36) }; remove = new Button { Text = many ? "Remove ticked mods" : "Remove the mod", Location = new Point(164, y), Size = new Size(170, 36) }; y += 48;
        log = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Location = new Point(16, y), Size = new Size(588, 230), BackColor = SystemColors.Window, Text = path.Text == "" ? "The game was not found. Choose the folder that holds NuclearOption.exe." : "Game found. Ready to install." };
        var note = new LinkLabel { Text = "Unofficial community mod, not affiliated with or endorsed by Shockfront Studios Pty Ltd. Full notice", Font = new Font("Segoe UI", 8.5f), Location = new Point(16, y + 238), AutoSize = true }; note.LinkArea = new LinkArea(note.Text.Length - 11, 11);
        note.LinkClicked += (s, e) => { using (var n = new NoticeWindow()) n.ShowDialog(this); };
        ClientSize = new Size(620, y + 266); Controls.AddRange(new Control[] { path, browse, install, remove, log, note }); AcceptButton = install;
        browse.Click += (s, e) => { using (var d = new FolderBrowserDialog { Description = "Choose the folder that holds NuclearOption.exe" }) if (d.ShowDialog(this) == DialogResult.OK) path.Text = d.SelectedPath; };
        install.Click += (s, e) => Go(Setup.Install); remove.Click += (s, e) => Go(Setup.Remove); FormClosing += (s, e) => { if (busy) e.Cancel = true; };
    }
    void Lock(bool on) { busy = on; foreach (Control c in new Control[] { path, browse, install, remove }.Concat(ticks)) c.Enabled = !on; }
    void Go(Action<string, Mod[], Action<string>> job)
    {
        var mods = ticks.Count == 0 ? Setup.Mods : ticks.Where(c => c.Checked).Select(c => (Mod)c.Tag).ToArray(); Lock(true); log.Text = ""; var g = path.Text.Trim().Trim('"');
        Action<string> say = x => BeginInvoke((Action)(() => log.AppendText(x + "\r\n")));
        new Thread(() => { try { job(g, mods, say); } catch (Exception e) { say(""); say(Setup.Why(e)); } BeginInvoke((Action)(() => Lock(false))); }) { IsBackground = true }.Start();
    }
}
// The notice the game's licence asks every mod to show, in full.
class NoticeWindow : Form
{
    public NoticeWindow()
    {
        AutoScaleMode = AutoScaleMode.Dpi; AutoScaleDimensions = new SizeF(96, 96); Text = "Notice"; Font = new Font("Segoe UI", 9.5f); FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false; StartPosition = FormStartPosition.CenterParent;
        var t = new Label { Text = Setup.Notice, Font = Font, Location = new Point(16, 14), AutoSize = true, MaximumSize = new Size(488, 0) }; int h = t.GetPreferredSize(new Size(488, 0)).Height;
        var ok = new Button { Text = "Close", Location = new Point(404, h + 28), Size = new Size(100, 30), DialogResult = DialogResult.OK };
        ClientSize = new Size(520, h + 72); Controls.AddRange(new Control[] { t, ok }); AcceptButton = ok; CancelButton = ok;
    }
}
