// File Explorer windows with the same backdrop as a themed terminal.
// Explorer has no see-through setting of its own, so each of its windows is faded as a whole: a plain window style that Windows offers for any window.
// Nothing is loaded into Explorer and none of its files or settings are changed. File names and icons fade a little along with the background.
// One background process (TerminalThemes.exe --explorer) looks after every Explorer window: it fades each one and keeps a backdrop behind it.
// It starts with Windows while the switch is on (one value under the user's own "Run" key). Switching off, --remove and --uninstall stop it,
// take that value away and make every window solid again.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;

static class Xp
{
    public sealed class Set { public bool on; public int solid = 78; public bool hide, own; }     /* solid: how much of the window stays, in percent; hide: a solid base under the picture; own: a look of its own (explorer-look.json) instead of the terminal's */
    public const int SolidMin = 50, SolidMax = 95;
    public const string WinClass = "CabinetWClass", RunValue = "TerminalThemesExplorer";

    /* under TERMINALTHEMES_TEST_ROOT (the tests) no real Explorer window, no real start-up entry and no real watcher is ever touched */
    static readonly bool Test = Environment.GetEnvironmentVariable("TERMINALTHEMES_TEST_ROOT") != null;
    public static string MutexName { get { return Test ? "TerminalThemes_explorer_test" : "TerminalThemes_explorer"; } }
    public static string RunKey { get { return Test ? @"Software\TerminalThemesTest\Run" : @"Software\Microsoft\Windows\CurrentVersion\Run"; } }
    static string Exe { get { return Path.Combine(Paths.App, "TerminalThemes.exe"); } }

    /* ---- the setting: explorer.json in the data folder ---- */

    public static Set Cur = new Set();                   /* what the watcher goes by; its backdrops read it */

    public static Set Parse(string text)
    {
        var s = new Set();
        try
        {
            var d = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(text);
            object v;
            if (d.TryGetValue("on", out v) && v is bool) s.on = (bool)v;
            if (d.TryGetValue("hide", out v) && v is bool) s.hide = (bool)v;
            if (d.TryGetValue("own", out v) && v is bool) s.own = (bool)v;
            if (d.TryGetValue("solid", out v) && v != null) s.solid = Clamp(Convert.ToDouble(v, System.Globalization.CultureInfo.InvariantCulture));
        }
        catch { return new Set(); }
        return s;
    }
    public static int Clamp(double solid) { return double.IsNaN(solid) ? 78 : (int)Math.Max(SolidMin, Math.Min(SolidMax, Math.Round(solid))); }
    public static string Text(Set s) { return "{\"on\":" + (s.on ? "true" : "false") + ",\"solid\":" + Clamp(s.solid) + ",\"hide\":" + (s.hide ? "true" : "false") + ",\"own\":" + (s.own ? "true" : "false") + "}"; }
    public static Dictionary<string, object> Row(Set s) { return new Dictionary<string, object> { { "on", s.on }, { "solid", Clamp(s.solid) }, { "hide", s.hide }, { "own", s.own }, { "light", Light() } }; }
    static Set Read() { try { return File.Exists(Paths.Explorer) ? Parse(File.ReadAllText(Paths.Explorer)) : new Set(); } catch { return null; } }     /* null: it could not be read just now */
    public static Set Load() { return Read() ?? new Set(); }
    public static void Save(Set s)
    {
        Directory.CreateDirectory(Paths.Data);
        string tmp = Paths.Explorer + ".tmp";
        File.WriteAllText(tmp, Text(s));
        for (int i = 0; ; i++)                             /* the watcher may be reading the file this very moment */
        {
            try { if (File.Exists(Paths.Explorer)) File.Replace(tmp, Paths.Explorer, null); else File.Move(tmp, Paths.Explorer); break; }
            catch (IOException) { if (i >= 5) { try { File.Delete(tmp); } catch { } throw; } Thread.Sleep(40); }
        }
    }

    /* ---- the windows ---- */

    public static List<IntPtr> Windows()
    {
        var l = new List<IntPtr>(); if (Test) return l;
        IntPtr h = IntPtr.Zero;
        while ((h = N.FindWindowEx(IntPtr.Zero, h, WinClass, null)) != IntPtr.Zero && l.Count < 500) l.Add(h);
        return l;
    }
    /* Every window this app fades carries this mark, and only a marked window is ever changed again or made solid:
       a window some other program made see-through is left exactly as it is. The mark stays on the window when a watcher is ended the hard way, so the next one (or switching off) still finds it. */
    const string Mark = "TerminalThemesFade";
    public static bool Mine(IntPtr h) { return N.GetProp(h, Mark) != IntPtr.Zero; }
    public static bool Faded(IntPtr h) { return (N.GetWindowLongPtr(h, -20).ToInt64() & 0x80000) != 0; }
    public static bool Fade(IntPtr h, int solid)
    {
        long ex = N.GetWindowLongPtr(h, -20).ToInt64();
        bool layered = (ex & 0x80000) != 0;
        if (layered && !Mine(h)) return false;             /* see-through already, and not by us */
        if (!layered)
        {
            if (!N.SetProp(h, Mark, new IntPtr(1))) return false;                             /* the mark first: never a faded window without it */
            N.SetWindowLongPtr(h, -20, new IntPtr(ex | 0x80000));
        }
        N.SetLayeredWindowAttributes(h, 0, (byte)Math.Round(Clamp(solid) * 2.55), 2);
        return true;
    }
    /* back to a normal solid window */
    public static void Solid(IntPtr h)
    {
        if (!Mine(h)) return;
        long ex = N.GetWindowLongPtr(h, -20).ToInt64();
        if ((ex & 0x80000) != 0)
        {
            N.SetLayeredWindowAttributes(h, 0, 255, 2);
            N.SetWindowLongPtr(h, -20, new IntPtr(ex & ~0x80000L));
        }
        N.RemoveProp(h, Mark);
    }
    public static void SolidAll() { foreach (IntPtr h in Windows()) { try { Solid(h); } catch { } } }

    /* light or dark apps?  (the colour Explorer paints its own background in) */
    public static bool Light()
    {
        try { object v = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 0); return v is int && (int)v != 0; }
        catch { return false; }
    }

    /* ---- starting with Windows ---- */

    public static string AutostartText() { return "\"" + Exe + "\" --explorer"; }
    public static string AutostartNow()
    {
        try { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey)) return k == null ? null : k.GetValue(RunValue) as string; } catch { return null; }
    }
    /* is the start-up entry this copy's?  (a second copy of the app elsewhere keeps its own) */
    static string AutostartExe()
    {
        string v = AutostartNow(); if (string.IsNullOrEmpty(v) || v[0] != '"') return null;
        int q = v.IndexOf('"', 1); return q < 2 ? null : v.Substring(1, q - 1);
    }
    public static bool AutostartHere()
    {
        string exe = AutostartExe(); if (exe == null) return false;
        try { return Picker.SameFolder(Path.GetDirectoryName(exe), Paths.App); } catch { return false; }
    }
    /* The switch is on, but the start-up entry is missing or names a program that is no longer there (the folder was moved): point it here.
       An entry of another copy that still exists is left alone. */
    public static void Mend()
    {
        if (AutostartHere()) return;
        string exe = AutostartExe();
        if (exe == null || !File.Exists(exe)) Autostart(true);
    }
    public static void Autostart(bool on)
    {
        using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey))
        {
            if (on) k.SetValue(RunValue, AutostartText());
            else k.DeleteValue(RunValue, false);
        }
    }

    /* ---- on and off (the picker, --remove, --uninstall) ---- */

    public static bool Running() { Mutex m; if (!Mutex.TryOpenExisting(MutexName, out m)) return false; m.Dispose(); return true; }

    public static void Start()
    {
        if (Test || Running() || !File.Exists(Exe)) return;
        Process.Start(new ProcessStartInfo(Exe, "--explorer") { UseShellExecute = false, WorkingDirectory = Paths.App.TrimEnd('\\') });
    }

    /* The watcher stops by itself once explorer.json says off. Wait for it to let go, then make sure no window stays faded: it may not have been running. */
    public static void Stop()
    {
        Mutex m; bool let = true;
        if (Mutex.TryOpenExisting(MutexName, out m))
            using (m)
            {
                try { let = m.WaitOne(3000); if (let) m.ReleaseMutex(); }
                catch (AbandonedMutexException) { try { m.ReleaseMutex(); } catch { } }
                catch { }
            }
        /* The mutex is there until the watcher's process has really gone. Until then Start() would take it for a running watcher, and its exe cannot be deleted. */
        for (int i = 0; let && i < 150 && Running(); i++) Thread.Sleep(20);
        SolidAll();
    }

    /* the picker's switch and slider */
    public static Set Apply(Set s)
    {
        if (s.on && Wt.Temporary) throw new InvalidOperationException(Wt.TemporaryNote);     /* never a start-up entry that points into a temporary folder */
        s.solid = Clamp(s.solid);
        Save(s);
        Autostart(s.on);
        if (s.on) Start(); else Stop();
        return s;
    }

    /* everything off. mine = leave another copy's start-up entry alone (uninstalling this copy) */
    public static void Off(bool mine)
    {
        try { if (File.Exists(Paths.Explorer)) { Set s = Load(); if (s.on) { s.on = false; Save(s); } } } catch (Exception e) { Paths.Log("explorer off: " + e.Message); }
        try { if (!mine || AutostartHere()) Autostart(false); } catch (Exception e) { Paths.Log("explorer start-up entry: " + e.Message); }
        Stop();
    }

    /* ---- the watcher: TerminalThemes.exe --explorer ---- */

    static DateTime Stamp() { try { return File.GetLastWriteTimeUtc(Paths.Explorer); } catch { return DateTime.MinValue; } }

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static int Watch()
    {
        try { Directory.SetCurrentDirectory(Paths.App); } catch { }
        bool first; var mutex = new Mutex(true, MutexName, out first);
        if (!first) return 0;                              /* one watcher is enough */
        try
        {
            DateTime stamp = Stamp();                      /* before the setting is read: a change that lands right after the read must still be seen */
            Cur = Load();
            if (!Cur.on) return 0;
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            app.DispatcherUnhandledException += delegate(object s, DispatcherUnhandledExceptionEventArgs e) { Paths.Log("explorer: " + e.Exception); };
            var map = new Dictionary<IntPtr, Backdrop>();
            var skip = new HashSet<IntPtr>();              /* windows a backdrop could not be made for: left solid */
            int doubt = 0;
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            EventHandler tick = delegate
            {
                DateTime now = Stamp();
                if (now == stamp) doubt = 0;
                else                                       /* the picker changed something, or the data folder is gone (uninstall) */
                {
                    /* "Off" must be seen on two ticks in a row, and a file that cannot be read on eight (2 s): the picker swaps the file in while it saves
                       (often, when the slider is dragged), and for a moment it may be missing or locked. Until then everything goes on as it was. */
                    Set n = Read();
                    if ((n == null || !n.on) && ++doubt < (n == null ? 8 : 2)) n = null;
                    if (n != null)
                    {
                        doubt = 0; stamp = now; Cur = n;
                        if (!Cur.on)
                        {
                            timer.Stop();
                            foreach (Backdrop b in map.Values) b.Close();
                            map.Clear(); app.Shutdown(); return;
                        }
                        foreach (KeyValuePair<IntPtr, Backdrop> kv in map) { Fade(kv.Key, Cur.solid); kv.Value.Refresh(); }
                    }
                    else if (doubt >= 8)                   /* unreadable for good: stop rather than run on a setting nobody can change */
                    {
                        timer.Stop();
                        foreach (Backdrop b in map.Values) b.Close();
                        map.Clear(); app.Shutdown(); return;
                    }
                }
                foreach (Backdrop b in map.Values) b.Check();
                List<IntPtr> gone = null;                  /* closed windows: their backdrops have already gone */
                foreach (KeyValuePair<IntPtr, Backdrop> kv in map) if (kv.Value.Dead) (gone ?? (gone = new List<IntPtr>())).Add(kv.Key);
                if (gone != null) foreach (IntPtr h in gone) map.Remove(h);
                foreach (IntPtr h in Windows())
                {
                    if (map.ContainsKey(h)) { if (!Faded(h)) Fade(h, Cur.solid); continue; }
                    if (skip.Contains(h) || !N.IsWindowVisible(h)) continue;
                    if (!Fade(h, Cur.solid)) continue;     /* see-through by another program's doing: not ours to theme */
                    try { map[h] = new Backdrop(h, null, null, true); }
                    catch (Exception e) { Paths.Log("explorer backdrop: " + e.Message); skip.Add(h); Solid(h); }      /* e.g. the window closed this very moment */
                }
            };
            timer.Tick += tick; timer.Start();
            tick(null, EventArgs.Empty);
            app.Run();
        }
        catch (Exception e) { Paths.Log("explorer: " + e); }
        finally
        {
            SolidAll();                                    /* never leave a faded window behind without its watcher */
            try { mutex.ReleaseMutex(); } catch { }
        }
        return 0;
    }
}
