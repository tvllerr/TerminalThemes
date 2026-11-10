/* Windows Terminal settings.json: a tolerant JSONC reader, and an editor that changes one profile's member in place
   and leaves every other byte of the file (comments, spacing, key order) exactly as it was. */
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

/* One parsed value and where it sits: S = first char, E = one past the last. Objects keep keys, key offsets and values in file order. */
class JNode
{
    public char K; public int S, E; public object V;
    public List<string> Keys = new List<string>(); public List<int> KeyAt = new List<int>(); public List<JNode> Kids = new List<JNode>();
}

static class Jsonc
{
    /* Tolerant JSON reader: line and block comments, trailing commas, a BOM char at the start. Duplicate keys: last wins. */
    public static object Parse(string text) { return Obj(Tree(text)); }

    /* JSON string literal: escapes only ", \ and control chars; everything else stays as it is. */
    public static string Quote(string s)
    {
        var b = new StringBuilder(s.Length + 2).Append('"');
        foreach (char c in s)
        {
            if (c == '"') b.Append("\\\""); else if (c == '\\') b.Append("\\\\");
            else if (c == '\n') b.Append("\\n"); else if (c == '\r') b.Append("\\r"); else if (c == '\t') b.Append("\\t");
            else if (c < ' ') b.Append("\\u").Append(((int)c).ToString("x4"));
            else b.Append(c);
        }
        return b.Append('"').ToString();
    }

    internal static JNode Tree(string t)
    {
        if (t == null) throw new ArgumentNullException("text");
        int i = t.Length > 0 && t[0] == '﻿' ? 1 : 0;
        JNode n = Value(t, ref i);
        i = Skip(t, i);
        if (i < t.Length) throw Bad(i, "text after the end");
        return n;
    }

    static object Obj(JNode n)
    {
        if (n.K == 'o') { var d = new Dictionary<string, object>(); for (int k = 0; k < n.Keys.Count; k++) d[n.Keys[k]] = Obj(n.Kids[k]); return d; }
        if (n.K == 'a') { var l = new List<object>(); foreach (JNode c in n.Kids) l.Add(Obj(c)); return l; }
        return n.V;
    }

    static FormatException Bad(int i, string why) { return new FormatException("Bad JSON at offset " + i + ": " + why); }
    internal static char At(string t, int i) { return i >= 0 && i < t.Length ? t[i] : '\0'; }
    static bool Word(string t, int i, string w) { return i + w.Length <= t.Length && string.CompareOrdinal(t, i, w, 0, w.Length) == 0; }

    /* Skips whitespace and comments of both kinds. */
    internal static int Skip(string t, int i)
    {
        while (i < t.Length)
        {
            char c = t[i];
            if (c == ' ' || c == '\t' || c == '\r' || c == '\n') i++;
            else if (c == '/' && At(t, i + 1) == '/') { while (i < t.Length && t[i] != '\n') i++; }
            else if (c == '/' && At(t, i + 1) == '*') { int e = t.IndexOf("*/", i + 2, StringComparison.Ordinal); if (e < 0) throw Bad(i, "comment never closed"); i = e + 2; }
            else break;
        }
        return i;
    }

    static JNode Value(string t, ref int i)
    {
        i = Skip(t, i);
        if (i >= t.Length) throw Bad(i, "value expected");
        var n = new JNode(); n.S = i; char c = t[i];
        if (c == '{' || c == '[')
        {
            char close = c == '{' ? '}' : ']'; n.K = c == '{' ? 'o' : 'a';
            i = Skip(t, i + 1);
            while (At(t, i) != close)
            {
                if (n.K == 'o')
                {
                    if (At(t, i) != '"') throw Bad(i, "key expected");
                    n.KeyAt.Add(i); n.Keys.Add(Str(t, ref i));
                    i = Skip(t, i); if (At(t, i) != ':') throw Bad(i, "':' expected");
                    i++;
                }
                n.Kids.Add(Value(t, ref i));
                i = Skip(t, i);
                if (At(t, i) == ',') i = Skip(t, i + 1); else if (At(t, i) != close) throw Bad(i, "',' or '" + close + "' expected");
            }
            i++;
        }
        else if (c == '"') { n.K = 's'; n.V = Str(t, ref i); }
        else if (Word(t, i, "true")) { n.K = 'b'; n.V = true; i += 4; }
        else if (Word(t, i, "false")) { n.K = 'b'; n.V = false; i += 5; }
        else if (Word(t, i, "null")) { n.K = 'z'; i += 4; }
        else
        {
            int s = i; double d;
            while (i < t.Length && "+-.0123456789eE".IndexOf(t[i]) >= 0) i++;
            if (i == s || !double.TryParse(t.Substring(s, i - s), NumberStyles.Float, CultureInfo.InvariantCulture, out d)) throw Bad(s, "unexpected character");
            n.K = 'n'; n.V = d;
        }
        n.E = i; return n;
    }

    internal static string Str(string t, ref int i)
    {
        int s = i++; var b = new StringBuilder();
        while (true)
        {
            if (i >= t.Length) throw Bad(s, "string never closed");
            char c = t[i++];
            if (c == '"') return b.ToString();
            if (c < ' ') throw Bad(i - 1, "control character in string");
            if (c != '\\') { b.Append(c); continue; }
            char e = At(t, i++); int h;
            switch (e)
            {
                case '"': case '\\': case '/': b.Append(e); break;
                case 'b': b.Append('\b'); break; case 'f': b.Append('\f'); break;
                case 'n': b.Append('\n'); break; case 'r': b.Append('\r'); break; case 't': b.Append('\t'); break;
                case 'u':
                    if (i + 4 > t.Length || !int.TryParse(t.Substring(i, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out h)) throw Bad(i - 2, "bad \\u escape");
                    b.Append((char)h); i += 4; break;
                default: throw Bad(i - 2, "bad escape");
            }
        }
    }
}

static class WtEdit
{
    /* Sets member `key` of the profile with this guid to `jsonLiteral` (valid JSON text). Only the needed characters change. */
    public static string Set(string text, string guid, string key, string jsonLiteral)
    {
        Jsonc.Tree(jsonLiteral);                                   /* refuse a literal that is not JSON */
        JNode p = Find(text, guid); string t = text;
        int k = Last(p, key);
        if (k >= 0) return t.Substring(0, p.Kids[k].S) + jsonLiteral + t.Substring(p.Kids[k].E);
        int m = p.Keys.Count - 1, ka = p.KeyAt[m], ve = p.Kids[m].E, j = Jsonc.Skip(t, ve);
        bool comma = t[j] == ',';
        int ke = ka; Jsonc.Str(t, ref ke);
        string colon = t.Substring(ke, p.Kids[m].S - ke);           /* copy the last member's "key": spacing */
        if (colon.Trim(' ', '\t') != ":") colon = ": ";
        string member = Jsonc.Quote(key) + colon + jsonLiteral;
        int ls = LineStart(t, ka);
        if (Blank(t, ls, ka))                                     /* last member has its own line: add a new line after it */
        {
            int e = Tail(t, comma ? j + 1 : ve);
            if (Jsonc.At(t, e) == '\r' || Jsonc.At(t, e) == '\n')
            {
                string nl = ls >= 2 && t[ls - 2] == '\r' ? "\r\n" : "\n";
                t = t.Insert(e, nl + t.Substring(ls, ka - ls) + member + (comma ? "," : ""));
                return comma ? t : t.Insert(ve, ",");
            }
        }
        string gap = " ";                                         /* same line: copy the gap between the last two members */
        if (m > 0) { int pc = Jsonc.Skip(t, p.Kids[m - 1].E) + 1; if (Blank(t, pc, ka)) gap = t.Substring(pc, ka - pc); }
        return comma ? t.Insert(j + 1, gap + member + ",") : t.Insert(ve, "," + gap + member);
    }

    /* Removes member `key` (and its comma) from the profile with this guid. Unchanged text when the key is not there. */
    public static string Remove(string text, string guid, string key)
    {
        JNode p = Find(text, guid); int r = Last(p, key);
        if (r < 0) return text;
        int dups = 0; foreach (string s in p.Keys) if (s == key) dups++;
        string t = text; int ka = p.KeyAt[r], ve = p.Kids[r].E, j = Jsonc.Skip(t, ve);
        bool comma = t[j] == ',';
        int pc = r > 0 && !comma ? Jsonc.Skip(t, p.Kids[r - 1].E) : -1;   /* the comma before goes when the last member goes */
        int ls = LineStart(t, ka), e = Tail(t, comma ? j + 1 : ve);
        if (Blank(t, ls, ka) && (Jsonc.At(t, e) == '\r' || Jsonc.At(t, e) == '\n'))
        {
            e += t[e] == '\r' && Jsonc.At(t, e + 1) == '\n' ? 2 : 1;   /* own line(s): drop them whole, with any comment at the end */
            t = t.Remove(ls, e - ls);
        }
        else if (comma)
        {
            e = j + 1; while (e < t.Length && (t[e] == ' ' || t[e] == '\t')) e++;
            t = t.Remove(ka, e - ka);
        }
        else
        {
            int s = ka; while (s > p.S + 1 && (t[s - 1] == ' ' || t[s - 1] == '\t')) s--;
            t = t.Remove(s, ve - s);
        }
        if (pc >= 0) t = t.Remove(pc, 1);
        return dups > 1 && key != "guid" ? Remove(t, guid, key) : t;
    }

    static JNode Find(string text, string guid)
    {
        JNode list = Get(Jsonc.Tree(text), "profiles");
        if (list != null && list.K == 'o') list = Get(list, "list");
        if (list != null && list.K == 'a')
            foreach (JNode p in list.Kids)
            {
                JNode g = Get(p, "guid");
                if (g != null && g.K == 's' && string.Equals((string)g.V, guid, StringComparison.OrdinalIgnoreCase)) return p;
            }
        throw new KeyNotFoundException("No profile with guid " + guid);
    }

    static JNode Get(JNode o, string key) { if (o.K != 'o') return null; int k = Last(o, key); return k < 0 ? null : o.Kids[k]; }
    static int Last(JNode o, string key) { for (int k = o.Keys.Count - 1; k >= 0; k--) if (o.Keys[k] == key) return k; return -1; }
    static int LineStart(string t, int i) { while (i > 0 && t[i - 1] != '\n') i--; return i; }
    static bool Blank(string t, int s, int e) { for (int i = s; i < e; i++) if (" \t\r\n".IndexOf(t[i]) < 0) return false; return true; }

    /* From i, skips spaces, tabs and one comment that ends on this line; stops at the line break or anything else. */
    static int Tail(string t, int i)
    {
        while (Jsonc.At(t, i) == ' ' || Jsonc.At(t, i) == '\t') i++;
        if (Jsonc.At(t, i) == '/' && Jsonc.At(t, i + 1) == '/') { while (i < t.Length && t[i] != '\r' && t[i] != '\n') i++; return i; }
        if (Jsonc.At(t, i) == '/' && Jsonc.At(t, i + 1) == '*')
        {
            int c = t.IndexOf("*/", i + 2, StringComparison.Ordinal);
            if (c < 0 || t.IndexOf('\n', i, c - i) >= 0) return i;
            i = c + 2; while (Jsonc.At(t, i) == ' ' || Jsonc.At(t, i) == '\t') i++;
        }
        return i;
    }
}
