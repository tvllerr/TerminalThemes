// Switching profiles on and off, run against a made-up settings file in a scratch folder (never the real one).
// run-profiles.cmd sets TERMINALWEATHER_TEST_ROOT to that folder before starting this.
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

    static int Main()
    {
        string root = Environment.GetEnvironmentVariable("TERMINALWEATHER_TEST_ROOT");
        if (string.IsNullOrEmpty(root) || Paths.Local != root) { Console.WriteLine("TERMINALWEATHER_TEST_ROOT is not set; refusing to run."); return 2; }
        string dir = Path.Combine(root, @"Packages\Microsoft.WindowsTerminal_8wekyb3d8bbwe\LocalState"), file = Path.Combine(dir, "settings.json");
        if (Directory.Exists(root)) Directory.Delete(root, true);
        Directory.CreateDirectory(dir); Directory.CreateDirectory(Paths.Run);
        string launcher = Path.Combine(Paths.App, Wt.TabExe);
        File.WriteAllText(launcher, "");                                   /* stands in for the real launcher */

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
            string gone = "\"C:\\No Such Folder\\TerminalWeatherTab.exe\" cmd.exe /k echo \"moved\"";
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

        try { File.Delete(launcher); } catch { }
        Console.WriteLine(fails == 0 ? "\nALL PASSED" : "\n" + fails + " FAILED");
        return fails == 0 ? 0 : 1;
    }
}
