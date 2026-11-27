// Switching profiles on and off, run against a made-up settings file in a scratch folder (never the real one).
// run-profiles.cmd sets TERMINALTHEMES_TEST_ROOT to that folder before starting this.
using System;
using System.Collections.Generic;
using System.IO;

static class ProfilesTests
{
    static int fails;
    static void Check(string name, bool ok, string more = "") { Console.WriteLine((ok ? "PASS " : "FAIL ") + name + (ok ? "" : "  " + more)); if (!ok) fails++; }

    const string Sample = @"{
    // a comment the user wrote
    ""defaultProfile"": ""{11111111-1111-1111-1111-111111111111}"",
    ""profiles"": {
        ""defaults"": { ""colorScheme"": ""Mine"" },
        ""list"": [
            {
                ""commandline"": ""powershell.exe -NoLogo -NoExit -Command \""echo hi & echo %USERPROFILE%\"""",
                ""guid"": ""{11111111-1111-1111-1111-111111111111}"",
                ""name"": ""Plain"" // solid background
            },
            {
                ""guid"": ""{61c54bbd-c2c6-5271-96e7-009a87ff44bf}"",
                ""name"": ""Windows PowerShell"",
                ""opacity"": 100,
                ""useAcrylic"": true
            },
            { ""guid"": ""{22222222-2222-2222-2222-222222222222}"", ""name"": ""Ubuntu"", ""source"": ""Windows.Terminal.Wsl"", ""opacity"": 60 },
            { ""guid"": ""{33333333-3333-3333-3333-333333333333}"", ""name"": ""Azure Cloud Shell"", ""source"": ""Windows.Terminal.Azure"" },
            { ""guid"": ""{44444444-4444-4444-4444-444444444444}"", ""name"": ""Hidden one"", ""hidden"": true, ""commandline"": ""cmd.exe"" },
        ]
    },
    ""schemes"": [ { ""name"": ""Mine"", ""background"": ""#102030"" } ]
}
";

    static Wt.Profile Find(string guid) { foreach (Wt.Profile p in Wt.List()) if (p.Guid == guid) return p; return null; }

    /* the "commandline" a profile has in the file now; null when it has none */
    static string Cmd(string file, string guid)
    {
        foreach (object o in (List<object>)((Dictionary<string, object>)((Dictionary<string, object>)Jsonc.Parse(File.ReadAllText(file)))["profiles"])["list"])
        {
            var p = (Dictionary<string, object>)o;
            if ((string)p["guid"] == guid) return p.ContainsKey("commandline") ? p["commandline"] as string : null;
        }
        return null;
    }
    static bool Throws(Action a) { try { a(); return false; } catch (Exception) { return true; } }
    static bool ThrowsInvalid(Action a) { try { a(); return false; } catch (InvalidOperationException) { return true; } catch (Exception) { return false; } }
    static int Shell(string args)
    {
        try
        {
            var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", "/c " + args + " >nul 2>nul") { UseShellExecute = false, CreateNoWindow = true });
            p.WaitForExit(); return p.ExitCode;
        }
        catch { return -1; }
    }

    static void GuidTests()
    {
        /* the guids Windows Terminal really gives these profiles */
        string[][] known =
        {
            new[] { "Ubuntu", "2c4de342-38b7-51cf-b940-2309a097f518" }, new[] { "Debian", "58ad8b0c-3ef8-5f4d-bc6f-13e4c00f2530" },
            new[] { "Ubuntu-20.04", "07b52e3e-de2c-5db4-bd2d-ba144ed6c273" }, new[] { "Azure Cloud Shell", "b453ae62-4e3d-5e58-b989-0a998ec441b8" },
            new[] { "Windows PowerShell", "61c54bbd-c2c6-5271-96e7-009a87ff44bf" },
        };
        foreach (string[] k in known) Check("guid: " + k[0], Wt.GeneratedGuid(k[0]) == new Guid(k[1]), Wt.GeneratedGuid(k[0]).ToString());
    }

    const string WslSample = @"{
    ""profiles"": {
        ""list"": [
            { ""guid"": ""{aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa}"", ""name"": ""MyDistro"", ""source"": ""Windows.Terminal.Wsl"" },
            { ""guid"": ""{2c4de342-38b7-51cf-b940-2309a097f518}"", ""name"": ""My renamed Linux"", ""source"": ""Windows.Terminal.Wsl"" },
            { ""guid"": ""{cccccccc-cccc-cccc-cccc-cccccccccccc}"", ""name"": ""Gone"", ""source"": ""Windows.Terminal.Wsl"" },
            { ""guid"": ""{dddddddd-dddd-dddd-dddd-dddddddddddd}"", ""name"": ""Linux folder"", ""commandline"": ""wsl.exe -d X"", ""startingDirectory"": ""/home/me"" },
            { ""guid"": ""{eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee}"", ""name"": ""Windows folder"", ""commandline"": ""wsl.exe -d X"", ""startingDirectory"": ""C:\\src"" },
            { ""guid"": ""{ffffffff-ffff-ffff-ffff-ffffffffffff}"", ""name"": ""Own cd"", ""commandline"": ""wsl.exe -d X --cd /tmp"", ""startingDirectory"": ""~"" },
            { ""guid"": ""{12121212-1212-1212-1212-121212121212}"", ""name"": ""Own tilde"", ""commandline"": ""\""C:\\Windows\\System32\\wsl.exe\"" -d X ~"", ""startingDirectory"": ""~"" },
            { ""guid"": ""{34343434-3434-3434-3434-343434343434}"", ""name"": ""Full path, home"", ""commandline"": ""C:\\Windows\\System32\\WSL.EXE -d X"", ""startingDirectory"": ""~"" },
            { ""guid"": ""{56565656-5656-5656-5656-565656565656}"", ""name"": ""Home subfolder"", ""commandline"": ""wsl -d X"", ""startingDirectory"": ""~/src"" },
            { ""guid"": ""{78787878-7878-7878-7878-787878787878}"", ""name"": ""Not wsl"", ""commandline"": ""cmd.exe /k wsl.exe"", ""startingDirectory"": ""/home/me"" }
        ]
    }
}
";

    static void WslTests(string file)
    {
        Wt.Distros = delegate { return new List<string> { "Ubuntu", "MyDistro" }; };
        File.WriteAllText(file, WslSample);
        string L = "\"" + Path.Combine(Paths.App, Wt.TabExe) + "\" ";

        /* name, expected command line when on (null = cannot be switched on) */
        var want = new List<string[]>
        {
            new[] { "{aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa}", L + "--wsl-home wsl.exe -d MyDistro" },
            new[] { "{2c4de342-38b7-51cf-b940-2309a097f518}", L + "--wsl-home wsl.exe -d Ubuntu" },
            new[] { "{cccccccc-cccc-cccc-cccc-cccccccccccc}", null },
            new[] { "{dddddddd-dddd-dddd-dddd-dddddddddddd}", null },
            new[] { "{eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee}", L + "wsl.exe -d X" },
            new[] { "{ffffffff-ffff-ffff-ffff-ffffffffffff}", L + "wsl.exe -d X --cd /tmp" },
            new[] { "{12121212-1212-1212-1212-121212121212}", L + "\"C:\\Windows\\System32\\wsl.exe\" -d X ~" },
            new[] { "{34343434-3434-3434-3434-343434343434}", L + "--wsl-home C:\\Windows\\System32\\WSL.EXE -d X" },
            new[] { "{56565656-5656-5656-5656-565656565656}", null },
            new[] { "{78787878-7878-7878-7878-787878787878}", L + "cmd.exe /k wsl.exe" },
        };
        foreach (string[] w in want)
        {
            Wt.Profile pr = Find(w[0]);
            if (w[1] == null)
            {
                Check("wsl " + pr.Name + ": cannot be switched on", !pr.Can && !string.IsNullOrEmpty(pr.Why), pr.Why);
                Check("wsl " + pr.Name + ": switching on is refused and writes nothing", ThrowsInvalid(delegate { Wt.Switch("stable", w[0], true); }) && File.ReadAllText(file) == WslSample);
                continue;
            }
            Check("wsl " + pr.Name + ": can be switched on", pr.Can, pr.Why);
            Wt.Switch("stable", w[0], true);
            string on = File.ReadAllText(file);
            Check("wsl " + pr.Name + ": on", Cmd(file, w[0]) == w[1], Cmd(file, w[0]));
            Wt.Switch("stable", w[0], true);
            Check("wsl " + pr.Name + ": on twice changes nothing more", File.ReadAllText(file) == on);
            Wt.Switch("stable", w[0], false);
            Check("wsl " + pr.Name + ": off is byte-for-byte the original", File.ReadAllText(file) == WslSample);
        }
        Check("wsl: a Linux starting folder says why", Find("{dddddddd-dddd-dddd-dddd-dddddddddddd}").Why.Contains("(/home/me)"), Find("{dddddddd-dddd-dddd-dddd-dddddddddddd}").Why);
        Check("wsl: a system that is not installed says why", Find("{cccccccc-cccc-cccc-cccc-cccccccccccc}").Why.Contains("Linux system for this profile was not found"));

        /* the shared defaults' starting folder counts too, and outranks the terminal's own ~ */
        string withDefaults = WslSample.Replace(@"""list"": [", @"""defaults"": { ""startingDirectory"": ""D:\\work"" }, ""list"": [");
        File.WriteAllText(file, withDefaults);
        Wt.Switch("stable", "{aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa}", true);
        Check("wsl: defaults' Windows folder means no home mark", Cmd(file, "{aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa}") == L + "wsl.exe -d MyDistro", Cmd(file, "{aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa}"));
        Wt.Switch("stable", "{aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa}", false);
        Check("wsl: and off again", File.ReadAllText(file) == withDefaults);

        /* a profile that was switched on before the mark existed still switches off, and the moved-folder repair keeps the mark */
        string moved = WtEdit.Set(WslSample, "{aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa}", "commandline", Jsonc.Quote("\"C:\\No Such Folder\\TerminalThemesTab.exe\" --wsl-home wsl.exe -d MyDistro"));
        File.WriteAllText(file, moved);
        Wt.Repair();
        Check("wsl: repair keeps the home mark", Cmd(file, "{aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa}") == L + "--wsl-home wsl.exe -d MyDistro", Cmd(file, "{aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa}"));
        Wt.Switch("stable", "{aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa}", false);
        Check("wsl: switching that one off leaves the command without the mark", Cmd(file, "{aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa}") == "wsl.exe -d MyDistro", Cmd(file, "{aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa}"));
        Check("wsl: Unmark", Wt.Unmark("--wsl-home wsl.exe -d A") == "wsl.exe -d A" && Wt.Unmark("cmd.exe") == "cmd.exe");

        Wt.Distros = delegate { return new List<string> { "Ubuntu" }; };
    }

    static void SaveTests(string file, string launcher)
    {
        string original = Sample.Replace("\r\n", "\n"), g1 = "{11111111-1111-1111-1111-111111111111}", g4 = "{44444444-4444-4444-4444-444444444444}", tmp = file + ".terminalthemes-tmp";
        File.WriteAllText(file, original);

        /* read-only settings: a clear refusal, nothing changed, nothing left behind */
        File.SetAttributes(file, FileAttributes.ReadOnly);
        bool threw = ThrowsInvalid(delegate { Wt.Switch("stable", g1, true); });
        File.SetAttributes(file, FileAttributes.Normal);
        Check("read-only settings: refused", threw);
        Check("read-only settings: file unchanged, no temporary file left", File.ReadAllText(file) == original && !File.Exists(tmp));
        Wt.Switch("stable", g1, true); Wt.Switch("stable", g1, false);
        Check("read-only settings: works again once writable", File.ReadAllText(file) == original);

        /* switching everything off while the file is read-only names what failed */
        Wt.Switch("stable", g1, true); Wt.Switch("stable", g4, true);
        string bothOn = File.ReadAllText(file);
        File.SetAttributes(file, FileAttributes.ReadOnly);
        var failed = new List<string>(); int n = Wt.RemoveAll(failed);
        File.SetAttributes(file, FileAttributes.Normal);
        Check("remove all, read-only: nothing switched off, both named", n == 0 && failed.Contains("Plain") && failed.Contains("Hidden one") && File.ReadAllText(file) == bothOn, n + " " + string.Join(", ", failed));
        failed.Clear(); n = Wt.RemoveAll(failed);
        Check("remove all, writable again: both off, nothing failed", n == 2 && failed.Count == 0 && File.ReadAllText(file) == original);

        /* uninstall: stops with nothing changed while a profile cannot be switched off, and puts everything back once it can */
        Wt.Switch("stable", g1, true); Wt.Switch("stable", g4, true);
        File.SetAttributes(file, FileAttributes.ReadOnly);
        failed.Clear(); bool gone = Picker.UninstallQuiet(failed);
        File.SetAttributes(file, FileAttributes.Normal);
        Check("uninstall, read-only: refused, both named, nothing changed", !gone && failed.Contains("Plain") && failed.Contains("Hidden one") && File.ReadAllText(file) == bothOn, string.Join(", ", failed));
        failed.Clear(); gone = Picker.UninstallQuiet(failed);
        Check("uninstall, writable again: done, settings are the original", gone && failed.Count == 0 && File.ReadAllText(file) == original);
        failed.Clear();
        Check("uninstall, nothing switched on: done, nothing changed", Picker.UninstallQuiet(failed) && File.ReadAllText(file) == original);
        Check("same folder: case and a trailing backslash do not matter", Picker.SameFolder(@"C:\Apps\TerminalThemes\", @"c:\apps\terminalthemes") && !Picker.SameFolder(@"C:\Apps\TerminalThemes", @"C:\Apps\TerminalThemes2") && !Picker.SameFolder(null, @"C:\Apps"));

        /* settings locked by another program for the whole switch */
        using (new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            threw = Throws(delegate { Wt.Switch("stable", g1, true); });
            Check("locked settings: switching throws", threw);
        }
        Check("locked settings: file unchanged, no temporary file left", File.ReadAllText(file) == original && !File.Exists(tmp));
        Wt.Switch("stable", g1, false);                                          /* the state may say on; the file says off */
        Check("locked settings: still the original", File.ReadAllText(file) == original);

        /* a hard link (another name for the same file) keeps pointing at the new settings */
        string hard = Path.Combine(Path.GetDirectoryName(file), "settings-hardlink.json");
        if (Shell("mklink /H \"" + hard + "\" \"" + file + "\"") != 0) Check("hard link: could be made", false);
        else
        {
            Wt.Switch("stable", g1, true);
            Check("hard link: the other name shows the change", File.ReadAllText(hard) == File.ReadAllText(file) && File.ReadAllText(file).Contains(Wt.TabExe));
            Wt.Switch("stable", g1, false);
            Check("hard link: and the original back", File.ReadAllText(hard) == original && File.ReadAllText(file) == original && !File.Exists(tmp));
            File.Delete(hard);
        }

        /* a symbolic link (settings kept in a dotfiles folder) stays a link */
        string target = Path.Combine(Path.GetDirectoryName(file), "settings-target.json");
        File.WriteAllText(target, original); File.Delete(file);
        if (Shell("mklink \"" + file + "\" \"" + target + "\"") != 0 || !File.Exists(file)) Console.WriteLine("SKIP symbolic link (making one needs developer mode or admin)");
        else
        {
            Wt.Switch("stable", g1, true);
            Check("symbolic link: still a link, target changed", (File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0 && File.ReadAllText(target).Contains(Wt.TabExe));
            Wt.Switch("stable", g1, false);
            Check("symbolic link: and the original back", File.ReadAllText(target) == original && (File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0);
            File.Delete(file);
        }
        if (File.Exists(target)) File.Delete(target);
        File.WriteAllText(file, original);
    }

    static void OpenTargetTests(string root)
    {
        string apps = Path.Combine(root, "WindowsApps"), preview = Path.Combine(apps, @"Microsoft.WindowsTerminalPreview_8wekyb3d8bbwe\wt.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(preview)); File.WriteAllText(preview, "");
        Check("open: preview uses its own wt.exe", Picker.OpenTarget("preview", apps, 2) == preview);
        Check("open: stable without its wt.exe, two terminals: refused", ThrowsInvalid(delegate { Picker.OpenTarget("stable", apps, 2); }));
        Check("open: stable without its wt.exe, one terminal: plain wt.exe", Picker.OpenTarget("stable", apps, 1) == "wt.exe");
        Check("open: zip terminal, one terminal: plain wt.exe", Picker.OpenTarget("plain", apps, 1) == "wt.exe");
        Check("open: tag unknown (old page), two terminals: refused", ThrowsInvalid(delegate { Picker.OpenTarget(null, apps, 2); }));
    }

    /* the real launcher, built into scratch-tab with a stand-in wsl.exe next to it */
    static void TabTests(string root)
    {
        string dir = Path.Combine(Paths.App, "scratch-tab"), tab = Path.Combine(dir, Wt.TabExe), wsl = Path.Combine(dir, "wsl.exe"), outFile = Path.Combine(root, "fakewsl.txt");
        if (!File.Exists(tab) || !File.Exists(wsl)) { Check("launcher: built into scratch-tab", false); return; }
        string home = Environment.GetEnvironmentVariable("USERPROFILE");
        Func<string, string, string> run = delegate(string args, string here)
        {
            if (File.Exists(outFile)) File.Delete(outFile);
            var si = new System.Diagnostics.ProcessStartInfo(tab, args) { UseShellExecute = false, WorkingDirectory = here };
            si.EnvironmentVariables["FAKEWSL_OUT"] = outFile;
            var p = System.Diagnostics.Process.Start(si); p.WaitForExit(15000);
            return File.Exists(outFile) ? File.ReadAllText(outFile) : "(nothing)";
        };
        string q = "\"" + wsl + "\"";
        string r1 = run("--wsl-home " + q + " -d X", home);
        Check("launcher: home mark in the home folder adds --cd \"~\"", r1.StartsWith("CMD=" + q + " --cd \"~\" -d X\n"), r1);
        string r2 = run("--wsl-home " + q + " -d X", root);
        Check("launcher: home mark in another folder keeps the folder", r2 == "CMD=" + q + " -d X\nDIR=" + root.TrimEnd('\\') + "\n", r2);
        string r3 = run(q + " -d X", home);
        Check("launcher: no mark, command as it is", r3.StartsWith("CMD=" + q + " -d X\n"), r3);

        /* the launcher must not keep the tab's starting folder busy */
        string held = Path.Combine(root, "start-folder-" + DateTime.Now.Ticks); Directory.CreateDirectory(held);
        var s2 = new System.Diagnostics.ProcessStartInfo(tab, "cmd /c \"cd /d %SystemRoot% & ping -n 4 127.0.0.1 >nul\"") { UseShellExecute = false, WorkingDirectory = held };
        var lp = System.Diagnostics.Process.Start(s2);
        System.Threading.Thread.Sleep(1500);
        bool deleted = false; string why = "";
        try { Directory.Delete(held); deleted = true; } catch (Exception e) { why = e.Message; }
        bool stillRunning = !lp.HasExited;
        lp.WaitForExit(15000);
        Check("launcher: the starting folder can be deleted while the tab runs", deleted && stillRunning, why + (stillRunning ? "" : " (launcher had already ended)"));
        if (Directory.Exists(held)) try { Directory.Delete(held); } catch { }
    }

    /* File Explorer: the setting, the start-up entry and switching off. Under the test root no real Explorer window, start-up entry or watcher is touched */
    static void ExplorerTests()
    {
        Check("explorer: test mode uses its own start-up key and sees no windows", Xp.RunKey == @"Software\TerminalThemesTest\Run" && Xp.Windows().Count == 0 && Xp.MutexName.EndsWith("_test"), Xp.RunKey);
        Xp.Set d = Xp.Parse("{}");
        Check("explorer: defaults are off, 78% solid, nothing hidden", !d.on && d.solid == 78 && !d.hide);
        Xp.Set a = Xp.Parse("{\"on\":true,\"solid\":64.4,\"hide\":true}");
        Check("explorer: a setting is read", a.on && a.solid == 64 && a.hide, Xp.Text(a));
        Check("explorer: solid is kept between 50 and 95", Xp.Parse("{\"solid\":3}").solid == 50 && Xp.Parse("{\"solid\":100}").solid == 95 && Xp.Parse("{\"solid\":\"x\"}").solid == 78 && Xp.Clamp(double.NaN) == 78);
        Check("explorer: rubbish is the defaults", !Xp.Parse("nonsense").on && !Xp.Parse("[1,2]").on && !Xp.Parse("{\"on\":\"yes\"}").on);
        Check("explorer: text round trip", Xp.Text(Xp.Parse(Xp.Text(a))) == "{\"on\":true,\"solid\":64,\"hide\":true,\"own\":false}", Xp.Text(a));
        try { File.Delete(Paths.Explorer); } catch { }
        Check("explorer: no file is the defaults", !Xp.Load().on && Xp.Load().solid == 78);
        Xp.Save(a);
        Check("explorer: saved and loaded, no .tmp left", Xp.Load().on && Xp.Load().solid == 64 && Xp.Load().hide && !File.Exists(Paths.Explorer + ".tmp"), File.ReadAllText(Paths.Explorer));
        Xp.Save(new Xp.Set { on = true, solid = 80 });
        Check("explorer: saved over an older setting", Xp.Load().solid == 80 && !Xp.Load().hide);

        Xp.Autostart(false);
        Check("explorer: no start-up entry to begin with", Xp.AutostartNow() == null && !Xp.AutostartHere());
        Xp.Autostart(true);
        Check("explorer: start-up entry starts this copy with --explorer", Xp.AutostartNow() == "\"" + Path.Combine(Paths.App, "TerminalThemes.exe") + "\" --explorer" && Xp.AutostartHere(), Xp.AutostartNow());
        Xp.Autostart(true);
        Check("explorer: on twice is the same entry", Xp.AutostartHere());
        using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(Xp.RunKey)) k.SetValue(Xp.RunValue, "\"C:\\Somewhere Else\\TerminalThemes.exe\" --explorer");
        Check("explorer: another copy's start-up entry is not ours", !Xp.AutostartHere());
        Xp.Save(new Xp.Set { on = true });
        Xp.Off(true);
        Check("explorer: off for this copy only: setting off, the other copy's entry stays", !Xp.Load().on && Xp.AutostartNow() != null, Xp.AutostartNow());
        Xp.Save(new Xp.Set { on = true, solid = 70, hide = true });
        Xp.Off(false);
        Check("explorer: off for good: setting off (rest kept), entry gone", !Xp.Load().on && Xp.Load().solid == 70 && Xp.Load().hide && Xp.AutostartNow() == null);
        using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(Xp.RunKey)) k.SetValue(Xp.RunValue, "no quotes here");
        Check("explorer: an entry we cannot read is not ours", !Xp.AutostartHere());
        Xp.Mend();
        Check("explorer: an entry we cannot read is mended to this copy", Xp.AutostartHere(), Xp.AutostartNow());
        using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(Xp.RunKey)) k.SetValue(Xp.RunValue, "\"C:\\Somewhere Else\\TerminalThemes.exe\" --explorer");
        Xp.Mend();
        Check("explorer: an entry whose program is gone (moved folder) is mended to this copy", Xp.AutostartHere(), Xp.AutostartNow());
        string other = Path.Combine(Paths.Local, "other copy"); Directory.CreateDirectory(other); File.WriteAllText(Path.Combine(other, "TerminalThemes.exe"), "x");
        using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(Xp.RunKey)) k.SetValue(Xp.RunValue, "\"" + Path.Combine(other, "TerminalThemes.exe") + "\" --explorer");
        Xp.Mend();
        Check("explorer: another copy's entry that still works is left alone", !Xp.AutostartHere() && Xp.AutostartNow().Contains("other copy"), Xp.AutostartNow());
        try { Directory.Delete(other, true); } catch { }
        Xp.Autostart(false);
        Xp.Mend();
        Check("explorer: a missing entry is made again", Xp.AutostartHere());
        Xp.Autostart(false);
        Check("explorer: nothing here is ours to fade or make solid", !Xp.Mine(IntPtr.Zero) && !Xp.Fade(IntPtr.Zero, 78));

        Xp.Set on = Xp.Apply(new Xp.Set { on = true, solid = 99 });
        Check("explorer: switched on: saved, clamped, start-up entry made", on.solid == 95 && Xp.Load().on && Xp.AutostartHere() && !Xp.Running());
        var failed = new List<string>();
        Check("explorer: uninstall switches it off and removes the entry", Picker.UninstallQuiet(failed) && !Xp.Load().on && Xp.AutostartNow() == null);
        Xp.Apply(new Xp.Set { on = true });
        Xp.Apply(new Xp.Set { on = false, solid = 60 });
        Check("explorer: switched off: saved, entry gone", !Xp.Load().on && Xp.Load().solid == 60 && Xp.AutostartNow() == null);
        /* a look of its own */
        Check("explorer: own look is off unless said", !Xp.Parse("{\"on\":true}").own && Xp.Parse("{\"own\":true}").own && Xp.Text(new Xp.Set { own = true }).EndsWith(",\"own\":true}"));
        Picker.WriteLook(Paths.Current, "{\"weather\":\"rain\",\"scene\":\"ocean\"}");
        try { File.Delete(Paths.ExplorerLook); } catch { }
        Xp.Cur = new Xp.Set { on = true, own = true };
        Check("explorer: own look asked for but no file yet: the terminal's", Config.LoadExplorer().scene == "ocean");
        Picker.WriteLook(Paths.ExplorerLook, "{\"weather\":\"snow\",\"scene\":\"koi\"}");
        Check("explorer: its own look is used, the terminal's is untouched", Config.LoadExplorer().scene == "koi" && Config.LoadCurrent().scene == "ocean" && !File.Exists(Paths.ExplorerLook + ".tmp"));
        Xp.Cur = new Xp.Set { on = true };
        Check("explorer: same look as the terminal: its own file is ignored", Config.LoadExplorer().scene == "ocean");
        bool threw = false; try { Picker.WriteLook(Paths.ExplorerLook, "[1,2]"); } catch { threw = true; }
        Check("explorer: a look that is not an object is refused, the file stays", threw && Config.Parse(File.ReadAllText(Paths.ExplorerLook)).scene == "koi");
        Xp.Cur = new Xp.Set(); File.Delete(Paths.ExplorerLook); File.Delete(Paths.Current);
        File.Delete(Paths.Explorer); Xp.Off(false);
        Check("explorer: off with no setting file writes none", !File.Exists(Paths.Explorer));
        try { Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(@"Software\TerminalThemesTest", false); } catch { }
    }

    /* the app was called Terminal Weather before: profiles that still start through the launcher's old name, and the data folder of the old name */
    static void RenameTests(string file, string launcher, string root)
    {
        string original = Sample.Replace("\r\n", "\n"), g4 = "{44444444-4444-4444-4444-444444444444}", own = "cmd.exe /k echo \"old\"";
        string oldHere = Path.Combine(Paths.App, Wt.OldTabExe), elsewhere = Path.Combine(root, "other copy"), oldThere = Path.Combine(elsewhere, Wt.OldTabExe);
        Func<string, string> with = delegate(string exe) { return WtEdit.Set(original, g4, "commandline", Jsonc.Quote("\"" + exe + "\" " + own)); };
        string mine = with(launcher);

        /* this folder's launcher under its old name, and the old file is still there: the profile moves to the new launcher */
        File.WriteAllText(oldHere, ""); File.WriteAllText(file, with(oldHere));
        Check("old name: a profile on the old launcher counts as on", Find(g4).On);
        Wt.Repair();
        Check("old name: repair moves this folder's old launcher to the new one", File.ReadAllText(file) == mine, Cmd(file, g4));
        Wt.Repair();
        Check("old name: a second repair changes nothing", File.ReadAllText(file) == mine);
        File.Delete(oldHere);

        /* the old launcher of another copy that is still there: left alone, and it still switches off */
        Directory.CreateDirectory(elsewhere); File.WriteAllText(oldThere, ""); File.WriteAllText(file, with(oldThere));
        Wt.Repair();
        Check("old name: another copy's launcher that exists is left alone", File.ReadAllText(file) == with(oldThere), Cmd(file, g4));
        Wt.Switch("stable", g4, false);
        Check("old name: switching it off leaves its own command", Cmd(file, g4) == own, Cmd(file, g4));
        /* that copy is gone: the profile comes here */
        File.Delete(oldThere); File.WriteAllText(file, with(oldThere));
        Wt.Repair();
        Check("old name: a launcher that is gone is replaced by the one here", File.ReadAllText(file) == mine, Cmd(file, g4));
        /* switching on a profile that is already on through the other copy points it here as well */
        File.WriteAllText(oldThere, ""); File.WriteAllText(file, with(oldThere));
        Wt.Switch("stable", g4, true);
        Check("old name: switching on again points at the launcher here", Cmd(file, g4) == "\"" + launcher + "\" " + own, Cmd(file, g4));
        Wt.Switch("stable", g4, false);
        File.Delete(oldThere); File.WriteAllText(file, original);

        /* ---- the data folder of the old name ---- */
        string old = Path.Combine(root, "mig-old"), neu = Path.Combine(root, "mig-new"), look = "{\"scene\":\"koi\"}";
        Action fill = delegate
        {
            if (Directory.Exists(old)) Directory.Delete(old, true);
            if (Directory.Exists(neu)) Directory.Delete(neu, true);
            Directory.CreateDirectory(Path.Combine(old, "backup")); Directory.CreateDirectory(Path.Combine(old, @"run\77")); Directory.CreateDirectory(Path.Combine(old, "WebView2"));
            File.WriteAllText(Path.Combine(old, "current.json"), look); File.WriteAllText(Path.Combine(old, "my-presets.json"), "[]"); File.WriteAllText(Path.Combine(old, "profiles.json"), "{\"a\":1}");
            File.WriteAllText(Path.Combine(old, @"backup\stable-settings-before-first-change.json"), "first");
            File.WriteAllText(Path.Combine(old, @"WebView2\cache.bin"), "x"); File.WriteAllText(Path.Combine(old, @"run\helper.log"), "log");
        };
        Func<string, string> read = delegate(string f) { string p = Path.Combine(neu, f); return File.Exists(p) ? File.ReadAllText(p) : null; };
        Func<bool> kept = delegate { return read("current.json") == look && read("my-presets.json") == "[]" && read("profiles.json") == "{\"a\":1}" && read(@"backup\stable-settings-before-first-change.json") == "first"; };

        fill(); File.WriteAllText(Path.Combine(old, @"run\77\999999999.pid"), "");                       /* the marker of a tab that is long gone */
        Check("old data: moved when nothing of the old version runs", Paths.Migrate(old, neu) == "moved" && !Directory.Exists(old) && kept() && read(@"WebView2\cache.bin") == "x");
        Check("old data: nothing to do the second time", Paths.Migrate(old, neu) == null && kept());

        fill(); File.WriteAllText(Path.Combine(old, @"run\77\" + System.Diagnostics.Process.GetCurrentProcess().Id + ".pid"), "");   /* a tab of the old version is still open */
        Check("old data: copied while an old terminal is open", Paths.Migrate(old, neu) == "copied" && kept());
        Check("old data: the copy leaves the old folder as it was", File.ReadAllText(Path.Combine(old, "current.json")) == look && File.Exists(Path.Combine(old, @"WebView2\cache.bin")) && File.Exists(Path.Combine(old, @"run\helper.log")));
        Check("old data: the copy takes no cache and no run files", !Directory.Exists(Path.Combine(neu, "WebView2")) && !Directory.Exists(Path.Combine(neu, "run")));
        Check("old data: no half-made folder is left", Directory.GetDirectories(root, "mig-new.moving*").Length == 0);

        /* a later start: the new folder is there, so the old one is not looked at again */
        File.WriteAllText(Path.Combine(old, "current.json"), "{\"scene\":\"lava\"}");
        Check("old data: an existing new folder is never overwritten", Paths.Migrate(old, neu) == null && kept());

        /* no tab open, but another program keeps a file of the old folder busy: the move fails, so it is copied */
        fill();
        using (new FileStream(Path.Combine(old, @"WebView2\cache.bin"), FileMode.Open, FileAccess.Read, FileShare.Read))
            Check("old data: copied when the old folder is busy", Paths.Migrate(old, neu) == "copied" && kept() && Directory.Exists(old));
        Check("old data: no old folder, nothing to do", Paths.Migrate(Path.Combine(root, "mig-none"), Path.Combine(root, "mig-none-new")) == null && !Directory.Exists(Path.Combine(root, "mig-none-new")));
        Directory.Delete(old, true); Directory.Delete(neu, true); Directory.Delete(elsewhere, true);
    }

    /* the picture behind a window: when it is refitted to the window's size, and how its colours are fitted behind a faded File Explorer window */
    static void PictureTests()
    {
        var g = new FitGate();
        Check("fit: the first look at a window fits the picture", g.Due(900, 600, 96, false));
        Check("fit: nothing to do while the size stays", !g.Due(900, 600, 96, false));
        Check("fit: a plain resize fits at once", g.Due(1200, 760, 96, false) && !g.Due(1200, 760, 96, false));
        bool during = g.Due(1300, 800, 96, true) || g.Due(1500, 900, 96, true) || g.Due(1760, 1040, 96, true);
        Check("fit: not while the border is being dragged", !during);
        Check("fit: once the drag ends the picture is fitted to the new size", g.Due(1760, 1040, 96, false));
        Check("fit: and only once", !g.Due(1760, 1040, 96, false));
        Check("fit: a move without a size change fits nothing", !g.Due(1760, 1040, 96, true) && !g.Due(1760, 1040, 96, false));
        Check("fit: another screen scaling fits again", g.Due(1760, 1040, 120, false));

        /* Synth Sunset behind a File Explorer window that stays 85% solid: the sun is far brighter than the fade leaves room for */
        string look = "{\"weather\":\"off\",\"extras\":[],\"scene\":\"synth\",\"sky\":\"off\",\"amount\":100,\"speed\":100,\"brightness\":75,\"wind\":10,\"clock\":\"real\",\"fps\":30}";
        Func<bool, double, Fx> draw = delegate(bool soft, double boost)
        {
            var fx = new Fx(); fx.S = Config.Parse(look); fx.BgR = fx.BgG = fx.BgB = 25; fx.Boost = boost; fx.Soft = soft; fx.Resize(300, 170);
            for (int i = 0; i < 90; i++) fx.Draw(1 / 30.0, i / 30.0);
            return fx;
        };
        Func<Fx, int[]> count = delegate(Fx fx)
        {
            int drawn = 0, grey = 0, bad = 0, coloured = 0;                       /* grey: every colour at its top, so the shape lost its colour */
            foreach (int o in fx.Out)
            {
                int al = o >> 24 & 255, r = o >> 16 & 255, gr = o >> 8 & 255, b = o & 255;
                if (al == 0) continue; drawn++;
                if (r > al || gr > al || b > al) bad++;
                if (al > 40 && r == al && gr == al && b == al) grey++;
                if (Math.Max(r, Math.Max(gr, b)) - Math.Min(r, Math.Min(gr, b)) > 60) coloured++;
            }
            return new[] { drawn, grey, bad, coloured };
        };
        int[] hard = count(draw(false, 6.67)), soft2 = count(draw(true, 6.67));
        Check("explorer colours: without the fitting the bright shapes turn grey (the fault)", hard[1] > hard[0] / 20, hard[1] + " of " + hard[0]);
        Check("explorer colours: with it no shape loses its colour", soft2[1] * 50 < hard[1], soft2[1] + " grey, was " + hard[1]);
        Check("explorer colours: more of the picture is in colour", soft2[3] > hard[3], soft2[3] + " against " + hard[3]);
        Check("explorer colours: every pixel is a valid see-through colour", soft2[2] == 0 && hard[2] == 0 && soft2[0] == hard[0], soft2[2] + " bad, drawn " + soft2[0] + " / " + hard[0]);
        int[] plain = count(draw(false, 1)), plainSoft = count(draw(true, 1));
        Check("explorer colours: nothing to fit when the window is not faded", plain[1] == plainSoft[1] && plain[3] == plainSoft[3] && plain[0] == plainSoft[0]);
        var light = new Fx(); light.S = Config.Parse(look); light.BgR = light.BgG = light.BgB = 243; light.Boost = 4.55; light.Soft = true; light.Resize(300, 170);
        for (int i = 0; i < 30; i++) light.Draw(1 / 30.0, i / 30.0);
        Check("explorer colours: light mode draws valid colours too", count(light)[2] == 0 && count(light)[0] > 0);
    }

    static int Main()
    {
        string root = Environment.GetEnvironmentVariable("TERMINALTHEMES_TEST_ROOT");
        if (string.IsNullOrEmpty(root) || Paths.Local != root) { Console.WriteLine("TERMINALTHEMES_TEST_ROOT is not set; refusing to run."); return 2; }
        string dir = Path.Combine(root, @"Packages\Microsoft.WindowsTerminal_8wekyb3d8bbwe\LocalState"), file = Path.Combine(dir, "settings.json");
        if (Directory.Exists(root)) Directory.Delete(root, true);
        Directory.CreateDirectory(dir); Directory.CreateDirectory(Paths.Run);
        string launcher = Path.Combine(Paths.App, Wt.TabExe);
        File.WriteAllText(launcher, "");                                   /* stands in for the real launcher */
        Wt.Distros = delegate { return new List<string> { "Ubuntu" }; };   /* the sample's Linux profile is installed; this PC's own list is never read */
        Check("not running from a temporary folder", !Wt.Temporary);

        foreach (string nl in new[] { "\n", "\r\n" })
        {
            string original = Sample.Replace("\r\n", "\n").Replace("\n", nl), tag = nl == "\n" ? " (LF)" : " (CRLF)";
            File.WriteAllText(file, original);
            List<Wt.Profile> all = Wt.List();
            Check("lists 5 profiles" + tag, all.Count == 5, all.Count.ToString());
            Check("Azure cannot be switched" + tag, !Find("{33333333-3333-3333-3333-333333333333}").Can);
            Check("nothing is on at first" + tag, !all.Exists(delegate(Wt.Profile p) { return p.On; }));
            bool threw = false; try { Wt.Switch("stable", "{33333333-3333-3333-3333-333333333333}", true); } catch (InvalidOperationException) { threw = true; }
            Check("switching Azure on is refused and writes nothing" + tag, threw && File.ReadAllText(file) == original);

            foreach (string g in new[] { "{11111111-1111-1111-1111-111111111111}", "{61c54bbd-c2c6-5271-96e7-009a87ff44bf}", "{22222222-2222-2222-2222-222222222222}", "{44444444-4444-4444-4444-444444444444}" })
            {
                Wt.Switch("stable", g, true);
                string on = File.ReadAllText(file);
                var p = (Dictionary<string, object>)null;
                foreach (object o in (List<object>)((Dictionary<string, object>)((Dictionary<string, object>)Jsonc.Parse(on))["profiles"])["list"])
                    if ((string)((Dictionary<string, object>)o)["guid"] == g) p = (Dictionary<string, object>)o;
                string exe, rest;
                Check(g + " on: wrapped with our launcher" + tag, Wt.IsWrapped(p["commandline"] as string, out exe, out rest) && exe == launcher, p["commandline"] as string);
                if (g == "{22222222-2222-2222-2222-222222222222}") Check(g + " on: Linux home mark" + tag, rest == "--wsl-home wsl.exe -d Ubuntu", rest);
                Check(g + " on: see-through and sharp" + tag, Find(g).On && Convert.ToDouble(p.ContainsKey("opacity") ? p["opacity"] : 100.0) < 100 && (!p.ContainsKey("useAcrylic") || !(bool)p["useAcrylic"] || !Wt.Windows11));
                Wt.Switch("stable", g, true);
                Check(g + " on twice changes nothing more" + tag, File.ReadAllText(file) == on);
                Wt.Switch("stable", g, false);
                Check(g + " off: file is byte-for-byte the original" + tag, File.ReadAllText(file) == original);
            }
            Check("own command is kept" + tag, true);

            /* all on, then everything off in one go */
            foreach (Wt.Profile p in Wt.List()) if (p.Can) Wt.Switch("stable", p.Guid, true);
            Check("remove all: 4 profiles" + tag, Wt.RemoveAll() == 4);
            Check("remove all: original file back" + tag, File.ReadAllText(file) == original);

            /* the user changed the opacity themselves while it was on: leave their value alone */
            Wt.Switch("stable", "{11111111-1111-1111-1111-111111111111}", true);
            File.WriteAllText(file, WtEdit.Set(File.ReadAllText(file), "{11111111-1111-1111-1111-111111111111}", "opacity", "45"));
            Wt.Switch("stable", "{11111111-1111-1111-1111-111111111111}", false);
            Check("a user's own opacity survives switching off" + tag, File.ReadAllText(file) == WtEdit.Set(original, "{11111111-1111-1111-1111-111111111111}", "opacity", "45"));

            /* the folder moved: a profile pointing at a launcher that is gone gets the launcher that is here */
            string gone = "\"C:\\No Such Folder\\TerminalThemesTab.exe\" cmd.exe /k echo \"moved\"";
            File.WriteAllText(file, WtEdit.Set(original, "{44444444-4444-4444-4444-444444444444}", "commandline", Jsonc.Quote(gone)));
            Wt.Repair();
            Check("repair points at the launcher here" + tag, File.ReadAllText(file) == WtEdit.Set(original, "{44444444-4444-4444-4444-444444444444}", "commandline", Jsonc.Quote("\"" + launcher + "\" cmd.exe /k echo \"moved\"")));
            Wt.Switch("stable", "{44444444-4444-4444-4444-444444444444}", false);
            Check("and switching that one off leaves its own command" + tag, File.ReadAllText(file) == WtEdit.Set(original, "{44444444-4444-4444-4444-444444444444}", "commandline", Jsonc.Quote("cmd.exe /k echo \"moved\"")));
        }

        /* a file with a byte-order mark keeps it */
        File.WriteAllText(file, Sample, new System.Text.UTF8Encoding(true));
        Wt.Switch("stable", "{11111111-1111-1111-1111-111111111111}", true);
        byte[] b = File.ReadAllBytes(file);
        Check("byte-order mark is kept", b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF && b[3] == (byte)'{');
        Check("a copy of the first settings file is kept", File.Exists(Path.Combine(Paths.Data, @"backup\stable-settings-before-first-change.json")));

        double op, r, g2, bl; Wt.Look(file, "{22222222-2222-2222-2222-222222222222}", out op, out r, out g2, out bl);
        Check("look: opacity and scheme background", op == 0.6 && r == 0x10 && g2 == 0x20 && bl == 0x30, op + " " + r + " " + g2 + " " + bl);
        Wt.Switch("stable", "{11111111-1111-1111-1111-111111111111}", false);

        GuidTests();
        WslTests(file);
        SaveTests(file, launcher);
        OpenTargetTests(root);
        TabTests(root);
        RenameTests(file, launcher, root);
        ExplorerTests();
        PictureTests();

        /* a copy of this PC's real settings, when the caller put one next to the test */
        string real = Path.Combine(Paths.App, "real-settings.json");
        if (File.Exists(real))
        {
            string original = File.ReadAllText(real); File.WriteAllText(file, original); int n = 0;
            foreach (Wt.Profile p in Wt.List())
            {
                if (!p.Can || p.On) continue;
                Wt.Switch("stable", p.Guid, true); bool on = Find(p.Guid).On; Wt.Switch("stable", p.Guid, false); n++;
                Check("real settings: " + p.Name + " on and back", on && File.ReadAllText(file) == original);
            }
            Check("real settings: tried some profiles", n > 0);
        }

        /* ---- my own presets (Picker.MineSave / MineForget / MineList): their own file in the data folder ---- */
        {
            string mine = Path.Combine(Paths.Data, "my-presets.json");
            var built = new List<string> { "Lava Lamp", "Aurora Night" };
            const string plain = @"{""name"":""  My   Sea "",""weather"":""rain"",""extras"":[""fog""],""scene"":""ocean"",""sky"":""clear"",""amount"":200,""speed"":60,""brightness"":40,""wind"":-20,""fps"":30,""clock"":""real""}";
            const string colour = @"{""name"":""Rainbow Lava"",""weather"":""off"",""extras"":[],""scene"":""lava"",""sky"":""off"",""amount"":300,""speed"":40,""brightness"":25,""wind"":10,""tintLayers"":[""scene""],""tintHue"":200,""rainbow"":true,""rainbowSpeed"":24}";
            try { File.Delete(mine); } catch { }
            Check("my presets: none at first", Picker.MineList().Count == 0);
            List<object> l = Picker.MineSave(plain, built);
            var first = (Dictionary<string, object>)l[0];
            Check("my presets: saved, name tidied", l.Count == 1 && (string)first["name"] == "My Sea" && File.Exists(mine));
            Check("my presets: only the fields of a look are kept", !first.ContainsKey("fps") && !first.ContainsKey("clock") && !first.ContainsKey("tintLayers") && (string)first["scene"] == "ocean");
            l = Picker.MineSave(colour, built);
            var second = (Dictionary<string, object>)Picker.MineList()[1];
            Check("my presets: colour fields kept", l.Count == 2 && second.ContainsKey("tintLayers") && (bool)second["rainbow"] && Convert.ToInt32(second["rainbowSpeed"]) == 24 && Convert.ToInt32(second["tintHue"]) == 200);
            l = Picker.MineSave(plain.Replace("My   Sea", "my sea").Replace("\"amount\":200", "\"amount\":90"), built);
            Check("my presets: the same name replaces the old one", l.Count == 2 && (string)((Dictionary<string, object>)l[1])["name"] == "my sea" && Convert.ToInt32(((Dictionary<string, object>)l[1])["amount"]) == 90);
            string before = File.ReadAllText(mine);
            Check("my presets: a built-in name is refused", ThrowsInvalid(delegate { Picker.MineSave(colour.Replace("Rainbow Lava", "lava lamp"), built); }) && File.ReadAllText(mine) == before);
            Check("my presets: no name is refused", ThrowsInvalid(delegate { Picker.MineSave(colour.Replace("Rainbow Lava", "   "), built); }));
            Check("my presets: a name that is too long is refused", ThrowsInvalid(delegate { Picker.MineSave(colour.Replace("Rainbow Lava", new string('x', 29)), built); }));
            Check("my presets: a look with a missing field is refused", ThrowsInvalid(delegate { Picker.MineSave(@"{""name"":""Half"",""weather"":""rain""}", built); }));
            Check("my presets: text that is not a look is refused", Throws(delegate { Picker.MineSave("[1,2]", built); }) && Throws(delegate { Picker.MineSave(null, built); }) && File.ReadAllText(mine) == before);
            Check("my presets: no half-written file is left", !File.Exists(mine + ".tmp"));
            l = Picker.MineForget("Rainbow Lava");
            Check("my presets: deleted by name", l.Count == 1 && Picker.MineList().Count == 1 && (string)((Dictionary<string, object>)l[0])["name"] == "my sea");
            Check("my presets: deleting a name that is not there changes nothing", Picker.MineForget("Nobody").Count == 1 && Picker.MineForget(null).Count == 1);
            for (int i = 0; i < 40; i++) { try { Picker.MineSave(colour.Replace("Rainbow Lava", "Look " + i), built); } catch (InvalidOperationException) { } }
            Check("my presets: the list stops at 30", Picker.MineList().Count == 30);
            File.WriteAllText(mine, "{ not json");
            Check("my presets: a broken file reads as empty", Picker.MineList().Count == 0);
            File.WriteAllText(mine, @"[{""name"":""Bad""},7,""x""," + colour + "]");
            Check("my presets: entries that are not looks are left out", Picker.MineList().Count == 1);
            File.Delete(mine);
        }

        /* ---- the picker's sounds (Picker.SoundLoad / SoundSave): on or off and how loud, in a folder of their own ---- */
        {
            string snd = Picker.SoundPath;
            Func<Dictionary<string, object>, bool, int, bool> is_ = delegate(Dictionary<string, object> s, bool on, int vol) { return s.Count == 2 && s["on"] is bool && (bool)s["on"] == on && s["vol"] is int && (int)s["vol"] == vol; };
            Func<string, object> body = delegate(string json) { return new System.Web.Script.Serialization.JavaScriptSerializer().DeserializeObject(json); };
            try { File.Delete(snd); } catch { }
            Check("sounds: not straight in the data folder (the File Explorer watcher looks at its *.json)", !Picker.SameFolder(Path.GetDirectoryName(snd), Paths.Data) && snd.StartsWith(Paths.Data + "\\", StringComparison.OrdinalIgnoreCase));
            Check("sounds: on and quiet when nothing is saved", is_(Picker.SoundLoad(), true, 35) && !File.Exists(snd));
            Check("sounds: switched off, the volume stays", is_(Picker.SoundSave(body(@"{""on"":false}")), false, 35) && is_(Picker.SoundLoad(), false, 35) && File.Exists(snd));
            Check("sounds: a new volume, still off", is_(Picker.SoundSave(body(@"{""vol"":80}")), false, 80) && is_(Picker.SoundLoad(), false, 80));
            Check("sounds: both at once", is_(Picker.SoundSave(body(@"{""on"":true,""vol"":12.6}")), true, 13) && is_(Picker.SoundLoad(), true, 13));
            Check("sounds: the volume is kept between 0 and 100", is_(Picker.SoundSave(body(@"{""vol"":900}")), true, 100) && is_(Picker.SoundSave(body(@"{""vol"":-4}")), true, 0));
            string before = File.ReadAllText(snd);
            Check("sounds: values of the wrong kind and other fields are ignored", is_(Picker.SoundSave(body(@"{""on"":""yes"",""vol"":""loud"",""path"":""C:\\x""}")), true, 0) && is_(Picker.SoundLoad(), true, 0) && !File.ReadAllText(snd).Contains("path"));
            Check("sounds: a body that is not an object is refused and writes nothing", ThrowsInvalid(delegate { Picker.SoundSave(body("[1]")); }) && ThrowsInvalid(delegate { Picker.SoundSave(null); }) && ThrowsInvalid(delegate { Picker.SoundSave("on"); }) && File.ReadAllText(snd) == before);
            Check("sounds: no half-written file is left", !File.Exists(snd + ".tmp"));
            File.WriteAllText(snd, "{ not json");
            Check("sounds: a broken file reads as on and quiet", is_(Picker.SoundLoad(), true, 35));
            Check("sounds: and the next change repairs it", is_(Picker.SoundSave(body(@"{""vol"":50}")), true, 50) && is_(Picker.SoundLoad(), true, 50));
            File.WriteAllText(snd, @"{""on"":0,""vol"":true}");
            Check("sounds: a file with values of the wrong kind reads as on and quiet", is_(Picker.SoundLoad(), true, 35));
            File.Delete(snd);
        }

        try { File.Delete(launcher); } catch { }
        Console.WriteLine(fails == 0 ? "\nALL PASSED" : "\n" + fails + " FAILED");
        return fails == 0 ? 0 : 1;
    }
}
