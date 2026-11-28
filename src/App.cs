// Terminal Themes.
//   TerminalThemes.exe               open the picker (choose a look, switch terminal profiles on and off)
//   TerminalThemes.exe <pid>         put the animated backdrop behind the Windows Terminal window whose tab runs that process
//                                     (TerminalThemesTab.exe does this for every weather profile)
//   TerminalThemes.exe --on "name"   switch the weather on for a profile, by its name or guid (--off "name" switches it off); for scripts
//   TerminalThemes.exe --remove      switch the weather off for every profile (before deleting the folder)
//   TerminalThemes.exe --explorer    look after the File Explorer windows (fade them, put the backdrop behind each); starts with Windows while the switch is on
//   TerminalThemes.exe --uninstall   the same without a message, plus: Start menu entry gone, this copy's backdrops and picker closed (Uninstall.cmd runs it)
// The backdrop is an ordinary window kept right behind the terminal; the terminal's see-through background lets it show.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

[assembly: System.Reflection.AssemblyTitle("Terminal Themes")]
[assembly: System.Reflection.AssemblyProduct("Terminal Themes")]
[assembly: System.Reflection.AssemblyDescription("Animated pixel themes behind the text of Windows Terminal")]
[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.0.0.0")]

static class N
{
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
    public delegate bool EnumProc(IntPtr h, IntPtr l);
    public delegate void WinEventProc(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time);
    [DllImport("kernel32.dll")] public static extern bool AttachConsole(uint pid);
    [DllImport("kernel32.dll")] public static extern bool FreeConsole();
    [DllImport("kernel32.dll")] public static extern IntPtr GetConsoleWindow();
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr CreateWaitableTimerEx(IntPtr sec, string name, uint flags, uint access);
    [DllImport("kernel32.dll")] public static extern bool SetWaitableTimer(IntPtr h, ref long due, int period, IntPtr fn, IntPtr arg, bool resume);
    [DllImport("kernel32.dll")] public static extern uint WaitForSingleObject(IntPtr h, uint ms);
    [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr h, uint f);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h, uint cmd);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc f, IntPtr l);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int ht, uint flags);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] public static extern IntPtr GetWindowLongPtr(IntPtr h, int i);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] public static extern IntPtr SetWindowLongPtr(IntPtr h, int i, IntPtr v);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] public static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, WinEventProc fn, uint pid, uint thread, uint flags);
    [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int attr, out RECT v, int size);
    [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int v, int size);
    [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int v, int size);
    [StructLayout(LayoutKind.Sequential)] public struct BLUR { public uint flags; public int enable; public IntPtr rgn; public int onMax; }
    [DllImport("dwmapi.dll")] public static extern int DwmEnableBlurBehindWindow(IntPtr h, ref BLUR b);
    [DllImport("gdi32.dll")] public static extern IntPtr CreateRectRgn(int l, int t, int r, int b);
    [DllImport("gdi32.dll")] public static extern IntPtr CreateRoundRectRgn(int l, int t, int r, int b, int w, int h);
    [DllImport("user32.dll")] public static extern int SetWindowRgn(IntPtr h, IntPtr rgn, bool redraw);
    [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr ctx);
    [DllImport("shell32.dll")] public static extern int SHQueryUserNotificationState(out int state);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
    [DllImport("user32.dll")] public static extern bool SetLayeredWindowAttributes(IntPtr h, uint key, byte alpha, uint flags);
    [DllImport("user32.dll")] public static extern bool GetLayeredWindowAttributes(IntPtr h, out uint key, out byte alpha, out uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool SetProp(IntPtr h, string name, IntPtr data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr GetProp(IntPtr h, string name);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr RemoveProp(IntPtr h, string name);
    [DllImport("user32.dll")] public static extern bool UnhookWinEvent(IntPtr hook);
    [DllImport("kernel32.dll")] public static extern bool CloseHandle(IntPtr h);

    public const string WtClass = "CASCADIA_HOSTING_WINDOW_CLASS";
    public static string Class(IntPtr h) { var s = new StringBuilder(80); GetClassName(h, s, 80); return s.ToString(); }
    public static bool Cloaked(IntPtr h) { int c; return DwmGetWindowAttribute(h, 14, out c, 4) == 0 && c != 0; }
    public static RECT Frame(IntPtr h) { RECT r; if (DwmGetWindowAttribute(h, 9, out r, 16) != 0) GetWindowRect(h, out r); return r; }
}

static class Paths
{
    public const string Version = "1.0.0";
    /* the program's own files sit next to the exe; everything it writes goes to the user's own app-data folder, so the exe can live anywhere */
    public static readonly string App = AppDomain.CurrentDomain.BaseDirectory;
    /* TERMINALTHEMES_TEST_ROOT stands in for the user's local app-data folder, so tests never touch the real settings */
    public static readonly string Local = Environment.GetEnvironmentVariable("TERMINALTHEMES_TEST_ROOT") ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    public static readonly string Data = Path.Combine(Local, "TerminalThemes");
    public static string Current { get { return Path.Combine(Data, "current.json"); } }
    public static string Presets { get { return Path.Combine(App, "presets.json"); } }
    public static string Run { get { return Path.Combine(Data, "run"); } }
    public static string Explorer { get { return Path.Combine(Data, "explorer.json"); } }
    public static string ExplorerLook { get { return Path.Combine(Data, "explorer-look.json"); } }     /* File Explorer's own look, in the same form as current.json */
    public static void Log(string s) { try { File.AppendAllText(Path.Combine(Run, "helper.log"), DateTime.Now.ToString("s") + " " + s + "\r\n"); } catch { } }

    /* The app was called Terminal Weather before, and kept its data in a folder of that name. The first start of this version brings that folder along, once:
       moved as it is when nothing of the old version runs. While a backdrop of the old version is still up (it keeps reading its own folder), the look,
       the saved presets, the notes about switched-on profiles and the settings backups are copied instead, and the old folder is left to it.
       Must run before anything creates the new folder. Says what it did: "moved", "copied", "failed", or null when there was nothing to do. */
    public const string OldName = "TerminalWeather";
    public static string Migrate() { return Migrate(Path.Combine(Local, OldName), Data); }
    public static string Migrate(string old, string data)
    {
        string tmp = data + ".moving-" + Process.GetCurrentProcess().Id;
        try
        {
            if (Directory.Exists(data) || !Directory.Exists(old)) return null;
            if (!OldAlive(old)) { try { Directory.Move(old, data); return "moved"; } catch { } }
            Directory.CreateDirectory(Path.Combine(tmp, "backup"));
            foreach (string f in new[] { "current.json", "my-presets.json", "profiles.json" }) if (File.Exists(Path.Combine(old, f))) Copy(Path.Combine(old, f), Path.Combine(tmp, f));
            if (Directory.Exists(Path.Combine(old, "backup")))
                foreach (string f in Directory.GetFiles(Path.Combine(old, "backup"))) Copy(f, Path.Combine(Path.Combine(tmp, "backup"), Path.GetFileName(f)));
            /* all of it or none: another start that got there first keeps its own copy. A virus scan may hold the fresh files for a moment */
            for (int i = 0; ; i++) { try { Directory.Move(tmp, data); break; } catch (IOException) { if (i >= 5 || Directory.Exists(data)) throw; Thread.Sleep(60); } }
            return "copied";
        }
        catch { return Directory.Exists(data) ? null : "failed"; }
        finally { try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch { } }
    }
    static void Copy(string from, string to)
    {
        for (int i = 0; ; i++) { try { File.Copy(from, to, true); return; } catch (IOException) { if (i >= 5) throw; Thread.Sleep(40); } }
    }
    /* does a terminal tab of the old version still run?  (its backdrop helper watches one marker file per tab, named after the tab's process) */
    static bool OldAlive(string old)
    {
        try
        {
            foreach (string dir in Directory.GetDirectories(Path.Combine(old, "run"))) foreach (string f in Directory.GetFiles(dir, "*.pid"))
            {
                int pid; if (!int.TryParse(Path.GetFileNameWithoutExtension(f), out pid)) continue;
                try { if (!Process.GetProcessById(pid).HasExited) return true; }
                catch (ArgumentException) { }          /* no such process */
                catch { return true; }                 /* it is there but may not be asked (an elevated terminal): take it as running */
            }
        }
        catch { }
        return false;
    }
}

static class Config
{
    static object Get(Dictionary<string, object> d, string k) { object v; return d != null && d.TryGetValue(k, out v) ? v : null; }
    static double Num(object v, double def) { try { return v == null ? def : Convert.ToDouble(v, System.Globalization.CultureInfo.InvariantCulture); } catch { return def; } }
    static string ReadAll(string p)
    {
        for (int i = 0; ; i++) { try { return File.ReadAllText(p); } catch (IOException) { if (i > 5) throw; Thread.Sleep(40); } }
    }

    /* the look that is live now, as JSON text; before the first Apply that is the first shipped preset */
    public static string CurrentText()
    {
        try { if (File.Exists(Paths.Current)) return ReadAll(Paths.Current); } catch { }
        try
        {
            var d = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(File.ReadAllText(Paths.Presets));
            foreach (object o in (System.Collections.IEnumerable)d["presets"]) return new JavaScriptSerializer().Serialize(o);
        }
        catch { }
        return "{}";
    }

    public static Settings LoadCurrent() { return Parse(CurrentText()); }
    /* what the File Explorer windows show: their own look once "Same look as the terminal" is off, else the terminal's */
    public static Settings LoadExplorer()
    {
        try { if (Xp.Cur.own && File.Exists(Paths.ExplorerLook)) return Parse(ReadAll(Paths.ExplorerLook)); } catch { }
        return LoadCurrent();
    }

    public static Settings Parse(string text)
    {
        var s = new Settings();
        try
        {
            var d = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(text);
            s.weather = (Get(d, "weather") as string) ?? "off"; s.scene = (Get(d, "scene") as string) ?? "none"; s.sky = (Get(d, "sky") as string) ?? "off";
            var ex = Get(d, "extras") as System.Collections.IEnumerable;
            if (ex != null) foreach (object o in ex) { string e = o as string; if (e == "fog") s.fog = true; else if (e == "fireflies") s.fireflies = true; else if (e == "aurora") s.aurora = true; else if (e == "shoot") s.shoot = true; else if (e == "birds") s.birds = true; else if (e == "fireworks") s.fireworks = true; }
            s.amount = Num(Get(d, "amount"), 220); s.speed = Num(Get(d, "speed"), 100); s.bright = Num(Get(d, "brightness"), 35); s.wind = Num(Get(d, "wind"), 15);
            object ck = Get(d, "clock");
            if (ck != null && !(ck is string)) { s.clockReal = false; s.hour = Num(ck, 12); }
            s.fps = (int)Math.Max(5, Math.Min(60, Num(Get(d, "fps"), 30)));
            /* recolouring: all four fields are optional; a look without them keeps its own colours */
            var tl = Get(d, "tintLayers") as System.Collections.IEnumerable;
            if (tl != null && !(tl is string)) foreach (object o in tl) { string e = o as string; if (e == "scene") s.tintScene = true; else if (e == "weather") s.tintWeather = true; else if (e == "extras") s.tintExtras = true; }
            s.tintHue = Num(Get(d, "tintHue"), 200); s.rainbow = Get(d, "rainbow") is bool && (bool)Get(d, "rainbow");
            s.rainbowSpeed = Math.Max(1, Math.Min(600, Num(Get(d, "rainbowSpeed"), 30)));
        }
        catch (Exception e) { Paths.Log("look: " + e.Message); }
        return s;
    }
}

/* When the picture has to be fitted to its window again: the first time, and whenever the window's size or screen scaling is not the one the picture
   was last fitted to. Never while the border is being dragged (a fit makes a new picture, and every scene would start over many times a second);
   the size is noted only when a fit really happens, so the first look after the drag has ended sees the difference and fits. */
sealed class FitGate
{
    int w, h; uint dpi; bool any;
    public bool Due(int width, int height, uint scaling, bool dragging)
    {
        if (dragging || (any && width == w && height == h && scaling == dpi)) return false;
        any = true; w = width; h = height; dpi = scaling; return true;
    }
}

sealed class Backdrop
{
    readonly IntPtr wt; readonly string markerDir, settingsPath, profile;
    readonly Window win; readonly Image img = new Image(); IntPtr me;
    readonly bool xpl;                               /* behind a File Explorer window: no profile, no tab row, and closing it must not end the process (Xp.Watch has more of them) */
    Canvas canvas; DispatcherTimer slow; readonly IntPtr[] hooks = new IntPtr[3]; volatile bool dead;
    readonly Fx fx = new Fx();
    WriteableBitmap bmp;
    N.WinEventProc hookProc;                         /* kept alive for the hooks */
    readonly FitGate gate = new FitGate(); N.RECT last; bool shown, moving, covered, quitting;
    int px = 3, pending; volatile int fps = 30; volatile bool running; bool entering;
    readonly Stopwatch clock = Stopwatch.StartNew(); double lastT;
    FileSystemWatcher watch;
    const int TabRow = 50, TabRowMax = 40;           /* height of the terminal's tab row in pixels at 100% scaling */

    public Backdrop(IntPtr terminal, string markers, string profileGuid, bool explorer = false)
    {
        wt = terminal; markerDir = markers; profile = profileGuid; xpl = explorer; settingsPath = xpl ? null : Wt.SettingsFor(terminal);
        win = new Window { WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, ShowActivated = false, Focusable = false,
                           Left = -32000, Top = -32000, Width = 100, Height = 100, Title = "Terminal Themes backdrop", Background = Brushes.Transparent };
        RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.NearestNeighbor);
        img.Stretch = Stretch.Fill; img.SnapsToDevicePixels = true;
        canvas = new Canvas { ClipToBounds = true }; canvas.Children.Add(img); win.Content = canvas;
        win.SourceInitialized += delegate
        {
            me = new WindowInteropHelper(win).Handle;
            long ex = N.GetWindowLongPtr(me, -20).ToInt64();
            N.SetWindowLongPtr(me, -20, new IntPtr(ex | 0x80 | 0x08000000));        /* tool window (no taskbar / alt-tab), never takes focus */
            /* see-through window: only the effect pixels show, the desktop stays visible everywhere else */
            HwndSource.FromHwnd(me).CompositionTarget.BackgroundColor = Colors.Transparent;
            var blur = new N.BLUR { flags = 3, enable = 1, rgn = N.CreateRectRgn(0, 0, -1, -1) }; N.DwmEnableBlurBehindWindow(me, ref blur);
            /* no window shadow of our own (the terminal already has one): no DWM frame, no DWM rounding; corners are cut with a region instead */
            int off = 1; N.DwmSetWindowAttribute(me, 2, ref off, 4); N.DwmSetWindowAttribute(me, 33, ref off, 4);
            Reload();
            uint pid; N.GetWindowThreadProcessId(wt, out pid);
            hookProc = OnWinEvent;
            hooks[0] = N.SetWinEventHook(0x0003, 0x0017, IntPtr.Zero, hookProc, pid, 0, 0);       /* foreground, move/size, minimize */
            hooks[1] = N.SetWinEventHook(0x800B, 0x800B, IntPtr.Zero, hookProc, pid, 0, 0);       /* moved or resized */
            hooks[2] = N.SetWinEventHook(0x8017, 0x8018, IntPtr.Zero, hookProc, pid, 0, 0);       /* cloaked (other virtual desktop) */
            Sync();
            if (quitting) return;                      /* its window was gone already: nothing to keep going */
            slow = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            slow.Tick += delegate { Housekeeping(); }; slow.Start();
            try
            {
                watch = new FileSystemWatcher(Paths.Data, xpl ? "*.json" : "current.json") { NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size };
                FileSystemEventHandler h = delegate { win.Dispatcher.BeginInvoke(new Action(Reload)); };
                watch.Changed += h; watch.Created += h; watch.Renamed += delegate { win.Dispatcher.BeginInvoke(new Action(Reload)); };
                watch.EnableRaisingEvents = true;
            }
            catch (Exception e) { Paths.Log("watch: " + e.Message); }
            new Thread(Ticker) { IsBackground = true, Name = "frames" }.Start();
        };
        win.Show();
    }

    void Reload()
    {
        if (quitting) return;
        Settings look = xpl ? Config.LoadExplorer() : Config.LoadCurrent();
        /* another look while the picture is on screen: it comes in with its entrance, as in the picker's preview (Ent.cs).
           Not at the start, not while hidden or covered, and not when Windows has its animations switched off. */
        if (bmp != null && shown && !covered && Fx.LookKey(look) != Fx.LookKey(fx.S) && SystemParameters.ClientAreaAnimation) fx.Enter(look); else fx.S = look;
        entering = fx.Entering; fps = entering ? 30 : fx.S.fps;      /* an entrance always runs smooth, as in the picker */
        double op, r, g, b;
        if (xpl)
        {
            /* Explorer's own colour, and under the picture either nothing (the desktop and the windows behind show through) or that colour as a solid base */
            op = Xp.Cur.solid / 100.0; r = g = b = Xp.Light() ? 243 : 25;
            canvas.Background = Xp.Cur.hide ? new SolidColorBrush(Color.FromRgb((byte)r, (byte)g, (byte)b)) : null;
        }
        else Wt.Look(settingsPath, profile, out op, out r, out g, out b);
        fx.BgR = r; fx.BgG = g; fx.BgB = b; fx.Boost = Math.Min(8, 1 / Math.Max(0.125, 1 - op)); fx.Soft = xpl;
        UpdateRunning();
        if (bmp != null) Frame();
    }

    void OnWinEvent(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
    {
        if (hwnd != wt || idObject != 0) return;
        if (ev == 0x000A) moving = true; else if (ev == 0x000B) moving = false;
        Sync();
    }

    void Sync()
    {
        if (quitting) return;
        if (!N.IsWindow(wt)) { Quit(); return; }
        bool vis = N.IsWindowVisible(wt) && !N.IsIconic(wt) && !N.Cloaked(wt);
        if (!vis)
        {
            if (shown) { N.ShowWindow(me, 0); shown = false; UpdateRunning(); }
            return;
        }
        N.RECT r = N.Frame(wt); r.L += 1; r.T += 1; r.R -= 1; r.B -= 1;
        bool sized = r.R - r.L != last.R - last.L || r.B - r.T != last.B - last.T;
        bool movedOrNew = sized || r.L != last.L || r.T != last.T || !shown;
        if (movedOrNew || !RightBehind())
        {
            N.SetWindowPos(me, wt, r.L, r.T, r.R - r.L, r.B - r.T, 0x0010 | 0x0040);   /* no activate, show; directly behind the terminal */
            if (sized)
            {
                int rad = N.IsZoomed(wt) ? 0 : (int)Math.Round(16 * Math.Max(1, N.GetDpiForWindow(wt) / 96.0));
                N.SetWindowRgn(me, N.CreateRoundRectRgn(0, 0, r.R - r.L + 1, r.B - r.T + 1, rad, rad), true);   /* rounded like the terminal */
            }
            last = r;
        }
        if (!shown) { shown = true; UpdateRunning(); }
        if (gate.Due(r.R - r.L, r.B - r.T, N.GetDpiForWindow(wt), moving)) Fit(r.R - r.L, r.B - r.T);
        else if (sized && moving) Pull(r.R - r.L, r.B - r.T);
    }

    bool RightBehind()
    {
        IntPtr h = wt;
        for (int i = 0; i < 40; i++)
        {
            h = N.GetWindow(h, 2); if (h == IntPtr.Zero) return false;
            if (h == me) return true;
            if (N.IsWindowVisible(h) && !N.IsIconic(h) && !N.Cloaked(h)) return false;
        }
        return false;
    }

    /* how many real pixels one WPF unit is, and the height of the terminal's tab row on the monitor the window is on */
    double Wpf() { var src = PresentationSource.FromVisual(win); return src != null && src.CompositionTarget != null ? src.CompositionTarget.TransformToDevice.M11 : 1; }
    int TabPx(double scale) { return xpl ? 0 : (int)Math.Round((N.IsZoomed(wt) ? TabRowMax : TabRow) * scale); }

    /* While the border is dragged: the picture there is, pulled over the window's new size, so no bare strip follows the edge. Fit draws a proper one when the drag ends. */
    void Pull(int wPx, int hPx)
    {
        if (bmp == null) return;
        double wpf = Wpf(); int tab = TabPx(Math.Max(1, N.GetDpiForWindow(wt) / 96.0));
        img.Width = wPx / wpf; img.Height = Math.Max(px * 8, hPx - tab) / wpf;
    }

    void Fit(int wPx, int hPx)
    {
        double wpf = Wpf();
        double scale = Math.Max(1, N.GetDpiForWindow(wt) / 96.0);                               /* scaling of the monitor the terminal is on */
        px = Math.Max(1, (int)Math.Round(3 * scale));
        int tab = TabPx(scale);                                                                 /* start the picture under the tab row, not behind it */
        hPx = Math.Max(px * 8, hPx - tab); Canvas.SetTop(img, tab / wpf);
        int w = (wPx + px - 1) / px, h = (hPx + px - 1) / px;
        img.Width = w * px / wpf; img.Height = h * px / wpf;
        if (bmp != null && w == fx.W && h == fx.H) return;
        fx.Resize(w, h);
        bmp = new WriteableBitmap(fx.W, fx.H, 96, 96, PixelFormats.Pbgra32, null);
        img.Source = bmp;
        Frame();
    }

    /* once a second: is the terminal covered, is a full-screen game up, are the weather tabs gone */
    int tick;
    void Housekeeping()
    {
        Sync(); if (quitting) return;
        bool cov = false;
        if (shown)
        {
            int st; if (N.SHQueryUserNotificationState(out st) == 0 && st == 3) cov = true;      /* exclusive full-screen game */
            N.RECT mine = N.Frame(wt);
            if (!cov) N.EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                if (h == wt) return false;                                                       /* top to bottom: stop at the terminal */
                if (!N.IsWindowVisible(h) || N.IsIconic(h) || N.Cloaked(h)) return true;
                long ex = N.GetWindowLongPtr(h, -20).ToInt64();
                if ((ex & (0x80000 | 0x80)) != 0) return true;                                   /* see-through overlays and tool windows do not count */
                N.RECT o = N.Frame(h);
                if (o.L <= mine.L && o.T <= mine.T && o.R >= mine.R && o.B >= mine.B) { cov = true; return false; }
                return true;
            }, IntPtr.Zero);
        }
        if (cov != covered) { covered = cov; UpdateRunning(); }
        if (++tick % 2 == 0 && markerDir != null)
        {
            bool alive = false;
            try
            {
                foreach (string f in Directory.GetFiles(markerDir, "*.pid"))
                {
                    int pid; bool ok = false;
                    if (int.TryParse(Path.GetFileNameWithoutExtension(f), out pid)) { try { ok = !Process.GetProcessById(pid).HasExited; } catch { } }
                    if (ok) alive = true; else { try { File.Delete(f); } catch { } }
                }
            }
            catch { alive = true; }
            if (!alive) Quit();
        }
    }

    void UpdateRunning() { running = shown && !covered && (fx.S.Animated || fx.Entering); lastT = clock.Elapsed.TotalSeconds; }
    void Quit()
    {
        if (quitting) return; quitting = true; running = false;
        try { if (markerDir != null) Directory.Delete(markerDir, true); } catch { }
        if (!xpl) { Application.Current.Shutdown(); return; }
        dead = true;                                     /* one Explorer window closed: only this backdrop goes */
        foreach (IntPtr h in hooks) if (h != IntPtr.Zero) N.UnhookWinEvent(h);
        if (slow != null) slow.Stop();
        try { if (watch != null) watch.Dispose(); } catch { }
        try { win.Close(); } catch { }
    }
    public bool Dead { get { return dead; } }
    public void Close() { Quit(); }
    public void Refresh() { Reload(); }
    public void Check() { Sync(); }                    /* the watcher asks often, so a closed Explorer window's backdrop goes at once */

    void Ticker()
    {
        IntPtr timer = N.CreateWaitableTimerEx(IntPtr.Zero, null, 2, 0x1F0003);               /* high-resolution timer, no system-wide timer change */
        if (timer == IntPtr.Zero) timer = N.CreateWaitableTimerEx(IntPtr.Zero, null, 0, 0x1F0003);
        while (!dead)
        {
            long due = -10000L * 1000 / Math.Max(1, running ? fps : 4);
            N.SetWaitableTimer(timer, ref due, 0, IntPtr.Zero, IntPtr.Zero, false);
            N.WaitForSingleObject(timer, 2000);
            if (!running || Interlocked.Exchange(ref pending, 1) == 1) continue;
            win.Dispatcher.BeginInvoke(DispatcherPriority.Render, new Action(delegate { pending = 0; if (running) Frame(); }));
        }
        N.CloseHandle(timer);
    }

    void Frame()
    {
        if (bmp == null) return;
        double now = clock.Elapsed.TotalSeconds, dt = Math.Min(0.1, Math.Max(0, now - lastT)); lastT = now;
        fx.Draw(dt, now);
        bmp.WritePixels(new Int32Rect(0, 0, fx.W, fx.H), fx.Out, fx.W * 4, 0);
        if (entering && !fx.Entering) { entering = false; fps = fx.S.fps; UpdateRunning(); }      /* the entrance is over: back to the look's own pace (or to rest) */
    }
}

static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        try
        {
            string moved = Paths.Migrate();                                                      /* before the line below makes the data folder */
            Directory.CreateDirectory(Paths.Run);
            if (moved != null) Paths.Log("data folder of Terminal Weather: " + moved);
            string a = args.Length > 0 ? args[0] : "--picker";
            if (a == "--picker") return Picker.Run();
            if (a == "--bench") return Bench(args);
            if (a == "--shot") return Shot(args);
            if (a == "--remove") return Picker.RemoveAll();
            if (a == "--uninstall") return Picker.Uninstall();
            if (a == "--explorer") { N.SetProcessDpiAwarenessContext(new IntPtr(-4)); return Xp.Watch(); }
            if ((a == "--on" || a == "--off") && args.Length > 1) return Wt.SwitchByName(args[1], a == "--on") ? 0 : 1;

            N.SetProcessDpiAwarenessContext(new IntPtr(-4));                                     /* real pixels on every monitor, whatever its scaling */
            return RunBackdrop(args);
        }
        catch (Exception e) { Paths.Log("fatal: " + e); return 1; }
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static int RunBackdrop(string[] args)
    {
            try { Directory.SetCurrentDirectory(Paths.App); } catch { }                         /* never hold on to the folder the tab was opened in */
            IntPtr wt = IntPtr.Zero; uint tab = 0;
            if (args.Length > 0 && uint.TryParse(args[0], out tab) && N.AttachConsole(tab))
            {
                wt = N.GetAncestor(N.GetConsoleWindow(), 3);                                     /* the terminal window owns the tab's hidden console window */
                N.FreeConsole();
            }
            if (wt == IntPtr.Zero || N.Class(wt) != N.WtClass) wt = N.GetForegroundWindow();
            if (N.Class(wt) != N.WtClass) { Paths.Log("no terminal window found for " + string.Join(" ", args)); return 2; }

            string guid = Environment.GetEnvironmentVariable("WT_PROFILE_ID");                   /* the terminal tells every tab which profile it is */
            if (OldBackdrop(wt, tab, guid)) return 0;
            string dir = Path.Combine(Paths.Run, wt.ToInt64().ToString());
            Directory.CreateDirectory(dir);
            if (tab != 0) File.WriteAllText(Path.Combine(dir, tab + ".pid"), guid ?? "");
            bool first; var mutex = new Mutex(true, "TerminalThemes_" + wt.ToInt64(), out first);
            if (!first)
            {
                /* this window already has its backdrop, which now also watches our tab. Unless that helper is just quitting (its last weather tab closed):
                   then it lets go of the window in a moment, after deleting the markers, and this tab takes over */
                bool got; try { got = mutex.WaitOne(3000); } catch (AbandonedMutexException) { got = true; }
                if (!got) return 0;
                Directory.CreateDirectory(dir);
                if (tab != 0) File.WriteAllText(Path.Combine(dir, tab + ".pid"), guid ?? "");
            }

            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            app.DispatcherUnhandledException += delegate(object s, DispatcherUnhandledExceptionEventArgs e) { Paths.Log("error: " + e.Exception); };
            new Backdrop(wt, tab != 0 ? dir : null, guid);
            app.Run();
            try { mutex.ReleaseMutex(); } catch { }                                              /* the next tab's helper may be waiting for the window */
            GC.KeepAlive(mutex);
            return 0;
    }

    /* Is a backdrop of the old version (Terminal Weather) still behind this window?  Two backdrops must never draw behind one window, so the old one keeps it.
       This tab's marker goes into the old helper's folder, so that helper stays for as long as this tab does. */
    static bool OldBackdrop(IntPtr wt, uint tab, string guid)
    {
        Mutex old;
        if (!Mutex.TryOpenExisting(Paths.OldName + "_" + wt.ToInt64(), out old)) return false;
        using (old)
        {
            /* unless that helper is just quitting (its last tab closed): then it lets go of the window in a moment */
            bool free; try { free = old.WaitOne(3000); } catch (AbandonedMutexException) { free = true; }
            if (free) { try { old.ReleaseMutex(); } catch { } return false; }
        }
        try
        {
            string dir = Path.Combine(Path.Combine(Path.Combine(Paths.Local, Paths.OldName), "run"), wt.ToInt64().ToString());
            if (tab != 0 && Directory.Exists(dir)) File.WriteAllText(Path.Combine(dir, tab + ".pid"), guid ?? "");
        }
        catch { }
        Paths.Log("this window still has a Terminal Weather backdrop; it keeps the window until that terminal is closed");
        return true;
    }

    /* --bench <w> <h> [tint]: time every shipped preset's drawing code at a given art-pixel size, no window; "tint" = with every layer recoloured + rainbow.
       The result goes to run\bench.txt in the data folder. */
    static int Bench(string[] a)
    {
        int w = a.Length > 2 ? int.Parse(a[1]) : 461, h = a.Length > 2 ? int.Parse(a[2]) : 266;
        var sb = new StringBuilder();
        var d = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(File.ReadAllText(Paths.Presets));
        foreach (object o in (System.Collections.IEnumerable)d["presets"])
        {
            var fx = new Fx(); fx.S = Config.Parse(new JavaScriptSerializer().Serialize(o)); fx.Resize(w, h);
            if (a.Length > 3 && a[3] == "tint") { fx.S.tintScene = fx.S.tintWeather = fx.S.tintExtras = fx.S.rainbow = true; fx.S.rainbowSpeed = 10; }
            var sw = Stopwatch.StartNew(); int n = 300;
            for (int i = 0; i < n; i++) fx.Draw(1 / 30.0, i / 30.0);
            sb.AppendLine(string.Format("{0,-18} {1:0.00} ms/frame", ((Dictionary<string, object>)o)["name"], sw.Elapsed.TotalMilliseconds / n));
        }
        File.WriteAllText(Path.Combine(Paths.Run, "bench.txt"), sb.ToString());
        return 0;
    }

    /* --shot <w> <h> <look.json> <out.png> [seconds]: dev only. Runs the backdrop's drawing code for a look at the bench's frame step, no window,
       and saves the last frame as the terminal would show it on the background #282828 (6 seconds unless given). */
    static int Shot(string[] a)
    {
        int w = int.Parse(a[1]), h = int.Parse(a[2]); double secs = a.Length > 5 ? double.Parse(a[5], System.Globalization.CultureInfo.InvariantCulture) : 6;
        var fx = new Fx(); fx.S = Config.Parse(File.ReadAllText(a[3])); fx.BgR = fx.BgG = fx.BgB = 40; fx.Boost = 1; fx.Resize(w, h);
        int n = Math.Max(1, (int)Math.Round(secs * 30));
        for (int i = 0; i < n; i++) fx.Draw(1 / 30.0, i / 30.0);
        var px = new int[fx.W * fx.H];
        for (int i = 0; i < px.Length; i++)
        {
            int o = fx.Out[i], k = 255 - (o >> 24 & 255);                               /* premultiplied, so: colour + background x what shows through */
            int r = Math.Min(255, (o >> 16 & 255) + 40 * k / 255), g = Math.Min(255, (o >> 8 & 255) + 40 * k / 255), b = Math.Min(255, (o & 255) + 40 * k / 255);
            px[i] = unchecked((int)0xFF000000) | r << 16 | g << 8 | b;
        }
        var img = BitmapSource.Create(fx.W, fx.H, 96, 96, PixelFormats.Bgra32, null, px, fx.W * 4);
        var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(img));
        using (var f = File.Create(a[4])) enc.Save(f);
        return 0;
    }
}
