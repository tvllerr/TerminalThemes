// TerminalWeatherTab.exe: the small launcher a weather profile runs.
//   "...\TerminalWeatherTab.exe" <the profile's own command line>
// It starts the backdrop helper for this tab, then runs the profile's real command in the same tab and stays until that ends.
using System;
using System.IO;
using System.Runtime.InteropServices;

static class Tab
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct STARTUPINFO
    {
        public int cb; public string reserved, desktop, title; public int x, y, xSize, ySize, xChars, yChars, fill, flags;
        public short show, reserved2; public IntPtr reserved3, stdIn, stdOut, stdErr;
    }
    [StructLayout(LayoutKind.Sequential)] struct PROCESS_INFORMATION { public IntPtr process, thread; public int pid, tid; }
    delegate bool CtrlHandler(uint type);
    [DllImport("kernel32.dll")] static extern IntPtr GetCommandLineW();
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool CreateProcessW(string app, System.Text.StringBuilder cmd, IntPtr pa, IntPtr ta, bool inherit, uint flags, IntPtr env, string dir, ref STARTUPINFO si, out PROCESS_INFORMATION pi);
    [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr h, uint ms);
    [DllImport("kernel32.dll")] static extern bool GetExitCodeProcess(IntPtr h, out uint code);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll")] static extern bool SetConsoleCtrlHandler(CtrlHandler h, bool add);
    [DllImport("kernel32.dll")] static extern uint GetCurrentProcessId();

    static CtrlHandler keep;                          /* kept alive for the handler */

    /* everything after our own name on the command line, exactly as typed */
    static string Rest()
    {
        string all = Marshal.PtrToStringUni(GetCommandLineW()) ?? "";
        int i = 0;
        if (all.StartsWith("\"")) { i = all.IndexOf('"', 1); i = i < 0 ? all.Length : i + 1; }
        else { while (i < all.Length && all[i] != ' ' && all[i] != '\t') i++; }
        return all.Substring(i).Trim();
    }

    static bool Start(string cmd, bool inTab, out PROCESS_INFORMATION pi)
    {
        var si = new STARTUPINFO(); si.cb = Marshal.SizeOf(typeof(STARTUPINFO));
        /* the helper gets no console and none of our handles (0x8 = detached); the real command shares the tab */
        return CreateProcessW(null, new System.Text.StringBuilder(cmd), IntPtr.Zero, IntPtr.Zero, inTab, inTab ? 0u : 0x8u, IntPtr.Zero, null, ref si, out pi);
    }

    static int Main()
    {
        PROCESS_INFORMATION pi;
        try
        {
            string helper = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "TerminalWeather.exe");
            if (File.Exists(helper) && Start("\"" + helper + "\" " + GetCurrentProcessId(), false, out pi)) { CloseHandle(pi.thread); CloseHandle(pi.process); }
        }
        catch { }                                     /* no weather is fine; the terminal must still open */

        string cmd = Rest();
        if (cmd.Length == 0) cmd = Environment.GetEnvironmentVariable("COMSPEC") ?? "cmd.exe";
        keep = delegate(uint type) { return type < 2; };   /* Ctrl+C and Ctrl+Break belong to the program in the tab, not to us */
        SetConsoleCtrlHandler(keep, true);
        if (!Start(cmd, true, out pi))
        {
            int err = Marshal.GetLastWin32Error();
            Console.Error.WriteLine("Terminal Weather could not start this profile's command (error " + err + "):");
            Console.Error.WriteLine("  " + cmd);
            Console.Error.WriteLine("Press Enter to close.");
            try { Console.ReadLine(); } catch { }
            return 1;
        }
        CloseHandle(pi.thread);
        WaitForSingleObject(pi.process, 0xFFFFFFFF);
        uint code; GetExitCodeProcess(pi.process, out code);
        return unchecked((int)code);
    }
}
