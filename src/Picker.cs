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
    const string Title = "Terminal Weather";
    const string RuntimeUrl = "https://developer.microsoft.com/microsoft-edge/webview2/consumer/";
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, System.Text.StringBuilder s, int n);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int MessageBox(IntPtr h, string text, string caption, uint type);

    public static int Run()
    {
        bool first; var mutex = new Mutex(true, "TerminalWeather_picker", out first);
        if (!first)                                    /* already open: bring that window forward */
        {
            N.EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                if (!N.IsWindowVisible(h) || !N.Class(h).StartsWith("HwndWrapper[TerminalWeather")) return true;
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
        MessageBox(IntPtr.Zero, "Terminal Weather's files are not all here. If you opened it from inside the zip, extract the whole folder first, then start it from there.", Title, 0x30);
        return 1;
    }

    public static int RemoveAll()
    {
        var failed = new List<string>();
        int n = Wt.RemoveAll(failed);
        if (failed.Count > 0)
        {
            MessageBox(IntPtr.Zero, "Terminal Weather could not be switched off for:\n  " + string.Join("\n  ", failed) + "\n\nThose profiles still start through this folder, so keep it for now. Close Windows Terminal's settings (or make settings.json writable) and run this again.", Title, 0x30);
            return 1;
        }
        try { File.Delete(Shortcut); } catch { }
        MessageBox(IntPtr.Zero, "Terminal Weather is switched off for " + (n == 1 ? "1 profile" : n + " profiles") + ".\n\nYou can delete its folder now. Your saved look is in\n" + Paths.Data, Title, 0x40);
        return 0;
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
        win.SourceInitialized += delegate                 /* dark title bar in the page's own colour (the colour needs Windows 11; older systems keep theirs) */
        {
            IntPtr h = new System.Windows.Interop.WindowInteropHelper(win).Handle; int on = 1, colour = 0x00111212;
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
                    ? "Terminal Weather needs the free Microsoft Edge WebView2 Runtime to show its window. Windows 11 has it built in; on Windows 10 you can get it here:\n\n" + RuntimeUrl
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
            { "win11", Wt.Windows11 }, { "shortcut", File.Exists(Shortcut) }, { "version", Paths.Version }
        };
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
                var look = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>((string)body);        /* throws on anything that is not a JSON object */
                string tmp = Paths.Current + ".tmp";
                File.WriteAllText(tmp, Json(look));
                for (int i = 0; ; i++)                     /* a backdrop may be reading the file this very moment */
                {
                    try { if (File.Exists(Paths.Current)) File.Replace(tmp, Paths.Current, null); else File.Move(tmp, Paths.Current); break; }
                    catch (IOException) { if (i >= 5) { try { File.Delete(tmp); } catch { } throw; } Thread.Sleep(40); }
                }
                reply["open"] = OpenCount();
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
        throw new InvalidOperationException("Open that terminal yourself: Terminal Weather cannot start this copy of Windows Terminal.");
    }

    /* ---- Start menu ---- */

    static string Shortcut { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Terminal Weather.lnk"); } }
    static void MakeShortcut()
    {
        Type t = Type.GetTypeFromProgID("WScript.Shell"); object shell = Activator.CreateInstance(t);
        object lnk = t.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, shell, new object[] { Shortcut });
        string exe = Path.Combine(Paths.App, "TerminalWeather.exe");
        foreach (var kv in new Dictionary<string, object> { { "TargetPath", exe }, { "WorkingDirectory", Paths.App.TrimEnd('\\') }, { "IconLocation", exe + ",0" }, { "Description", "Animated pixel weather behind your terminal" } })
            lnk.GetType().InvokeMember(kv.Key, System.Reflection.BindingFlags.SetProperty, null, lnk, new object[] { kv.Value });
        lnk.GetType().InvokeMember("Save", System.Reflection.BindingFlags.InvokeMethod, null, lnk, null);
        Marshal.ReleaseComObject(lnk); Marshal.ReleaseComObject(shell);
    }
}
