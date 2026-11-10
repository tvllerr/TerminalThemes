// Which Windows Terminal profiles have the weather, and switching it on and off for one of them.
// "On" means the profile's command line starts with our launcher:  "...\TerminalThemesTab.exe" <the profile's own command>
// Only that profile's "commandline", "opacity" and "useAcrylic" are ever touched (see Wt.cs); the rest of settings.json stays as it is.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;

static class Wt
{
    public const string TabExe = "TerminalThemesTab.exe";
    /* the launcher's name while the app was called Terminal Weather: a profile that still starts through it counts as ours */
    public const string OldTabExe = "TerminalWeatherTab.exe";
    public sealed class Install { public string Tag, Name, File; }
    public sealed class Profile { public string Tag, Install, Guid, Name, Why; public bool On, Can, Hidden; }

    static string Local { get { return Paths.Local; } }
    static readonly string[][] Known =
    {
        new[] { "stable",  "Windows Terminal",         @"Packages\Microsoft.WindowsTerminal_8wekyb3d8bbwe\LocalState\settings.json",        "Microsoft.WindowsTerminal_" },
        new[] { "preview", "Windows Terminal Preview", @"Packages\Microsoft.WindowsTerminalPreview_8wekyb3d8bbwe\LocalState\settings.json", "Microsoft.WindowsTerminalPreview_" },
        new[] { "canary",  "Windows Terminal Canary",  @"Packages\Microsoft.WindowsTerminalCanary_8wekyb3d8bbwe\LocalState\settings.json",  "Microsoft.WindowsTerminalCanary_" },
        new[] { "plain",   "Windows Terminal (zip)",   @"Microsoft\Windows Terminal\settings.json",                                         null },
    };

    /* every Windows Terminal on this PC that has a settings file */
    public static List<Install> Installs()
    {
        var o = new List<Install>();
        foreach (string[] k in Known) { string f = Path.Combine(Local, k[2]); if (File.Exists(f)) o.Add(new Install { Tag = k[0], Name = k[1], File = f }); }
        return o;
    }

    /* the settings file of the Windows Terminal that owns this window */
    public static string SettingsFor(IntPtr window)
    {
        string exe = "";
        try { uint pid; N.GetWindowThreadProcessId(window, out pid); exe = Process.GetProcessById((int)pid).MainModule.FileName; } catch { }
        foreach (string[] k in Known) if (k[3] != null && exe.IndexOf(k[3], StringComparison.OrdinalIgnoreCase) >= 0) return Path.Combine(Local, k[2]);
        string plain = Path.Combine(Local, Known[3][2]);
        if (exe.Length > 0 && exe.IndexOf("WindowsApps", StringComparison.OrdinalIgnoreCase) < 0 && File.Exists(plain)) return plain;
        List<Install> all = Installs();
        return all.Count > 0 ? all[0].File : Path.Combine(Local, Known[0][2]);
    }

    public static bool Windows11
    {
        get
        {
            try { return int.Parse((string)Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentBuildNumber", "22000")) >= 22000; }
            catch { return true; }
        }
    }

    /* ---- reading ---- */

    static object Get(Dictionary<string, object> d, string k) { object v; return d != null && d.TryGetValue(k, out v) ? v : null; }
    static double Num(object v, double def) { try { return v == null ? def : Convert.ToDouble(v, System.Globalization.CultureInfo.InvariantCulture); } catch { return def; } }

    static string ReadText(string file, out bool bom)
    {
        byte[] b = null;
        for (int i = 0; ; i++) { try { b = File.ReadAllBytes(file); break; } catch (IOException) { if (i > 5) throw; System.Threading.Thread.Sleep(40); } }
        bom = b.Length >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF;
        return new UTF8Encoding(false).GetString(b, bom ? 3 : 0, b.Length - (bom ? 3 : 0));
    }

    /* the profile list and the shared defaults, in both layouts the terminal accepts */
    static List<object> Profiles(Dictionary<string, object> root, out Dictionary<string, object> defaults)
    {
        defaults = null;
        object p = Get(root, "profiles");
        var d = p as Dictionary<string, object>;
        if (d != null) { defaults = Get(d, "defaults") as Dictionary<string, object>; return (Get(d, "list") as List<object>) ?? new List<object>(); }
        return (p as List<object>) ?? new List<object>();
    }

    static Dictionary<string, object> Find(List<object> list, string guid)
    {
        if (guid != null) foreach (object o in list) { var p = o as Dictionary<string, object>; if (p != null && string.Equals(Get(p, "guid") as string, guid, StringComparison.OrdinalIgnoreCase)) return p; }
        return null;
    }

    /* is this command line one of ours?  "<somewhere>\TerminalThemesTab.exe" <rest>  (or the launcher's old name) */
    public static bool IsWrapped(string cmd, out string launcher, out string rest)
    {
        launcher = rest = null;
        if (cmd == null || !cmd.StartsWith("\"")) return false;
        int q = cmd.IndexOf('"', 1); if (q < 0) return false;
        string exe = cmd.Substring(1, q - 1);
        if (!exe.EndsWith("\\" + TabExe, StringComparison.OrdinalIgnoreCase) && !exe.EndsWith("\\" + OldTabExe, StringComparison.OrdinalIgnoreCase)) return false;
        launcher = exe; rest = cmd.Substring(q + 1).Trim();
        return true;
    }

    /* a weather profile whose Linux system should open in its home folder:  "<launcher>" --wsl-home wsl.exe ...  (the launcher adds --cd "~" when it runs) */
    public const string WslHome = "--wsl-home ";
    /* the profile's own command, without that mark */
    public static string Unmark(string rest) { return rest != null && rest.StartsWith(WslHome) ? rest.Substring(WslHome.Length).TrimStart() : rest; }

    static string Launcher { get { return Path.Combine(Paths.App, TabExe); } }
    static string Wrap(string cmd) { return "\"" + Launcher + "\" " + cmd; }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern uint GetLongPathNameW(string shortPath, StringBuilder longPath, uint size);
    static string Long(string p) { try { var s = new StringBuilder(1024); uint n = GetLongPathNameW(p, s, 1024); return n > 0 && n < 1024 ? s.ToString() : p; } catch { return p; } }

    /* is this copy running from a temporary folder (opened from inside a zip)?  Profiles must never point at a launcher there */
    public const string TemporaryNote = "Terminal Themes is running from a temporary folder (opened from inside a zip?). Extract the whole folder somewhere permanent first, then switch it on.";
    public static bool Temporary
    {
        get
        {
            try
            {
                string app = Long(Path.GetFullPath(Paths.App)).TrimEnd('\\') + "\\", tmp = Long(Path.GetFullPath(Path.GetTempPath())).TrimEnd('\\') + "\\";
                return app.StartsWith(tmp, StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }
    }

    /* ---- WSL ---- */

    /* the Linux systems installed for this user; tests replace this */
    public static Func<List<string>> Distros = RegisteredDistros;
    static List<string> RegisteredDistros()
    {
        var o = new List<string>();
        try
        {
            using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Lxss"))
                if (k != null) foreach (string s in k.GetSubKeyNames()) using (var d = k.OpenSubKey(s)) { string n = d == null ? null : d.GetValue("DistributionName") as string; if (!string.IsNullOrEmpty(n)) o.Add(n); }
        }
        catch { return new List<string>(); }
        return o;
    }

    /* the guid Windows Terminal gives a profile its own makers (Linux, Azure, PowerShell) make: a name-based (version 5) guid of the profile's
       first name as UTF-16 text, in the terminal's profile namespace. ("Ubuntu" gives {2c4de342-38b7-51cf-b940-2309a097f518}.) */
    public static Guid GeneratedGuid(string name) { return V5(new Guid("2bde4a90-d05f-401c-9492-e40884ead1d8"), Encoding.Unicode.GetBytes(name)); }
    static Guid V5(Guid ns, byte[] name)
    {
        byte[] n = Order(ns.ToByteArray()), all = new byte[16 + name.Length];
        n.CopyTo(all, 0); name.CopyTo(all, 16);
        byte[] h; using (var sha = System.Security.Cryptography.SHA1.Create()) h = sha.ComputeHash(all);
        var g = new byte[16]; Array.Copy(h, g, 16);
        g[6] = (byte)((g[6] & 0x0F) | 0x50); g[8] = (byte)((g[8] & 0x3F) | 0x80);
        return new Guid(Order(g));
    }
    /* .NET keeps a guid's first three fields little-endian; the standard byte order is big-endian. Swapping them goes both ways. */
    static byte[] Order(byte[] b)
    {
        var o = (byte[])b.Clone();
        Array.Reverse(o, 0, 4); Array.Reverse(o, 4, 2); Array.Reverse(o, 6, 2);
        return o;
    }

    /* is this command wsl.exe itself (any folder or none)?  Also gives its first word and the rest */
    public static bool IsWsl(string cmd, out string first, out string args)
    {
        first = args = "";
        if (cmd == null) return false;
        string c = cmd.TrimStart(), bare; int end;
        if (c.StartsWith("\"")) { end = c.IndexOf('"', 1); end = end < 0 ? c.Length : end + 1; bare = c.Substring(1, end - 1).TrimEnd('"'); }
        else { end = 0; while (end < c.Length && c[end] != ' ' && c[end] != '\t') end++; bare = c.Substring(0, end); }
        first = c.Substring(0, end); args = c.Substring(end).Trim();
        string file = bare.Substring(bare.LastIndexOfAny(new[] { '\\', '/' }) + 1);
        return string.Equals(file, "wsl", StringComparison.OrdinalIgnoreCase) || string.Equals(file, "wsl.exe", StringComparison.OrdinalIgnoreCase);
    }

    /* the folder a profile starts in, as far as settings.json tells: its own, else the shared defaults', else the one the terminal gives its own Linux profiles */
    static string StartDir(Dictionary<string, object> p, Dictionary<string, object> defs)
    {
        if (p != null && p.ContainsKey("startingDirectory")) return p["startingDirectory"] as string;
        if (defs != null && defs.ContainsKey("startingDirectory")) return defs["startingDirectory"] as string;
        return (Get(p, "source") as string) == "Windows.Terminal.Wsl" ? "~" : null;
    }

    const string NoDistro = "The Linux system for this profile was not found. Give the profile its own command line in the terminal's settings, then switch it on.";
    const string HiddenCmd = "Another app makes this profile, so its command is hidden. Duplicate it in the terminal's settings and switch on the copy.";

    /* what goes after our launcher when this profile is switched on; null (and why) when it cannot be switched on.
       The terminal turns a starting folder into wsl.exe --cd only while wsl.exe is the command itself, so behind our launcher that has to be done another way. */
    static string OnCommand(Dictionary<string, object> p, Dictionary<string, object> defs, out string why)
    {
        why = null;
        string own = (Get(p, "commandline") as string) ?? DefaultCommand(p), first, args;
        if (own == null) { why = (Get(p, "source") as string) == "Windows.Terminal.Wsl" ? NoDistro : HiddenCmd; return null; }
        if (!IsWsl(own, out first, out args) || args.IndexOf("--cd", StringComparison.Ordinal) >= 0) return own;
        int t = args.IndexOf('~');
        if (t >= 0 && (t + 1 == args.Length || args[t + 1] == ' ')) return own;              /* a ~ of its own on the command line: wsl.exe already starts at home */
        string sd = StartDir(p, defs);
        if (sd == "~") return WslHome + own;
        if (sd != null && (sd.StartsWith("~") || (sd.StartsWith("/") && !sd.StartsWith("//"))))
        {
            why = "This profile starts in a Linux folder (" + sd + "). Windows Terminal only allows that when the command is wsl.exe itself, so the theme cannot be added. Set its starting directory to ~ or to a Windows-style path and try again.";
            return null;
        }
        return own;                                                                          /* a Windows folder: the launcher passes it on to wsl.exe as it is */
    }

    /* what the terminal runs for a profile that has no "commandline" of its own; null when only the terminal knows */
    static string DefaultCommand(Dictionary<string, object> p)
    {
        string guid = ((Get(p, "guid") as string) ?? "").ToLowerInvariant(), source = Get(p, "source") as string, name = Get(p, "name") as string;
        if (guid == "{61c54bbd-c2c6-5271-96e7-009a87ff44bf}") return @"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe";
        if (guid == "{0caa0dad-35be-5f56-a8ff-afceeeaa6101}") return @"%SystemRoot%\System32\cmd.exe";
        if (source == "Windows.Terminal.Wsl")
        {
            /* the profile's name may have been changed: trust only a name that is installed, or the installed system the terminal made this profile for */
            List<string> all = null; try { all = Distros(); } catch { }
            if (all == null) all = new List<string>();
            string d = null; Guid g;
            foreach (string x in all) if (d == null && string.Equals(x, name, StringComparison.OrdinalIgnoreCase)) d = x;
            if (d == null && Guid.TryParse(guid, out g)) foreach (string x in all) if (d == null && GeneratedGuid(x) == g) d = x;
            return d != null && d.IndexOfAny(new[] { ' ', '"' }) < 0 ? "wsl.exe -d " + d : null;
        }
        if (source == "Windows.Terminal.PowershellCore") return "pwsh.exe";
        return null;
    }

    public static List<Profile> List() { return List(null); }

    /* the same, and the names of terminals whose settings could not be read go into unread */
    public static List<Profile> List(List<string> unread)
    {
        var o = new List<Profile>();
        foreach (Install ins in Installs())
        {
            try
            {
                bool bom; Dictionary<string, object> defs;
                foreach (object x in Profiles(Jsonc.Parse(ReadText(ins.File, out bom)) as Dictionary<string, object>, out defs))
                {
                    var p = x as Dictionary<string, object>; string guid = Get(p, "guid") as string;
                    if (p == null || guid == null) continue;
                    string cmd = Get(p, "commandline") as string, exe, rest;
                    var r = new Profile { Tag = ins.Tag, Install = ins.Name, Guid = guid, Name = (Get(p, "name") as string) ?? guid, Hidden = Get(p, "hidden") is bool && (bool)Get(p, "hidden") };
                    r.On = IsWrapped(cmd, out exe, out rest);
                    string why = null; r.Can = r.On || OnCommand(p, defs, out why) != null;
                    if (!r.Can) r.Why = why;
                    o.Add(r);
                }
            }
            catch (Exception e) { Paths.Log("profiles " + ins.Tag + ": " + e.Message); if (unread != null) unread.Add(ins.Name); }
        }
        return o;
    }

    /* how see-through a profile is and what colour its background has, from the terminal's own settings */
    public static void Look(string file, string guid, out double opacity, out double r, out double g, out double b)
    {
        opacity = 0.7; r = 12; g = 12; b = 12;
        try
        {
            bool bom; Dictionary<string, object> defs;
            var root = Jsonc.Parse(ReadText(file, out bom)) as Dictionary<string, object>;
            Dictionary<string, object> p = Find(Profiles(root, out defs), guid);
            opacity = Math.Max(0, Math.Min(100, Num(Get(p, "opacity") ?? Get(defs, "opacity"), 100))) / 100;
            string hex = (Get(p, "background") ?? Get(defs, "background")) as string;                 /* a profile may set its own background colour */
            object scheme = Get(p, "colorScheme") ?? Get(defs, "colorScheme");
            var pair = scheme as Dictionary<string, object>;                                          /* { "dark": ..., "light": ... } */
            string name = pair != null ? (Get(pair, "dark") as string) : (scheme as string) ?? "Campbell";
            if (hex == null && Get(root, "schemes") is List<object>) foreach (object o in (List<object>)Get(root, "schemes"))
            {
                var sc = o as Dictionary<string, object>;
                if (sc != null && (Get(sc, "name") as string) == name) hex = Get(sc, "background") as string;
            }
            if (hex != null && hex.Length == 7 && hex[0] == '#')
            {
                r = Convert.ToInt32(hex.Substring(1, 2), 16); g = Convert.ToInt32(hex.Substring(3, 2), 16); b = Convert.ToInt32(hex.Substring(5, 2), 16);
            }
        }
        catch (Exception e) { Paths.Log("terminal settings: " + e.Message); }
    }

    /* the background colour the picker's preview should use: the first weather profile's, else the terminal's default one */
    public static string PreviewBackground(List<Profile> all)
    {
        List<Install> ins = Installs(); if (ins.Count == 0) return "#0C0C0C";
        string file = ins[0].File, guid = null;
        foreach (Profile p in all) if (p.On) { guid = p.Guid; foreach (Install i in ins) if (i.Tag == p.Tag) file = i.File; break; }
        double op, r, g, b; Look(file, guid, out op, out r, out g, out b);
        return string.Format("#{0:X2}{1:X2}{2:X2}", (int)r, (int)g, (int)b);
    }

    /* ---- changing ---- */

    static string StateFile { get { return Path.Combine(Paths.Data, "profiles.json"); } }
    static Dictionary<string, object> LoadState()
    {
        try { return new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(File.ReadAllText(StateFile)) ?? new Dictionary<string, object>(); }
        catch { return new Dictionary<string, object>(); }
    }
    static void SaveState(Dictionary<string, object> s) { File.WriteAllText(StateFile, new JavaScriptSerializer().Serialize(s)); }

    static string Literal(object v)
    {
        if (v is bool) return (bool)v ? "true" : "false";
        if (v is string) return Jsonc.Quote((string)v);
        return Num(v, 100).ToString("R", System.Globalization.CultureInfo.InvariantCulture);
    }

    /* saves the new text over the settings file: a copy of the old file is kept first, and nothing is written unless the result still reads as the same set of profiles.
       false: the terminal (or the user) changed the file since it was read, so nothing was written and the change has to be worked out again */
    static bool Save(Install ins, string before, string after, bool bom)
    {
        if (after == before) return true;
        Dictionary<string, object> d1, d2;
        int n1 = Profiles(Jsonc.Parse(before) as Dictionary<string, object>, out d1).Count, n2 = Profiles(Jsonc.Parse(after) as Dictionary<string, object>, out d2).Count;
        if (n1 != n2) throw new InvalidOperationException("The change would have damaged the settings file, so nothing was written.");
        string keep = Path.Combine(Paths.Data, "backup"); Directory.CreateDirectory(keep);
        string first = Path.Combine(keep, ins.Tag + "-settings-before-first-change.json"), last = Path.Combine(keep, ins.Tag + "-settings-before-last-change.json");
        if (!File.Exists(first)) { File.Copy(ins.File, first); Writable(first); }
        Writable(last); File.Copy(ins.File, last, true); Writable(last);   /* a copy of a read-only file is read-only too, and would block the next copy */
        byte[] text = new UTF8Encoding(false).GetBytes(after), mark = bom ? new byte[] { 0xEF, 0xBB, 0xBF } : new byte[0];
        var all = new byte[mark.Length + text.Length]; mark.CopyTo(all, 0); text.CopyTo(all, mark.Length);
        bool bom2; if (ReadText(ins.File, out bom2) != before) return false;
        WriteSettings(ins.File, all);
        return true;
    }
    static void Writable(string f) { try { if (File.Exists(f) && (File.GetAttributes(f) & FileAttributes.ReadOnly) != 0) File.SetAttributes(f, File.GetAttributes(f) & ~FileAttributes.ReadOnly); } catch { } }

    [StructLayout(LayoutKind.Sequential)]
    struct FILE_INFO { public uint attrs, c1, c2, a1, a2, w1, w2, volume, sizeHigh, sizeLow, links, idHigh, idLow; }
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetFileInformationByHandle(Microsoft.Win32.SafeHandles.SafeFileHandle h, out FILE_INFO info);
    static uint Links(string file)
    {
        try { using (var f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) { FILE_INFO i; if (GetFileInformationByHandle(f.SafeFileHandle, out i)) return i.links; } }
        catch { }
        return 1;
    }

    /* puts the new bytes in the settings file. A file that is a link (the user keeps it in a dotfiles folder) is written in place so the link survives;
       any other file gets a whole new copy swapped in, so the terminal never reads a half-written file */
    static void WriteSettings(string file, byte[] bytes)
    {
        const string Locked = "Windows Terminal's settings file is read-only or protected, so nothing was changed.";
        try
        {
            if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0 || Links(file) > 1)
            {
                for (int i = 0; ; i++)
                {
                    try
                    {
                        using (var f = new FileStream(file, FileMode.Open, FileAccess.Write, FileShare.Read)) { f.Position = 0; f.Write(bytes, 0, bytes.Length); f.SetLength(bytes.Length); f.Flush(true); }
                        return;
                    }
                    catch (IOException) { if (i >= 5) throw; System.Threading.Thread.Sleep(40); }
                }
            }
            string tmp = file + ".terminalthemes-tmp";
            try
            {
                File.WriteAllBytes(tmp, bytes);
                for (int i = 0; ; i++) { try { File.Replace(tmp, file, null); return; } catch (IOException) { if (i >= 5) throw; System.Threading.Thread.Sleep(40); } }
            }
            finally { try { if (File.Exists(tmp)) File.Delete(tmp); } catch { } }
        }
        catch (UnauthorizedAccessException) { throw new InvalidOperationException(Locked); }
    }

    public static void Switch(string tag, string guid, bool on)
    {
        if (on && Temporary) throw new InvalidOperationException(TemporaryNote);
        Install ins = null; foreach (Install i in Installs()) if (i.Tag == tag) ins = i;
        if (ins == null) throw new InvalidOperationException("That Windows Terminal is no longer installed.");
        /* the terminal may rewrite its file at any moment; when it did so while this change was being worked out, start again from what is there now */
        for (int t = 0; t < 3; t++) if (TrySwitch(ins, guid, on)) return;
        throw new InvalidOperationException("Windows Terminal's settings kept changing. Try again in a moment.");
    }

    static bool TrySwitch(Install ins, string guid, bool on)
    {
        string tag = ins.Tag;
        bool bom; string before = ReadText(ins.File, out bom), text = before;
        Dictionary<string, object> defs;
        Dictionary<string, object> p = Find(Profiles(Jsonc.Parse(text) as Dictionary<string, object>, out defs), guid);
        if (p == null) throw new InvalidOperationException("That profile is no longer in the terminal's settings.");
        Dictionary<string, object> state = LoadState();
        string key = tag + "|" + guid.ToLowerInvariant(), cmd = Get(p, "commandline") as string, exe, rest;
        bool wrapped = IsWrapped(cmd, out exe, out rest);
        var st = (Get(state, key) as Dictionary<string, object>) ?? new Dictionary<string, object>();

        if (on)
        {
            if (!wrapped)
            {
                string why, own = OnCommand(p, defs, out why);
                if (own == null) throw new InvalidOperationException(why);
                st["cmd"] = cmd != null ? "wrapped" : "added";
                if (cmd != null) st["own"] = cmd;
                text = WtEdit.Set(text, guid, "commandline", Jsonc.Quote(Wrap(own)));
            }
            else if (!string.Equals(exe, Launcher, StringComparison.OrdinalIgnoreCase)) text = WtEdit.Set(text, guid, "commandline", Jsonc.Quote(Wrap(rest)));
            /* the weather shows through the terminal's background, so the profile has to be a little see-through.
               Windows 11 can do that sharp; Windows 10 only with the blurred "acrylic" look. */
            if (Num(Get(p, "opacity") ?? Get(defs, "opacity"), 100) > 99)
            {
                st["opacity"] = Get(p, "opacity") ?? "none";
                text = WtEdit.Set(text, guid, "opacity", "70");
            }
            object acr = Get(p, "useAcrylic") ?? Get(defs, "useAcrylic"); bool want = !Windows11;
            if ((acr is bool && (bool)acr) != want)
            {
                st["useAcrylic"] = Get(p, "useAcrylic") ?? "none"; st["acrylicSet"] = want;
                text = WtEdit.Set(text, guid, "useAcrylic", want ? "true" : "false");
            }
            state[key] = st;
        }
        else
        {
            if (wrapped)
            {
                string own = Unmark(rest);
                if ((Get(st, "cmd") as string) == "added" && own == DefaultCommand(p)) text = WtEdit.Remove(text, guid, "commandline");
                else text = WtEdit.Set(text, guid, "commandline", Jsonc.Quote(own));
            }
            /* put back what we changed, unless it was changed again since */
            if (st.ContainsKey("opacity") && Num(Get(p, "opacity"), -1) == 70)
                text = (st["opacity"] as string) == "none" ? WtEdit.Remove(text, guid, "opacity") : WtEdit.Set(text, guid, "opacity", Literal(st["opacity"]));
            if (st.ContainsKey("useAcrylic") && Get(p, "useAcrylic") is bool && Get(st, "acrylicSet") is bool && (bool)Get(p, "useAcrylic") == (bool)Get(st, "acrylicSet"))
                text = (st["useAcrylic"] as string) == "none" ? WtEdit.Remove(text, guid, "useAcrylic") : WtEdit.Set(text, guid, "useAcrylic", Literal(st["useAcrylic"]));
            state.Remove(key);
        }
        if (!Save(ins, before, text, bom)) return false;
        SaveState(state);
        return true;
    }

    /* for scripts: the profile is named by its name or its guid */
    public static bool SwitchByName(string name, bool on)
    {
        try
        {
            foreach (Profile p in List())
                if (string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase) || string.Equals(p.Guid, name, StringComparison.OrdinalIgnoreCase)) { Switch(p.Tag, p.Guid, on); return true; }
            Paths.Log("no profile named " + name);
        }
        catch (Exception e) { Paths.Log("switch " + name + ": " + e.Message); }
        return false;
    }

    /* is this the old-name launcher (TerminalWeatherTab.exe) in this very folder?  This copy was updated in place, so the profile moves to the new launcher */
    static bool OldHere(string exe)
    {
        try
        {
            string full = Environment.ExpandEnvironmentVariables(exe);
            return string.Equals(Path.GetFileName(full), OldTabExe, StringComparison.OrdinalIgnoreCase)
                && string.Equals(Path.GetFullPath(Path.GetDirectoryName(full)).TrimEnd('\\'), Path.GetFullPath(Paths.App).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }

    /* the folder was moved: point weather profiles whose launcher is gone at the launcher that is here now.
       The same for a profile that still starts through this folder's launcher under its old name, even while that old file is still there */
    public static void Repair()
    {
        if (Temporary || !File.Exists(Launcher)) return;                /* never point profiles at a launcher that is about to be deleted with the temporary folder */
        foreach (Install ins in Installs())
        {
            try
            {
                bool bom; string before = ReadText(ins.File, out bom), text = before; Dictionary<string, object> defs;
                foreach (object x in Profiles(Jsonc.Parse(text) as Dictionary<string, object>, out defs))
                {
                    var p = x as Dictionary<string, object>; string guid = Get(p, "guid") as string, exe, rest;
                    if (guid == null || !IsWrapped(Get(p, "commandline") as string, out exe, out rest)) continue;
                    if (string.Equals(exe, Launcher, StringComparison.OrdinalIgnoreCase)) continue;
                    if (!OldHere(exe) && File.Exists(Environment.ExpandEnvironmentVariables(exe))) continue;
                    text = WtEdit.Set(text, guid, "commandline", Jsonc.Quote(Wrap(rest)));
                }
                if (!Save(ins, before, text, bom)) Paths.Log("repair " + ins.Tag + ": the settings changed meanwhile; the next start repairs");
            }
            catch (Exception e) { Paths.Log("repair " + ins.Tag + ": " + e.Message); }
        }
    }

    /* switch every weather profile off; returns how many there were */
    public static int RemoveAll() { return RemoveAll(null); }

    /* the same; failed gets the profiles that could not be switched off, and the terminals whose settings could not be read */
    public static int RemoveAll(List<string> failed)
    {
        int n = 0; var unread = new List<string>();
        foreach (Profile p in List(unread)) if (p.On)
        {
            try { Switch(p.Tag, p.Guid, false); n++; }
            catch (Exception e) { Paths.Log("remove " + p.Name + ": " + e.Message); if (failed != null) failed.Add(p.Name); }
        }
        if (failed != null) foreach (string u in unread) failed.Add(u + " (settings could not be read)");
        return n;
    }
}
