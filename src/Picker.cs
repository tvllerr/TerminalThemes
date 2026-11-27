// The picker: one window that shows picker.html in the WebView2 control that comes with Windows.
// The page and this program talk through messages inside that window; nothing listens on the network.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

static class Picker
{
    const string Title = "Terminal Themes";
    const string RuntimeUrl = "https://developer.microsoft.com/microsoft-edge/webview2/consumer/";
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, System.Text.StringBuilder s, int n);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int MessageBox(IntPtr h, string text, string caption, uint type);

    public static int Run()
    {
        bool first; var mutex = new Mutex(true, "TerminalThemes_picker", out first);
        if (!first)                                    /* already open: bring that window forward */
        {
            N.EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                if (!N.IsWindowVisible(h) || !N.Class(h).StartsWith("HwndWrapper[TerminalThemes")) return true;
                var t = new System.Text.StringBuilder(64); GetWindowText(h, t, 64);
                if (t.ToString() != Title) return true;
                if (N.IsIconic(h)) N.ShowWindow(h, 9);
                SetForegroundWindow(h); return false;
            }, IntPtr.Zero);
            return 0;
        }
        /* started from inside a zip, Windows unpacks only this exe: say so instead of failing somewhere deep in the window code */
        foreach (string f in new[] { "Microsoft.Web.WebView2.Core.dll", "Microsoft.Web.WebView2.Wpf.dll", "WebView2Loader.dll", "picker.html" })
            if (!File.Exists(Path.Combine(Paths.App, f))) { Paths.Log("picker: " + f + " is missing"); return NotAllHere(); }
        try { Wt.Repair(); } catch (Exception e) { Paths.Log("repair: " + e.Message); }
        try { RenameShortcut(); } catch (Exception e) { Paths.Log("shortcut: " + e.Message); }
        try { if (!Wt.Temporary && Xp.Load().on) { Xp.Mend(); Xp.Start(); } } catch (Exception e) { Paths.Log("explorer: " + e.Message); }   /* File Explorer is switched on but its watcher is not up, or the folder was moved */
        /* sharp on every monitor: both lines must run before the first window type loads */
        try { AppContext.SetSwitch("Switch.System.Windows.DoNotScaleForDpiChanges", false); N.SetProcessDpiAwarenessContext(new IntPtr(-4)); } catch { }
        int r;
        try { r = Show(); }
        catch (Exception e)
        {
            if (!(e is FileNotFoundException || e is FileLoadException || e is TypeLoadException || e is BadImageFormatException)) throw;
            Paths.Log("picker: " + e); return NotAllHere();
        }
        GC.KeepAlive(mutex);
        return r;
    }

    static int NotAllHere()
    {
        MessageBox(IntPtr.Zero, "Terminal Themes's files are not all here. If you opened it from inside the zip, extract the whole folder first, then start it from there.", Title, 0x30);
        return 1;
    }

    public static int RemoveAll()
    {
        var failed = new List<string>();
        int n = Wt.RemoveAll(failed);
        if (failed.Count > 0)
        {
            MessageBox(IntPtr.Zero, "Terminal Themes could not be switched off for:\n  " + string.Join("\n  ", failed) + "\n\nThose profiles still start through this folder, so keep it for now. Close Windows Terminal's settings (or make settings.json writable) and run this again.", Title, 0x30);
            return 1;
        }
        try { Xp.Off(false); } catch (Exception e) { Paths.Log("explorer off: " + e.Message); }
        try { File.Delete(Shortcut); File.Delete(OldShortcut); } catch { }
        MessageBox(IntPtr.Zero, "Terminal Themes is switched off for " + (n == 1 ? "1 profile" : n + " profiles") + ".\n\nYou can delete its folder now. Your saved look is in\n" + Paths.Data, Title, 0x40);
        return 0;
    }

    /* --uninstall: what Uninstall.cmd runs before it deletes the data folder and this folder. Every profile goes back to how it was, the Start menu
       entry of this copy goes, and no backdrop or picker of this copy keeps running (they would hold the files). Says nothing when all went well, the
       script carries on; 1 = a profile still starts through this folder, so the script must stop and delete nothing. */
    public static int Uninstall()
    {
        var failed = new List<string>();
        if (!UninstallQuiet(failed))
        {
            MessageBox(IntPtr.Zero, "Terminal Themes could not be switched off for:\n  " + string.Join("\n  ", failed) + "\n\nThose profiles still start through this folder, so nothing was deleted. Close Windows Terminal's settings (or make settings.json writable) and run Uninstall again.", Title, 0x30);
            return 1;
        }
        return 0;
    }

    public static bool UninstallQuiet(List<string> failed)
    {
        Wt.RemoveAll(failed);
        if (failed.Count > 0) return false;
        foreach (string lnk in new[] { Shortcut, OldShortcut })
            try { if (File.Exists(lnk) && PointsHere(lnk)) File.Delete(lnk); } catch (Exception e) { Paths.Log("uninstall: " + lnk + ": " + e.Message); }
        try { Xp.Off(true); } catch (Exception e) { Paths.Log("uninstall: explorer: " + e.Message); }      /* File Explorer back to normal, its watcher asked to stop */
        StopOthers();
        Xp.SolidAll();                                   /* a watcher that had to be ended the hard way could not tidy up itself */
        return true;
    }

    /* does a shortcut start something in this folder?  (a second copy of the app elsewhere keeps its own Start menu entry) */
    static bool PointsHere(string lnkPath)
    {
        Type t = Type.GetTypeFromProgID("WScript.Shell"); object shell = Activator.CreateInstance(t);
        object lnk = t.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, shell, new object[] { lnkPath });
        try
        {
            string target = lnk.GetType().InvokeMember("TargetPath", System.Reflection.BindingFlags.GetProperty, null, lnk, null) as string;
            return !string.IsNullOrEmpty(target) && SameFolder(Path.GetDirectoryName(target), Paths.App);
        }
        finally { Marshal.ReleaseComObject(lnk); Marshal.ReleaseComObject(shell); }
    }

    public static bool SameFolder(string a, string b)
    {
        if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return false;
        return string.Equals(Path.GetFullPath(a).TrimEnd('\\'), Path.GetFullPath(b).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
    }

    /* end the backdrops and the picker that run from this folder's TerminalThemes.exe; never this process, never another copy's */
    static void StopOthers()
    {
        int me = Process.GetCurrentProcess().Id; string exe = Path.Combine(Paths.App, "TerminalThemes.exe");
        foreach (Process p in Process.GetProcessesByName("TerminalThemes"))
        {
            try
            {
                if (p.Id == me || !string.Equals(Path.GetFullPath(p.MainModule.FileName), Path.GetFullPath(exe), StringComparison.OrdinalIgnoreCase)) continue;
                p.Kill(); p.WaitForExit(3000);
            }
            catch (Exception e) { Paths.Log("uninstall: process " + p.Id + ": " + e.Message); }
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static int Show()
    {
        var app = new Application();
        Rect area = SystemParameters.WorkArea;
        var win = new Window
        {
            Title = Title, Width = Math.Min(1500, area.Width - 40), Height = Math.Min(940, area.Height - 40), MinWidth = 420, MinHeight = 420,
            WindowStartupLocation = WindowStartupLocation.CenterScreen, Background = new SolidColorBrush(Color.FromRgb(0x12, 0x12, 0x11))
        };
        try { win.Icon = BitmapFrame.Create(new Uri(Path.Combine(Paths.App, "weather.ico"))); } catch { }
        bool quiet = Environment.GetEnvironmentVariable("TERMINALTHEMES_TEST_QUIET") != null;      /* the developer's own tests: open behind every other window and leave the keyboard where it is */
        if (quiet) win.ShowActivated = false;
        win.SourceInitialized += delegate                 /* dark title bar in the page's own colour (the colour needs Windows 11; older systems keep theirs) */
        {
            IntPtr h = new System.Windows.Interop.WindowInteropHelper(win).Handle; int on = 1, colour = 0x00111212;
            if (quiet)
            {
                N.SetWindowLongPtr(h, -20, (IntPtr)((long)N.GetWindowLongPtr(h, -20) | 0x08000000L));                  /* never activated by itself */
                N.SetWindowPos(h, (IntPtr)1, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);                                     /* to the bottom of the pile; no move, no size, no activate */
                IntPtr back = N.GetForegroundWindow();                                                                  /* and if it ends up in front all the same, the window that was there gets its place back at once */
                var guard = new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Send) { Interval = TimeSpan.FromMilliseconds(25) };
                guard.Tick += delegate
                {
                    IntPtr f = N.GetForegroundWindow();
                    if (f != h) { if (f != IntPtr.Zero) back = f; return; }
                    if (back != IntPtr.Zero && N.IsWindow(back)) N.SetForegroundWindow(back);
                    N.SetWindowPos(h, (IntPtr)1, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
                    Paths.Log("picker (quiet test): came to the front, sent back");
                };
                guard.Start();
            }
            N.DwmSetWindowAttribute(h, 20, ref on, 4); N.DwmSetWindowAttribute(h, 35, ref colour, 4);
        };
        var web = new WebView2 { DefaultBackgroundColor = System.Drawing.Color.FromArgb(0x12, 0x12, 0x11) };
        win.Content = web;
        win.Loaded += async delegate
        {
            try
            {
                CoreWebView2Environment env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(Paths.Data, "WebView2"), null);
                await web.EnsureCoreWebView2Async(env);
                CoreWebView2 core = web.CoreWebView2;
                core.Settings.AreDevToolsEnabled = false; core.Settings.AreDefaultContextMenusEnabled = false; core.Settings.IsStatusBarEnabled = false;
                core.Settings.AreBrowserAcceleratorKeysEnabled = false; core.Settings.IsZoomControlEnabled = false; core.Settings.IsPasswordAutosaveEnabled = false;
                core.Profile.PreferredColorScheme = CoreWebView2PreferredColorScheme.Dark;
                int pages = 0;                             /* this window shows the picker and nothing else */
                core.NavigationStarting += delegate(object s, CoreWebView2NavigationStartingEventArgs e) { if (pages++ > 0) e.Cancel = true; };
                core.NewWindowRequested += delegate(object s, CoreWebView2NewWindowRequestedEventArgs e) { e.Handled = true; };
                core.WebMessageReceived += delegate(object s, CoreWebView2WebMessageReceivedEventArgs e) { core.PostWebMessageAsJson(Answer(e.WebMessageAsJson)); };
                string page = File.ReadAllText(Path.Combine(Paths.App, "picker.html")).Replace("/*TW_DATA*/null", Json(Data()));
                web.NavigateToString(page);
            }
            catch (Exception e)
            {
                Paths.Log("picker: " + e);
                bool missing = e is WebView2RuntimeNotFoundException || e is DllNotFoundException || e is FileNotFoundException;
                MessageBox(IntPtr.Zero, missing
                    ? "Terminal Themes needs the free Microsoft Edge WebView2 Runtime to show its window. Windows 11 has it built in; on Windows 10 you can get it here:\n\n" + RuntimeUrl
                    : "The picker could not open:\n\n" + e.Message, Title, 0x30);
                win.Close();
            }
        };
        app.Run(win);
        return 0;
    }

    /* ---- what the page gets and asks for ---- */

    static string Json(object o) { return new JavaScriptSerializer().Serialize(o); }
    static object FromJson(string s) { try { return new JavaScriptSerializer().DeserializeObject(s); } catch { return null; } }
    static string ReadOr(string p, string def) { try { return File.ReadAllText(p); } catch { return def; } }

    static List<object> ProfileRows(List<Wt.Profile> all)
    {
        bool many = Wt.Installs().Count > 1; var rows = new List<object>();
        foreach (Wt.Profile p in all)
        {
            if (p.Hidden && !p.On) continue;
            rows.Add(new Dictionary<string, object> { { "tag", p.Tag }, { "guid", p.Guid }, { "name", p.Name }, { "from", many ? p.Install : "" }, { "on", p.On }, { "can", p.Can }, { "why", p.Why ?? "" } });
        }
        return rows;
    }

    static Dictionary<string, object> Data()
    {
        List<Wt.Profile> all = Wt.List();
        return new Dictionary<string, object>
        {
            { "presets", FromJson(ReadOr(Paths.Presets, "{\"presets\":[]}")) }, { "current", FromJson(Config.CurrentText()) },
            { "bg", Wt.PreviewBackground(all) }, { "profiles", ProfileRows(all) }, { "terminal", Wt.Installs().Count > 0 },
            { "win11", Wt.Windows11 }, { "shortcut", File.Exists(Shortcut) }, { "version", Paths.Version }, { "mine", MineList() }, { "explorer", Xp.Row(Xp.Load()) }, { "explorerLook", ExplorerLook() }, { "sound", SoundLoad() }
        };
    }

    /* ---- my own presets: a small file of their own in the user's data folder. presets.json (the built-in ones) is never written ---- */

    const int MineMax = 30, MineName = 28;
    static string MinePath { get { return Path.Combine(Paths.Data, "my-presets.json"); } }
    /* File Explorer's own look for the page, or null while it uses the terminal's */
    static object ExplorerLook()
    {
        try { if (Xp.Load().own && File.Exists(Paths.ExplorerLook)) return FromJson(File.ReadAllText(Paths.ExplorerLook)); } catch { }
        return null;
    }
    static bool IsNum(object v) { return v is int || v is long || v is decimal || v is double; }
    static string NameOf(object preset) { return (string)((Dictionary<string, object>)preset)["name"]; }

    /* a short list of short words (extras, colour layers); null when it is anything else */
    static List<object> Words(object v)
    {
        var e = v as System.Collections.IEnumerable; if (e == null || v is string) return null;
        var l = new List<object>();
        foreach (object o in e) { var s = o as string; if (s == null || s.Length > 24 || l.Count >= 8) return null; l.Add(s); }
        return l;
    }

    /* a preset the way the page reads it: the fields of a look and nothing else, each of the right kind. null = not a look */
    static Dictionary<string, object> Look(Dictionary<string, object> p)
    {
        if (p == null) return null;
        var o = new Dictionary<string, object>(); object v;
        string name = p.TryGetValue("name", out v) ? v as string : null;
        if (name == null) return null;
        name = System.Text.RegularExpressions.Regex.Replace(name, @"\s+", " ").Trim();
        if (name.Length == 0 || name.Length > MineName) return null;
        o["name"] = name;
        foreach (string k in new[] { "weather", "scene", "sky" }) { if (!p.TryGetValue(k, out v) || !(v is string) || ((string)v).Length > 24) return null; o[k] = v; }
        foreach (string k in new[] { "amount", "speed", "brightness", "wind" }) { if (!p.TryGetValue(k, out v) || !IsNum(v)) return null; o[k] = v; }
        List<object> extras = new List<object>(), layers = null;
        if (p.TryGetValue("extras", out v) && v != null && (extras = Words(v)) == null) return null;
        o["extras"] = extras;
        if (p.TryGetValue("tintLayers", out v) && v != null && (layers = Words(v)) == null) return null;
        if (layers != null && layers.Count > 0)            /* colour: the layers, their hue, and the rainbow. Left out = the look's own colours */
        {
            if (!p.TryGetValue("tintHue", out v) || !IsNum(v)) return null;
            o["tintLayers"] = layers; o["tintHue"] = v;
            o["rainbow"] = p.TryGetValue("rainbow", out v) && v is bool && (bool)v;
            o["rainbowSpeed"] = p.TryGetValue("rainbowSpeed", out v) && IsNum(v) ? v : 30;
        }
        return o;
    }

    public static List<string> BuiltInNames()
    {
        var names = new List<string>();
        try
        {
            var all = (Dictionary<string, object>)FromJson(ReadOr(Paths.Presets, "{}"));
            foreach (object o in (System.Collections.IEnumerable)all["presets"]) names.Add(NameOf(o));
        }
        catch { }
        return names;
    }

    /* oldest first. A missing or broken file is an empty list; an entry that is not a look is left out */
    public static List<object> MineList()
    {
        var list = new List<object>();
        var all = FromJson(ReadOr(MinePath, "[]")) as object[];
        if (all != null) foreach (object o in all)
        {
            Dictionary<string, object> p = Look(o as Dictionary<string, object>);
            if (p != null && list.Count < MineMax) list.Add(p);
        }
        return list;
    }

    static void MineWrite(List<object> list)
    {
        Directory.CreateDirectory(Paths.Data);
        string tmp = MinePath + ".tmp";
        File.WriteAllText(tmp, Json(list));
        if (File.Exists(MinePath)) File.Replace(tmp, MinePath, null); else File.Move(tmp, MinePath);
    }

    /* json = a look with a "name". Saving a name again (capitals do not count) replaces the old one */
    public static List<object> MineSave(string json, List<string> builtIn)
    {
        if (json == null || json.Length > 2000) throw new InvalidOperationException("That is not a look that can be kept.");
        Dictionary<string, object> p = Look(new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json));
        if (p == null) throw new InvalidOperationException("That is not a look that can be kept. A name can have up to " + MineName + " letters.");
        string name = (string)p["name"];
        if (builtIn.Exists(delegate(string b) { return string.Equals(b, name, StringComparison.OrdinalIgnoreCase); }))
            throw new InvalidOperationException("\"" + name + "\" is a built-in preset. Give yours another name.");
        List<object> list = MineList();
        list.RemoveAll(delegate(object q) { return string.Equals(NameOf(q), name, StringComparison.OrdinalIgnoreCase); });
        if (list.Count >= MineMax) throw new InvalidOperationException("My presets is full (" + MineMax + "). Delete one first.");
        list.Add(p); MineWrite(list);
        return list;
    }

    public static List<object> MineForget(string name)
    {
        List<object> list = MineList();
        if (list.RemoveAll(delegate(object q) { return NameOf(q) == name; }) > 0) MineWrite(list);
        return list;
    }

    /* ---- the picker's own sounds: on or off, and how loud (0..100). The file sits in a folder of its own: File Explorer's watcher
            wakes for every *.json straight in the data folder, and this one is none of its business ---- */

    const int SoundVol = 35;
    public static string SoundPath { get { return Path.Combine(Path.Combine(Paths.Data, "picker"), "sound.json"); } }
    static int Vol(object v)
    {
        double d = Convert.ToDouble(v, System.Globalization.CultureInfo.InvariantCulture);
        return double.IsNaN(d) ? SoundVol : (int)Math.Round(Math.Max(0, Math.Min(100, d)));      /* a hand-edited NaN would slip through the clamp */
    }

    /* nothing saved, a broken file, a value of the wrong kind: on and quiet */
    public static Dictionary<string, object> SoundLoad()
    {
        bool on = true; int vol = SoundVol; object v;
        var d = FromJson(ReadOr(SoundPath, "")) as Dictionary<string, object>;
        if (d != null)
        {
            if (d.TryGetValue("on", out v) && v is bool) on = (bool)v;
            if (d.TryGetValue("vol", out v) && IsNum(v)) vol = Vol(v);
        }
        return new Dictionary<string, object> { { "on", on }, { "vol", vol } };
    }

    /* body = { on, vol }, either of them. Only these two are ever written, each of the right kind */
    public static Dictionary<string, object> SoundSave(object body)
    {
        var b = body as Dictionary<string, object>; object v;
        if (b == null) throw new InvalidOperationException("?");
        Dictionary<string, object> s = SoundLoad();
        if (b.TryGetValue("on", out v) && v is bool) s["on"] = v;
        if (b.TryGetValue("vol", out v) && IsNum(v)) s["vol"] = Vol(v);
        Directory.CreateDirectory(Path.GetDirectoryName(SoundPath));
        string tmp = SoundPath + ".tmp";
        File.WriteAllText(tmp, Json(s));
        if (File.Exists(SoundPath)) File.Replace(tmp, SoundPath, null); else File.Move(tmp, SoundPath);
        return s;
    }

    /* terminal windows that show the weather right now */
    static int OpenCount()
    {
        int n = 0;
        try
        {
            foreach (string dir in Directory.GetDirectories(Paths.Run)) foreach (string f in Directory.GetFiles(dir, "*.pid"))
            {
                int pid; bool alive = false;
                if (int.TryParse(Path.GetFileNameWithoutExtension(f), out pid)) { try { alive = !Process.GetProcessById(pid).HasExited; } catch { } }
                if (alive) { n++; break; }
            }
        }
        catch { }
        return n;
    }

    /* a look (JSON text of one object) into its file, swapped in whole: a backdrop may be reading the file this very moment */
    public static void WriteLook(string path, string text)
    {
        var look = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(text);        /* throws on anything that is not a JSON object */
        if (look == null) throw new InvalidOperationException("?");
        string tmp = path + ".tmp";
        File.WriteAllText(tmp, Json(look));
        for (int i = 0; ; i++)
        {
            try { if (File.Exists(path)) File.Replace(tmp, path, null); else File.Move(tmp, path); break; }
            catch (IOException) { if (i >= 5) { try { File.Delete(tmp); } catch { } throw; } Thread.Sleep(40); }
        }
    }

    static string Answer(string message)
    {
        var reply = new Dictionary<string, object>();
        try
        {
            var m = (Dictionary<string, object>)FromJson(message);
            reply["id"] = m["id"];
            string cmd = m["cmd"] as string; object body = m.ContainsKey("body") ? m["body"] : null;
            if (cmd == "apply")
            {
                WriteLook(Paths.Current, (string)body);
                reply["open"] = OpenCount();
            }
            else if (cmd == "applyx")                     /* File Explorer's own look */
            {
                WriteLook(Paths.ExplorerLook, (string)body);
                reply["on"] = Xp.Load().on;
            }
            else if (cmd == "open")
            {
                /* { tag, guid } names the profile and its terminal; an older page sent only the guid */
                string guid = body as string, tag = null; var ob = body as Dictionary<string, object>;
                if (ob != null) { guid = ob.ContainsKey("guid") ? ob["guid"] as string : null; tag = ob.ContainsKey("tag") ? ob["tag"] as string : null; }
                if (guid == null || !System.Text.RegularExpressions.Regex.IsMatch(guid, @"^\{[0-9a-fA-F-]{36}\}$")) throw new InvalidOperationException("Switch a terminal profile on first.");
                string apps = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\WindowsApps");
                Process.Start(new ProcessStartInfo(OpenTarget(tag, apps, Wt.Installs().Count), "-w new new-tab -p \"" + guid + "\"") { UseShellExecute = true });
            }
            else if (cmd == "switch")
            {
                var b = (Dictionary<string, object>)body;
                Wt.Switch((string)b["tag"], (string)b["guid"], (bool)b["on"]);
                List<Wt.Profile> all = Wt.List();
                reply["profiles"] = ProfileRows(all); reply["bg"] = Wt.PreviewBackground(all);
            }
            else if (cmd == "shortcut")
            {
                if (body is bool && (bool)body) MakeShortcut(); else File.Delete(Shortcut);
                reply["shortcut"] = File.Exists(Shortcut);
            }
            else if (cmd == "explorer")                   /* body = { on, solid, hide }, any of them */
            {
                var b = (Dictionary<string, object>)body; Xp.Set x = Xp.Load();
                if (b.ContainsKey("on")) x.on = b["on"] is bool && (bool)b["on"];
                if (b.ContainsKey("hide")) x.hide = b["hide"] is bool && (bool)b["hide"];
                if (b.ContainsKey("own"))
                {
                    bool own = b["own"] is bool && (bool)b["own"];
                    if (own && !x.own) WriteLook(Paths.ExplorerLook, Config.CurrentText());      /* it starts out as the look it has been showing: the terminal's */
                    x.own = own;
                }
                if (b.ContainsKey("solid") && IsNum(b["solid"])) x.solid = Xp.Clamp(Convert.ToDouble(b["solid"], System.Globalization.CultureInfo.InvariantCulture));
                reply["explorer"] = Xp.Row(Xp.Apply(x));
            }
            else if (cmd == "save") reply["mine"] = MineSave(body as string, BuiltInNames());        /* body = the look as JSON text, with its name */
            else if (cmd == "forget") reply["mine"] = MineForget(body as string);                    /* body = the name */
            else if (cmd == "sound") reply["sound"] = SoundSave(body);                               /* body = { on, vol }, either of them */
            else throw new InvalidOperationException("?");
            reply["ok"] = true;
        }
        catch (Exception e)
        {
            Paths.Log("picker message: " + e.Message);
            reply["ok"] = false; reply["error"] = e is InvalidOperationException || e is UnauthorizedAccessException || e is IOException ? e.Message : "That did not work (" + e.Message + ")";
        }
        return Json(reply);
    }

    /* which program opens a new window of the terminal with this tag. apps = the user's WindowsApps folder, installs = how many terminals have settings.
       Each Store terminal has its own wt.exe there; plain "wt.exe" is whichever one Windows picks, so it is only used when there is just one. */
    public static string OpenTarget(string tag, string apps, int installs)
    {
        string family = tag == "stable" ? "Microsoft.WindowsTerminal_8wekyb3d8bbwe" : tag == "preview" ? "Microsoft.WindowsTerminalPreview_8wekyb3d8bbwe"
                      : tag == "canary" ? "Microsoft.WindowsTerminalCanary_8wekyb3d8bbwe" : null;
        if (family != null && apps != null) { string f = Path.Combine(Path.Combine(apps, family), "wt.exe"); if (File.Exists(f)) return f; }
        if (installs == 1) return "wt.exe";
        throw new InvalidOperationException("Open that terminal yourself: Terminal Themes cannot start this copy of Windows Terminal.");
    }

    /* ---- Start menu ---- */

    static string Shortcut { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Terminal Themes.lnk"); } }
    /* the Start menu entry from when the app was called Terminal Weather */
    static string OldShortcut { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Terminal Weather.lnk"); } }
    /* an entry under the old name becomes one under the new name, pointing at this copy */
    static void RenameShortcut()
    {
        if (Wt.Temporary || !File.Exists(OldShortcut)) return;
        MakeShortcut();
        if (File.Exists(Shortcut)) File.Delete(OldShortcut);
    }
    static void MakeShortcut()
    {
        Type t = Type.GetTypeFromProgID("WScript.Shell"); object shell = Activator.CreateInstance(t);
        object lnk = t.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, shell, new object[] { Shortcut });
        string exe = Path.Combine(Paths.App, "TerminalThemes.exe");
        foreach (var kv in new Dictionary<string, object> { { "TargetPath", exe }, { "WorkingDirectory", Paths.App.TrimEnd('\\') }, { "IconLocation", exe + ",0" }, { "Description", "Animated pixel themes behind your terminal" } })
            lnk.GetType().InvokeMember(kv.Key, System.Reflection.BindingFlags.SetProperty, null, lnk, new object[] { kv.Value });
        lnk.GetType().InvokeMember("Save", System.Reflection.BindingFlags.InvokeMethod, null, lnk, null);
        Marshal.ReleaseComObject(lnk); Marshal.ReleaseComObject(shell);
    }
}
