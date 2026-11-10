// Which Windows Terminal profiles have the weather, and switching it on and off for one of them.
// "On" means the profile's command line starts with our launcher:  "...\TerminalWeatherTab.exe" <the profile's own command>
// Only that profile's "commandline", "opacity" and "useAcrylic" are ever touched (see Wt.cs); the rest of settings.json stays as it is.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

static class Wt
{
    public const string TabExe = "TerminalWeatherTab.exe";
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

    /* is this command line one of ours?  "<somewhere>\TerminalWeatherTab.exe" <rest> */
    public static bool IsWrapped(string cmd, out string launcher, out string rest)
    {
        launcher = rest = null;
        if (cmd == null || !cmd.StartsWith("\"")) return false;
        int q = cmd.IndexOf('"', 1); if (q < 0) return false;
        string exe = cmd.Substring(1, q - 1);
        if (!exe.EndsWith("\\" + TabExe, StringComparison.OrdinalIgnoreCase)) return false;
        launcher = exe; rest = cmd.Substring(q + 1).Trim();
        return true;
    }

    static string Launcher { get { return Path.Combine(Paths.App, TabExe); } }
    static string Wrap(string cmd) { return "\"" + Launcher + "\" " + cmd; }

    /* what the terminal runs for a profile that has no "commandline" of its own; null when only the terminal knows */
    static string DefaultCommand(Dictionary<string, object> p)
    {
        string guid = ((Get(p, "guid") as string) ?? "").ToLowerInvariant(), source = Get(p, "source") as string, name = Get(p, "name") as string;
        if (guid == "{61c54bbd-c2c6-5271-96e7-009a87ff44bf}") return @"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe";
        if (guid == "{0caa0dad-35be-5f56-a8ff-afceeeaa6101}") return @"%SystemRoot%\System32\cmd.exe";
        if (source == "Windows.Terminal.Wsl" && !string.IsNullOrEmpty(name) && name.IndexOfAny(new[] { ' ', '"' }) < 0) return "wsl.exe -d " + name;
        if (source == "Windows.Terminal.PowershellCore") return "pwsh.exe";
        return null;
    }

    public static List<Profile> List()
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
                    r.Can = r.On || cmd != null || DefaultCommand(p) != null;
                    if (!r.Can) r.Why = "Another app makes this profile, so its command is hidden. Duplicate it in the terminal's settings and switch on the copy.";
                    o.Add(r);
                }
            }
            catch (Exception e) { Paths.Log("profiles " + ins.Tag + ": " + e.Message); }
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

    /* saves the new text over the settings file: a copy of the old file is kept first, and nothing is written unless the result still reads as the same set of profiles */
    static void Save(Install ins, string before, string after, bool bom)
    {
        if (after == before) return;
        Dictionary<string, object> d1, d2;
        int n1 = Profiles(Jsonc.Parse(before) as Dictionary<string, object>, out d1).Count, n2 = Profiles(Jsonc.Parse(after) as Dictionary<string, object>, out d2).Count;
        if (n1 != n2) throw new InvalidOperationException("The change would have damaged the settings file, so nothing was written.");
        string keep = Path.Combine(Paths.Data, "backup"); Directory.CreateDirectory(keep);
        string first = Path.Combine(keep, ins.Tag + "-settings-before-first-change.json");
        if (!File.Exists(first)) File.Copy(ins.File, first);
        File.Copy(ins.File, Path.Combine(keep, ins.Tag + "-settings-before-last-change.json"), true);
        byte[] text = new UTF8Encoding(false).GetBytes(after), mark = bom ? new byte[] { 0xEF, 0xBB, 0xBF } : new byte[0];
        var all = new byte[mark.Length + text.Length]; mark.CopyTo(all, 0); text.CopyTo(all, mark.Length);
        string tmp = ins.File + ".terminalweather-tmp";
        File.WriteAllBytes(tmp, all);
        try { File.Replace(tmp, ins.File, null); } catch { File.Copy(tmp, ins.File, true); File.Delete(tmp); }
    }

    public static void Switch(string tag, string guid, bool on)
    {
        Install ins = null; foreach (Install i in Installs()) if (i.Tag == tag) ins = i;
        if (ins == null) throw new InvalidOperationException("That Windows Terminal is no longer installed.");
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
                string own = cmd ?? DefaultCommand(p);
                if (own == null) throw new InvalidOperationException("Another app makes this profile, so its command is hidden. Duplicate it in the terminal's settings and switch on the copy.");
                st["cmd"] = cmd != null ? "wrapped" : "added";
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
                if ((Get(st, "cmd") as string) == "added" && rest == DefaultCommand(p)) text = WtEdit.Remove(text, guid, "commandline");
                else text = WtEdit.Set(text, guid, "commandline", Jsonc.Quote(rest));
            }
            /* put back what we changed, unless it was changed again since */
            if (st.ContainsKey("opacity") && Num(Get(p, "opacity"), -1) == 70)
                text = (st["opacity"] as string) == "none" ? WtEdit.Remove(text, guid, "opacity") : WtEdit.Set(text, guid, "opacity", Literal(st["opacity"]));
            if (st.ContainsKey("useAcrylic") && Get(p, "useAcrylic") is bool && Get(st, "acrylicSet") is bool && (bool)Get(p, "useAcrylic") == (bool)Get(st, "acrylicSet"))
                text = (st["useAcrylic"] as string) == "none" ? WtEdit.Remove(text, guid, "useAcrylic") : WtEdit.Set(text, guid, "useAcrylic", Literal(st["useAcrylic"]));
            state.Remove(key);
        }
        Save(ins, before, text, bom);
        SaveState(state);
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

    /* the folder was moved: point weather profiles whose launcher is gone at the launcher that is here now */
    public static void Repair()
    {
        if (!File.Exists(Launcher)) return;
        foreach (Install ins in Installs())
        {
            try
            {
                bool bom; string before = ReadText(ins.File, out bom), text = before; Dictionary<string, object> defs;
                foreach (object x in Profiles(Jsonc.Parse(text) as Dictionary<string, object>, out defs))
                {
                    var p = x as Dictionary<string, object>; string guid = Get(p, "guid") as string, exe, rest;
                    if (guid == null || !IsWrapped(Get(p, "commandline") as string, out exe, out rest)) continue;
                    if (string.Equals(exe, Launcher, StringComparison.OrdinalIgnoreCase) || File.Exists(Environment.ExpandEnvironmentVariables(exe))) continue;
                    text = WtEdit.Set(text, guid, "commandline", Jsonc.Quote(Wrap(rest)));
                }
                Save(ins, before, text, bom);
            }
            catch (Exception e) { Paths.Log("repair " + ins.Tag + ": " + e.Message); }
        }
    }

    /* switch every weather profile off; returns how many there were */
    public static int RemoveAll()
    {
        int n = 0;
        foreach (Profile p in List()) if (p.On) { try { Switch(p.Tag, p.Guid, false); n++; } catch (Exception e) { Paths.Log("remove " + p.Name + ": " + e.Message); } }
        return n;
    }
}
