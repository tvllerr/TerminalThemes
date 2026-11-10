/* Tests for src/Wt.cs (Jsonc + WtEdit). Prints PASS/FAIL per case, exits 1 on any failure. Never writes the real settings file. */
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

static class WtTests
{
    static int fails, passes;

    static void Case(string name, Func<bool> f)
    {
        bool ok; string why = "";
        try { ok = f(); } catch (Exception e) { ok = false; why = "  (threw " + e.GetType().Name + ": " + e.Message + ")"; }
        Console.WriteLine((ok ? "PASS " : "FAIL ") + name + why);
        if (ok) passes++; else fails++;
    }

    static bool Throws<T>(Action a) where T : Exception
    {
        try { a(); } catch (T) { return true; }
        return false;
    }

    /* Deep equality of parsed trees. */
    static bool Deep(object a, object b)
    {
        if (a == null || b == null) return a == null && b == null;
        var da = a as Dictionary<string, object>; var db = b as Dictionary<string, object>;
        if (da != null || db != null)
        {
            if (da == null || db == null || da.Count != db.Count) return false;
            foreach (var kv in da) { object v; if (!db.TryGetValue(kv.Key, out v) || !Deep(kv.Value, v)) return false; }
            return true;
        }
        var la = a as List<object>; var lb = b as List<object>;
        if (la != null || lb != null)
        {
            if (la == null || lb == null || la.Count != lb.Count) return false;
            for (int i = 0; i < la.Count; i++) if (!Deep(la[i], lb[i])) return false;
            return true;
        }
        return a.GetType() == b.GetType() && a.Equals(b);
    }

    static List<object> Profiles(object root)
    {
        object p = ((Dictionary<string, object>)root)["profiles"];
        return p as List<object> ?? (List<object>)((Dictionary<string, object>)p)["list"];
    }

    static Dictionary<string, object> FindP(object root, string guid)
    {
        foreach (object o in Profiles(root))
        {
            var d = o as Dictionary<string, object>; object g;
            if (d != null && d.TryGetValue("guid", out g) && g is string && string.Equals((string)g, guid, StringComparison.OrdinalIgnoreCase)) return d;
        }
        throw new Exception("test: no profile " + guid);
    }

    /* b must equal a everywhere except profile `guid`, which has `key` set to val (or removed). */
    static bool Same(string a, string b, string guid, string key, object val, bool removed)
    {
        object oa = Jsonc.Parse(a), ob = Jsonc.Parse(b);
        var p = FindP(oa, guid);
        if (removed) p.Remove(key); else p[key] = val;
        return Deep(oa, ob);
    }

    /* Replaces the one and only copy of `a` in s. */
    static string Rep(string s, string a, string b)
    {
        int i = s.IndexOf(a, StringComparison.Ordinal);
        if (i < 0 || s.IndexOf(a, i + 1, StringComparison.Ordinal) >= 0) throw new Exception("test: fragment not found once: " + a);
        return s.Substring(0, i) + b + s.Substring(i + a.Length);
    }

    /* Style variants of the sample: 0 = 4 spaces + LF, 1 = 4 spaces + CRLF, 2 = tabs + LF. */
    static string Conv(string s, int v)
    {
        s = s.Replace("\r\n", "\n");
        if (v == 1) s = s.Replace("\n", "\r\n");
        if (v == 2) s = s.Replace("    ", "\t");
        return s;
    }

    const string G1 = "{61c54bbd-c2c6-5271-96e7-009a87ff44bf}", G2 = "{0caa0dad-35be-5f56-a8ff-afceeeaa6101}", G3 = "{b453ae62-4e3d-5e58-b989-0a998ec441b8}",
        G4 = "{11111111-2222-3333-4444-555555555555}", G5 = "{22222222-2222-3333-4444-555555555555}", G6 = "{33333333-2222-3333-4444-555555555555}",
        G7 = "{44444444-2222-3333-4444-555555555555}", G8 = "{55555555-2222-3333-4444-555555555555}", G9 = "{66666666-2222-3333-4444-555555555555}",
        G10 = "{77777777-2222-3333-4444-555555555555}", G11 = "{88888888-2222-3333-4444-555555555555}";

    static readonly string Sample = @"// Windows Terminal settings (test copy)
{
    ""$schema"": ""https://aka.ms/terminal-profiles-schema"",
    ""defaultProfile"": ""{99999999-0000-0000-0000-000000000001}"",
    ""profiles"":
    {
        ""defaults"": {},
        ""list"":
        [
            {
                ""commandline"": ""cmd.exe /k echo {574e775e-4f2a-5b96-ac1e-a2962a402336}"",
                ""guid"": ""{61c54bbd-c2c6-5271-96e7-009a87ff44bf}"",
                ""name"": ""Windows PowerShell""
            },
            {
                ""guid"": ""{0caa0dad-35be-5f56-a8ff-afceeeaa6101}"",
                ""name"": ""Command Prompt"", /* the old one */
                ""hidden"": false
            },
            {
                ""guid"": ""{b453ae62-4e3d-5e58-b989-0a998ec441b8}"",
                ""name"": ""Azure"",
                ""source"": ""Windows.Terminal.Azure"",
            },
            {
                ""guid"": ""{11111111-2222-3333-4444-555555555555}"",
                ""name"": ""Comment after"" // trailing note
            },
            {
                ""guid"": ""{22222222-2222-3333-4444-555555555555}""
            },
            { ""guid"": ""{33333333-2222-3333-4444-555555555555}"", ""name"": ""six"" },
            { ""name"": ""only guid inline"", ""guid"": ""{44444444-2222-3333-4444-555555555555}"" },
            { ""guid"": ""{55555555-2222-3333-4444-555555555555}"" },
            {""guid"":""{66666666-2222-3333-4444-555555555555}"",""name"":""nine""},
            { ""guid"": ""{77777777-2222-3333-4444-555555555555}"", ""name"": ""ten"", },
            {
                // the guid
                ""guid"": ""{88888888-2222-3333-4444-555555555555}"",
                /* about name */
                ""name"": ""eleven"",
                ""font"":
                {
                    ""face"": ""Cascadia Mono""
                }
            }
        ]
    },
    ""schemes"": [],
    ""actions"": [ { ""command"": ""copy"", ""keys"": ""ctrl+c"" } ] // tail
}
";

    static int Main()
    {
        string S = Conv(Sample, 0);

        /* 1. Parse */
        string p1 = "\uFEFF" + @"// head comment
{ /* c1 */ ""a"": 1, ""b"": [1, -2, 3.5, -0.25e2, 1E3, 0, 12345678901,], // x
  ""c"": { ""d"": ""\u00e9\""q\\"", ""e"": null, ""f"": true, ""g"": false, ""h"": [], ""i"": {} },
  ""s"": ""// not a comment { /* nor this */"", ""a"": 2,
}";
        Case("parse: comments, trailing commas, BOM, nesting, escapes, numbers, dup key", delegate
        {
            var r = (Dictionary<string, object>)Jsonc.Parse(p1);
            var b = (List<object>)r["b"]; var c = (Dictionary<string, object>)r["c"];
            double[] want = { 1, -2, 3.5, -25, 1000, 0, 12345678901 };
            bool nums = b.Count == want.Length; for (int i = 0; nums && i < want.Length; i++) nums = b[i] is double && (double)b[i] == want[i];
            return r.Count == 4 && (double)r["a"] == 2 && nums && (string)c["d"] == "\u00e9\"q\\" && c.ContainsKey("e") && c["e"] == null
                && (bool)c["f"] && !(bool)c["g"] && ((List<object>)c["h"]).Count == 0 && ((Dictionary<string, object>)c["i"]).Count == 0
                && (string)r["s"] == "// not a comment { /* nor this */";
        });
        Case("parse: bare values and all escapes", delegate
        {
            return (double)Jsonc.Parse(" 42 ") == 42 && (string)Jsonc.Parse("\"x\"") == "x" && Jsonc.Parse("null") == null
                && (string)Jsonc.Parse(@"""\""\\\/\b\f\n\r\t\u0041\u65e5""") == "\"\\/\b\f\n\r\tA\u65e5";
        });
        Case("parse: test sample", delegate { return Profiles(Jsonc.Parse(S)).Count == 11; });

        /* 2. Set replacing an existing value */
        Case("set replace: string value, rest byte-identical", delegate
        {
            string r = WtEdit.Set(S, G1, "name", Jsonc.Quote("New name"));
            return r == Rep(S, "\"name\": \"Windows PowerShell\"", "\"name\": \"New name\"") && Same(S, r, G1, "name", "New name", false);
        });
        Case("set replace: bool next to a comment", delegate
        {
            string r = WtEdit.Set(S, G2, "hidden", "true");
            return r == Rep(S, "\"hidden\": false", "\"hidden\": true") && Same(S, r, G2, "hidden", true, false);
        });
        Case("set replace: multi-line object value with an object", delegate
        {
            string r = WtEdit.Set(S, G11, "font", "{ \"size\": 9 }");
            var want = new Dictionary<string, object>(); want["size"] = 9.0;
            return r == Rep(S, "{\n                    \"face\": \"Cascadia Mono\"\n                }", "{ \"size\": 9 }") && Same(S, r, G11, "font", want, false);
        });

        /* 3. Set adding a key, 5. add then remove gives the original back */
        string[][] adds = {
            new[] { G1, "\"name\": \"Windows PowerShell\"\n            }", "\"name\": \"Windows PowerShell\",\n                \"opacity\": 70\n            }", "multi-line" },
            new[] { G2, "\"hidden\": false\n            }", "\"hidden\": false,\n                \"opacity\": 70\n            }", "multi-line, comment on an earlier member" },
            new[] { G3, "\"source\": \"Windows.Terminal.Azure\",\n            }", "\"source\": \"Windows.Terminal.Azure\",\n                \"opacity\": 70,\n            }", "trailing comma" },
            new[] { G4, "\"name\": \"Comment after\" // trailing note\n", "\"name\": \"Comment after\", // trailing note\n                \"opacity\": 70\n", "comment after last member" },
            new[] { G5, "\"guid\": \"" + G5 + "\"\n", "\"guid\": \"" + G5 + "\",\n                \"opacity\": 70\n", "only guid, multi-line" },
            new[] { G6, "\"name\": \"six\" }", "\"name\": \"six\", \"opacity\": 70 }", "single-line" },
            new[] { G7, "\"guid\": \"" + G7 + "\" }", "\"guid\": \"" + G7 + "\", \"opacity\": 70 }", "single-line, guid last" },
            new[] { G8, "{ \"guid\": \"" + G8 + "\" }", "{ \"guid\": \"" + G8 + "\", \"opacity\": 70 }", "only guid, single-line" },
            new[] { G9, "\"name\":\"nine\"}", "\"name\":\"nine\",\"opacity\":70}", "compact single-line" },
            new[] { G10, "\"name\": \"ten\", }", "\"name\": \"ten\", \"opacity\": 70, }", "single-line, trailing comma" },
            new[] { G11, "                }\n            }", "                },\n                \"opacity\": 70\n            }", "last value is a multi-line object" },
        };
        string[] style = { "4 spaces LF","4 spaces CRLF", "tabs LF" };
        for (int v = 0; v < 3; v++)
            foreach (string[] a in adds)
            {
                string[] c = a; int vv = v; string T = Conv(Sample, vv);
                Case("set add [" + style[vv] + "]: " + c[3], delegate
                {
                    string r = WtEdit.Set(T, c[0], "opacity", "70");
                    return r == Rep(T, Conv(c[1], vv), Conv(c[2], vv)) && Same(T, r, c[0], "opacity", 70.0, false);
                });
                Case("add then remove = original bytes [" + style[vv] + "]: " + c[3], delegate
                {
                    return WtEdit.Remove(WtEdit.Set(T, c[0], "opacity", "70"), c[0], "opacity") == T;
                });
            }
        Case("set add twice keeps order", delegate
        {
            string r = WtEdit.Set(WtEdit.Set(S, G5, "a", "1"), G5, "b", "2");
            return r == Rep(S, "\"guid\": \"" + G5 + "\"\n", "\"guid\": \"" + G5 + "\",\n                \"a\": 1,\n                \"b\": 2\n");
        });

        /* 4. Remove */
        string[][] rems = {
            new[] { G1, "commandline", "                \"commandline\": \"cmd.exe /k echo {574e775e-4f2a-5b96-ac1e-a2962a402336}\",\n", "", "first member" },
            new[] { G1, "name", "\"guid\": \"" + G1 + "\",\n                \"name\": \"Windows PowerShell\"\n", "\"guid\": \"" + G1 + "\"\n", "last member" },
            new[] { G2, "name", "                \"name\": \"Command Prompt\", /* the old one */\n", "", "middle member with its comment" },
            new[] { G2, "hidden", "\"name\": \"Command Prompt\", /* the old one */\n                \"hidden\": false\n", "\"name\": \"Command Prompt\" /* the old one */\n", "last member, comment before it" },
            new[] { G4, "name", "\"guid\": \"" + G4 + "\",\n                \"name\": \"Comment after\" // trailing note\n", "\"guid\": \"" + G4 + "\"\n", "only other member, with line comment" },
            new[] { G3, "source", "                \"source\": \"Windows.Terminal.Azure\",\n", "", "last member with trailing comma" },
            new[] { G11, "name", "                \"name\": \"eleven\",\n", "", "member under a /* */ comment line" },
            new[] { G11, "font", "\"name\": \"eleven\",\n                \"font\":\n                {\n                    \"face\": \"Cascadia Mono\"\n                }\n", "\"name\": \"eleven\"\n", "multi-line value" },
            new[] { G6, "name", "{ \"guid\": \"" + G6 + "\", \"name\": \"six\" }", "{ \"guid\": \"" + G6 + "\" }", "single-line last" },
            new[] { G7, "name", "{ \"name\": \"only guid inline\", \"guid\": \"" + G7 + "\" }", "{ \"guid\": \"" + G7 + "\" }", "single-line first" },
            new[] { G9, "name", "{\"guid\":\"" + G9 + "\",\"name\":\"nine\"}", "{\"guid\":\"" + G9 + "\"}", "compact" },
            new[] { G10, "name", "\"guid\": \"" + G10 + "\", \"name\": \"ten\", }", "\"guid\": \"" + G10 + "\", }", "single-line trailing comma" },
        };
        for (int v = 0; v < 3; v++)
            foreach (string[] a in rems)
            {
                string[] c = a; int vv = v; string T = Conv(Sample, vv);
                Case("remove [" + style[vv] + "]: " + c[4], delegate
                {
                    string r = WtEdit.Remove(T, c[0], c[1]);
                    return r == Rep(T, Conv(c[2], vv), Conv(c[3], vv)) && Same(T, r, c[0], c[1], null, true);
                });
            }
        Case("remove: missing key returns the text unchanged", delegate { return (object)WtEdit.Remove(S, G1, "opacity") == (object)S; });
        Case("remove: all members except guid, one after another", delegate
        {
            string r = WtEdit.Remove(WtEdit.Remove(WtEdit.Remove(S, G1, "name"), G1, "commandline"), G1, "nope");
            return r == Rep(S, "{\n                \"commandline\": \"cmd.exe /k echo {574e775e-4f2a-5b96-ac1e-a2962a402336}\",\n                \"guid\": \"" + G1 + "\",\n                \"name\": \"Windows PowerShell\"\n            }",
                "{\n                \"guid\": \"" + G1 + "\"\n            }");
        });
        Case("remove: duplicate keys all go", delegate
        {
            string t = "{ \"profiles\": [ { \"guid\": \"g\", \"x\": 1, \"x\": 2 } ] }";
            return WtEdit.Remove(t, "g", "x") == "{ \"profiles\": [ { \"guid\": \"g\" } ] }";
        });

        /* 6. Old layout: "profiles" is the array */
        string old = Conv(@"{
    ""defaultProfile"": ""{aaaaaaaa-0000-0000-0000-000000000001}"",
    ""profiles"": [
        { ""guid"": ""{aaaaaaaa-0000-0000-0000-000000000001}"", ""name"": ""a"" },
        {
            ""guid"": ""{AAAAAAAA-0000-0000-0000-000000000002}"",
            ""name"": ""b""
        }
    ]
}", 0);
        Case("old layout: set add + remove round trip", delegate
        {
            string g1 = "{aaaaaaaa-0000-0000-0000-000000000001}", g2 = "{aaaaaaaa-0000-0000-0000-000000000002}";
            string r1 = WtEdit.Set(old, g1, "opacity", "70"), r2 = WtEdit.Set(old, g2, "opacity", "70");
            return Same(old, r1, g1, "opacity", 70.0, false) && Same(old, r2, g2, "opacity", 70.0, false)
                && r2 == Rep(old, "\"name\": \"b\"\n", "\"name\": \"b\",\n            \"opacity\": 70\n")
                && WtEdit.Remove(r1, g1, "opacity") == old && WtEdit.Remove(r2, g2, "opacity") == old;
        });
        Case("old layout: replace and remove", delegate
        {
            string g1 = "{aaaaaaaa-0000-0000-0000-000000000001}";
            string r = WtEdit.Set(old, g1, "name", "\"z\""), q = WtEdit.Remove(old, g1, "name");
            return r == Rep(old, "\"name\": \"a\"", "\"name\": \"z\"") && q == Rep(old, ", \"name\": \"a\" }", " }") && Same(old, q, g1, "name", null, true);
        });

        /* 7. Guid matching */
        Case("guid: match ignores case", delegate
        {
            string r = WtEdit.Set(S, G1.ToUpperInvariant(), "opacity", "70");
            return Same(S, r, G1, "opacity", 70.0, false) && WtEdit.Remove(S, G4.ToUpperInvariant(), "name") == WtEdit.Remove(S, G4, "name");
        });
        Case("guid: only inside defaultProfile is not a profile", delegate
        {
            return Throws<KeyNotFoundException>(delegate { WtEdit.Set(S, "{99999999-0000-0000-0000-000000000001}", "opacity", "70"); });
        });
        Case("guid: only inside a commandline is not a profile", delegate
        {
            return Throws<KeyNotFoundException>(delegate { WtEdit.Set(S, "{574e775e-4f2a-5b96-ac1e-a2962a402336}", "opacity", "70"); })
                && Throws<KeyNotFoundException>(delegate { WtEdit.Remove(S, "{574E775E-4f2a-5b96-ac1e-a2962a402336}", "name"); });
        });

        /* 8. Awkward values */
        string awk = "\"C:\\Program Files\\My App\\run.exe\" -arg \"a b\" %USERPROFILE% & echo \u00e9\u00f1\u65e5\u672c 'q' <tag> \\\\server\\share\\ \t tab \u0001 // {x} \\\"";
        Case("quote: only JSON-required escapes", delegate
        {
            return Jsonc.Quote("\u00e9<>&'%X%") == "\"\u00e9<>&'%X%\"" && Jsonc.Quote("a\"b\\c\n\r\t\u0001") == "\"a\\\"b\\\\c\\n\\r\\t\\u0001\"";
        });
        Case("quote + parse round trip of an awkward commandline", delegate { return (string)Jsonc.Parse(Jsonc.Quote(awk)) == awk; });
        Case("set awkward commandline: replace and add", delegate
        {
            string r1 = WtEdit.Set(S, G1, "commandline", Jsonc.Quote(awk)), r2 = WtEdit.Set(S, G6, "commandline", Jsonc.Quote(awk));
            return Same(S, r1, G1, "commandline", awk, false) && Same(S, r2, G6, "commandline", awk, false)
                && (string)FindP(Jsonc.Parse(r1), G1)["commandline"] == awk && WtEdit.Remove(r2, G6, "commandline") == S;
        });

        /* 9. The real settings.json (read only, kept in memory) */
        string la = Environment.GetEnvironmentVariable("LOCALAPPDATA") ?? "";
        string real = Path.Combine(la, @"Packages\Microsoft.WindowsTerminal_8wekyb3d8bbwe\LocalState\settings.json");
        if (!File.Exists(real)) real = Path.Combine(la, @"Microsoft\Windows Terminal\settings.json");
        string R = File.Exists(real) ? File.ReadAllText(real) : null;
        Case("real settings.json found and parses", delegate { return R != null && Profiles(Jsonc.Parse(R)).Count > 0; });
        if (R != null)
        {
            string test = "\"C:\\Tools\\x.exe\" -c \"echo %TEMP% & dir\" \u00e9";
            var guids = new List<string>(); var had = new List<Dictionary<string, object>>();
            foreach (object o in Profiles(Jsonc.Parse(R)))
            {
                var d = o as Dictionary<string, object>; object g;
                if (d != null && d.TryGetValue("guid", out g) && g is string) { guids.Add((string)g); had.Add(d); }
            }
            bool anyHad = false;
            for (int k = 0; k < guids.Count; k++)
            {
                string g = guids[k]; var d = had[k];
                bool hc = d.ContainsKey("commandline"), ho = d.ContainsKey("opacity"); anyHad |= hc || ho;
                Case("real profile " + (k + 1) + "/" + guids.Count + " " + g + (hc ? " (has commandline)" : "") + (ho ? " (has opacity)" : ""), delegate
                {
                    string t1 = WtEdit.Set(R, g, "commandline", Jsonc.Quote(test)), t2 = WtEdit.Set(t1, g, "opacity", "70");
                    if (!Same(R, t1, g, "commandline", test, false) || !Same(t1, t2, g, "opacity", 70.0, false)) return false;
                    string t3 = ho ? WtEdit.Set(t2, g, "opacity", Num(d["opacity"])) : WtEdit.Remove(t2, g, "opacity");
                    string t4 = hc ? WtEdit.Set(t3, g, "commandline", Jsonc.Quote((string)d["commandline"])) : WtEdit.Remove(t3, g, "commandline");
                    bool sameBytes = !ho && (!hc || R.Contains(Jsonc.Quote((string)d["commandline"])));   /* restoring by Quote gives the same bytes when the file spelled it that way */
                    return Deep(Jsonc.Parse(R), Jsonc.Parse(t4)) && (!sameBytes || t4 == R);
                });
            }
            Case("real: all profiles at once, then undo all", delegate
            {
                string t = R; object want = Jsonc.Parse(R);
                foreach (string g in guids) { t = WtEdit.Set(t, g, "commandline", Jsonc.Quote(test)); t = WtEdit.Set(t, g, "opacity", "70"); var p = FindP(want, g); p["commandline"] = test; p["opacity"] = 70.0; }
                if (!Deep(want, Jsonc.Parse(t))) return false;
                for (int k = 0; k < guids.Count; k++)
                {
                    string g = guids[k]; var d = had[k];
                    t = d.ContainsKey("opacity") ? WtEdit.Set(t, g, "opacity", Num(d["opacity"])) : WtEdit.Remove(t, g, "opacity");
                    t = d.ContainsKey("commandline") ? WtEdit.Set(t, g, "commandline", Jsonc.Quote((string)d["commandline"])) : WtEdit.Remove(t, g, "commandline");
                }
                return Deep(Jsonc.Parse(R), Jsonc.Parse(t)) && (anyHad || t == R);
            });
        }

        /* 10. Errors */
        Case("missing profile throws KeyNotFoundException", delegate
        {
            return Throws<KeyNotFoundException>(delegate { WtEdit.Set(S, "{00000000-0000-0000-0000-000000000000}", "opacity", "70"); })
                && Throws<KeyNotFoundException>(delegate { WtEdit.Remove(S, "{00000000-0000-0000-0000-000000000000}", "opacity"); })
                && Throws<KeyNotFoundException>(delegate { WtEdit.Set("{ \"profiles\": {} }", "g", "a", "1"); })
                && Throws<KeyNotFoundException>(delegate { WtEdit.Set("[]", "g", "a", "1"); });
        });
        string[] bad = { "", "{", "{\"a\":1", "{\"a\" 1}", "[1,,2]", "{,}", "{\"a\":tru}", "\"abc", "/* x", "{} x", "{\"a\":\"\\q\"}", "{\"a\":\"\\u12\"}", "{a:1}", "[1 2]", "{\"a\":1}}", "\"line\nbreak\"" };
        foreach (string b0 in bad)
        {
            string b = b0;
            Case("malformed throws FormatException: " + b.Replace("\n", "\\n"), delegate { return Throws<FormatException>(delegate { Jsonc.Parse(b); }); });
        }
        Case("malformed: message has the offset", delegate
        {
            try { Jsonc.Parse("{\"a\" 1}"); } catch (FormatException e) { return e.Message.Contains("offset 5"); }
            return false;
        });
        Case("WtEdit on malformed text / literal throws FormatException", delegate
        {
            return Throws<FormatException>(delegate { WtEdit.Set("{ \"profiles\": [ { \"guid\": \"g\" } ", "g", "a", "1"); })
                && Throws<FormatException>(delegate { WtEdit.Remove("{ \"profiles\": [ { \"guid\": \"g\", } ]", "g", "a"); })
                && Throws<FormatException>(delegate { WtEdit.Set(S, G1, "opacity", "70 %"); });
        });

        Console.WriteLine();
        Console.WriteLine(fails == 0 ? "ALL " + passes + " PASSED" : fails + " FAILED, " + passes + " passed");
        return fails == 0 ? 0 : 1;
    }

    static string Num(object v) { return ((double)v).ToString("R", CultureInfo.InvariantCulture); }
}
