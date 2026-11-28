// Terminal Themes effects. A straight port of the canvas code in assets/picker.html (pixel style only),
// drawn into a small "art pixel" buffer. Sizes below are in art pixels unless noted.
using System;
using System.Collections.Generic;

public sealed class Settings
{
    public string weather = "off", scene = "none", sky = "off";
    public bool fog, fireflies, aurora, shoot, birds, fireworks;
    public double amount = 220, speed = 100, bright = 35, wind = 15;
    public bool clockReal = true;
    public double hour = 12;
    public int fps = 30;
    public bool tintScene, tintWeather, tintExtras, rainbow;     /* recolouring: which layers, and whether the colour cycles */
    public double tintHue = 200, rainbowSpeed = 30;              /* hue 0-359; seconds for one full loop of colours */

    public bool Animated { get { return weather != "off" || scene != "none" || sky != "off" || fog || fireflies || aurora || shoot || birds || fireworks; } }
}

public sealed partial class Fx
{
    public Settings S = new Settings();
    public int W = 1, H = 1;
    public int[] Out = new int[1];                 // BGRA premultiplied, what the backdrop window shows
    public double BgR = 69, BgG = 51, BgB = 31;    // the terminal's own background colour
    public double Boost = 3.33;                    // makes up for the terminal covering the backdrop (1 / see-through share)
    public bool Soft;                              // behind a faded File Explorer window: fit the colours into the room the fade leaves (OutSoft) instead of cutting each one off

    float[] buf = new float[4];                    // the picture as it should look in the terminal, RGB + how much the effects cover
    float[] sk = new float[4];                     // sky layer (sun, moon, clouds), RGBA
    int skRows = 1;
    readonly Random rng = new Random();
    double T, B, SP, A, dens = 1;
    float fr, fg, fb, fa;                          // current fill colour

    sealed class Pt { public double x, y, z, t, s, v, vx, vy, w, life, p, dx, dy; public int c, l, kind; public bool on, big, br; }

    double Rnd() { return rng.NextDouble(); }
    int RndI(int n) { return n <= 0 ? 0 : rng.Next(n); }
    static int Rd(double v) { return (int)Math.Floor(v + 0.5); }
    static double Clamp(double v) { return v < 0 ? 0 : v > 1 ? 1 : v; }
    static double[] Mix(double[] a, double[] b, double t) { return new double[] { a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, a[2] + (b[2] - a[2]) * t }; }
    static double[] C(double r, double g, double b) { return new double[] { r, g, b }; }

    /* recolouring, same sums as the picker preview: while it is on, every colour keeps its light/dark value but takes the tint's hue */
    bool tintOn; double tR = 1, tG = 1, tB = 1, tL = 1;
    void SetHue(double hue)
    {
        double h = ((hue % 360) + 360) % 360 / 60, x = 1 - Math.Abs(h % 2 - 1);
        if (h < 1) { tR = 1; tG = x; tB = 0; } else if (h < 2) { tR = x; tG = 1; tB = 0; } else if (h < 3) { tR = 0; tG = 1; tB = x; }
        else if (h < 4) { tR = 0; tG = x; tB = 1; } else if (h < 5) { tR = x; tG = 0; tB = 1; } else { tR = 1; tG = 0; tB = x; }
        tL = 0.299 * tR + 0.587 * tG + 0.114 * tB;
    }
    void Tint(ref double r, ref double g, ref double b)
    {
        double y = Math.Min(0.8, (0.299 * r + 0.587 * g + 0.114 * b) / 255), k;      /* capped so white things (snow, stars) still take the colour */
        if (y <= tL) { k = y / tL * 255; r = Math.Round(tR * k); g = Math.Round(tG * k); b = Math.Round(tB * k); return; }
        k = (y - tL) / (1 - tL);
        r = Math.Round((tR + (1 - tR) * k) * 255); g = Math.Round((tG + (1 - tG) * k) * 255); b = Math.Round((tB + (1 - tB) * k) * 255);
    }

    void Col(double r, double g, double b, double a) { if (tintOn) Tint(ref r, ref g, ref b); fr = (float)r; fg = (float)g; fb = (float)b; fa = (float)Clamp(a); }
    void Col(double[] c, double a) { Col(c[0], c[1], c[2], a); }
    void Rect(int x, int y, int w, int h)
    {
        if (fa <= 0) return;
        int x0 = x < 0 ? 0 : x, y0 = y < 0 ? 0 : y, x1 = x + w > W ? W : x + w, y1 = y + h > H ? H : y + h;
        for (int yy = y0; yy < y1; yy++)
        {
            int i = (yy * W + x0) * 4;
            for (int xx = x0; xx < x1; xx++, i += 4)
            {
                buf[i] += (fr - buf[i]) * fa; buf[i + 1] += (fg - buf[i + 1]) * fa; buf[i + 2] += (fb - buf[i + 2]) * fa; buf[i + 3] += (1 - buf[i + 3]) * fa;
            }
        }
    }
    void R(double x, double y, int w, int h) { Rect(Rd(x), Rd(y), w, h); }

    /* sky layer drawing: normal "over" blending onto a see-through layer, plus erase */
    void SkRect(int x, int y, int w, int h, bool erase)
    {
        int x0 = x < 0 ? 0 : x, y0 = y < 0 ? 0 : y, x1 = x + w > W ? W : x + w, y1 = y + h > skRows ? skRows : y + h;
        for (int yy = y0; yy < y1; yy++)
        {
            int i = (yy * W + x0) * 4;
            for (int xx = x0; xx < x1; xx++, i += 4)
            {
                float da = sk[i + 3];
                if (erase) { sk[i + 3] = da * (1 - fa); continue; }
                float oa = fa + da * (1 - fa);
                if (oa <= 0) continue;
                sk[i] = (fr * fa + sk[i] * da * (1 - fa)) / oa; sk[i + 1] = (fg * fa + sk[i + 1] * da * (1 - fa)) / oa; sk[i + 2] = (fb * fa + sk[i + 2] * da * (1 - fa)) / oa;
                sk[i + 3] = oa;
            }
        }
    }
    void Disc(double x, double y, int r, int maxY, bool erase)
    {
        int X = Rd(x), Y = Rd(y), top = Math.Min(r, maxY);
        for (int yy = -r; yy <= top; yy++)
        {
            int half = (int)Math.Floor(Math.Sqrt(r * r - yy * yy) + 0.5);
            SkRect(X - half, Y + yy, 2 * half, 1, erase);
        }
    }

    /* ---------- set-up ---------- */

    List<Pt> P = new List<Pt>(), STARS = new List<Pt>(), FF = new List<Pt>(), EMB = new List<Pt>(), SSL = new List<Pt>();
    sealed class Cloud { public double x, y, sp; public int[] dx, r; }
    List<Cloud> CLOUDS = new List<Cloud>();
    static readonly int[][] PAL = MakePal();
    static int[][] MakePal()
    {
        int[] at = { 0, 8, 16, 24, 31, 36 };
        int[][] col = { new[] { 60, 10, 5 }, new[] { 157, 0, 6 }, new[] { 251, 73, 52 }, new[] { 254, 128, 25 }, new[] { 250, 189, 47 }, new[] { 251, 241, 199 } };
        var pal = new int[37][];
        for (int v = 0; v <= 36; v++)
        {
            int s = 0; while (s < at.Length - 2 && v > at[s + 1]) s++;
            double t = (v - at[s]) / (double)(at[s + 1] - at[s]);
            pal[v] = new int[3];
            for (int k = 0; k < 3; k++) pal[v][k] = (int)Math.Round(col[s][k] + (col[s + 1][k] - col[s][k]) * t);
        }
        return pal;
    }
    void ColPal(int v, double a) { v = v < 0 ? 0 : v > 36 ? 36 : v; Col(PAL[v][0], PAL[v][1], PAL[v][2], a); }

    public void Resize(int w, int h)
    {
        W = Math.Max(8, w); H = Math.Max(8, h);
        EntStop();                                              /* an entrance under way ends with the old size (Ent.cs) */
        buf = new float[W * H * 4]; sk = new float[W * H * 4]; Out = new int[W * H];
        skRows = Math.Min(H, Math.Max((int)Math.Ceiling(H * 0.32) + 16, 26));
        dens = Math.Max(1, Math.Min(6, W * H / 45000.0));       /* the preview stage was about 300 x 150; keep its density in bigger windows */
        int i, j;
        P.Clear(); for (i = 0; i < (int)(900 * dens); i++) P.Add(new Pt { x = Rnd(), y = Rnd(), z = Rnd(), t = Rnd() * 6.28 });
        STARS.Clear(); for (i = 0; i < (int)(70 * dens); i++) STARS.Add(new Pt { x = Rnd(), y = Rnd() * 0.55, t = Rnd() * 6.28, s = 0.5 + Rnd() * 1.5 });
        CLOUDS.Clear();
        int nc = Math.Max(3, Math.Min(24, Rd(W / 42.0)));
        for (i = 0; i < nc; i++)
        {
            int nb = 4 + RndI(3); var cl = new Cloud { dx = new int[nb], r = new int[nb] };
            for (j = 0; j < nb; j++)
            {
                double mid = 1 - Math.Abs(j - (nb - 1) / 2.0) / nb;
                cl.dx[j] = j * 5 + Rd(Rnd() * 2); cl.r[j] = Rd(3 + mid * 4 + Rnd() * 2);
            }
            cl.x = (i + Rnd() * 0.6) / nc; cl.y = 9 + Rd(Rnd() * 11); cl.sp = 0.6 + Rnd() * 0.8;
            CLOUDS.Add(cl);
        }
        FF.Clear(); for (i = 0; i < (int)(26 * dens); i++) FF.Add(new Pt { x = Rnd(), y = 0.25 + Rnd() * 0.7, p = Rnd() * 6.28, s = 0.6 + Rnd() * 0.8 });
        EMB.Clear(); SSL.Clear(); LT_bolt.Clear(); LT_flash = 0;
        FireInit(); CfInit(); CityInit(); WfInit(); AqInit(); LanInit(); SfInit(); CrInit(); LvInit();
    }

    /* ---------- sky ---------- */

    double HourNow()
    {
        if (!S.clockReal) return S.hour;
        DateTime d = DateTime.Now; return d.Hour + d.Minute / 60.0 + d.Second / 3600.0;
    }
    static double MoonPhase()                         /* 0 new, 0.5 full */
    {
        double days = (DateTime.UtcNow - new DateTime(2000, 1, 6, 18, 14, 0, DateTimeKind.Utc)).TotalDays;
        double p = (days / 29.530588) % 1; return p < 0 ? p + 1 : p;
    }
    void DrawSky(double dt, double time)
    {
        double h = HourNow(), b = S.bright / 100;
        double df = Clamp((h - 5.25) / 1.5) * Clamp((18.75 - h) / 1.5);
        double dk = Math.Max(0, 1 - Math.Min(Math.Abs(h - 6), Math.Abs(h - 18)) / 1.5);
        double[] tint = Mix(Mix(C(35, 55, 110), C(131, 165, 152), df), C(254, 128, 25), dk * 0.8);
        int gh = (int)(H * 0.7), i, k;
        for (int y = 0; y < gh; y++) { Col(tint, b * 0.6 * (1 - y / (double)gh)); Rect(0, y, W, 1); }

        double nf = 1 - df;
        if (nf > 0.02) for (i = 0; i < STARS.Count; i++)
        {
            Pt s = STARS[i]; double tw = 0.55 + 0.45 * Math.Sin(s.t + time * s.s);
            Col(235, 219, 178, Clamp(b * 1.6) * nf * tw); Rect(Rd(s.x * W), Rd(s.y * H), 1, 1);
        }

        Array.Clear(sk, 0, skRows * W * 4);
        double f = (h - 6) / 12;
        if (f > -0.06 && f < 1.06)
        {
            double X = f * W, Y = H * (0.32 - 0.24 * Math.Sin(Math.PI * Clamp(f)));
            Col(250, 189, 47, .14); Disc(X, Y, 14, 99, false);
            Col(250, 189, 47, .28); Disc(X, Y, 10, 99, false);
            Col(Mix(C(250, 189, 47), C(254, 128, 25), dk), 1); Disc(X, Y, 7, 99, false);
            Col(Mix(C(251, 241, 199), C(250, 189, 47), dk), 1); Disc(X - 1, Y - 1, 4, 99, false);
        }
        double hm = (h - 18 + 24) % 24; if (hm > 23) hm -= 24;
        if (hm > -0.7 && hm < 12.7)
        {
            double fm = hm / 12, MX = fm * W, MY = H * (0.32 - 0.24 * Math.Sin(Math.PI * Clamp(fm)));
            double p = MoonPhase(), lit = (1 - Math.Cos(2 * Math.PI * p)) / 2;
            Col(213, 196, 161, 1); Disc(MX, MY, 6, 99, false);
            Col(168, 153, 132, 1); SkRect(Rd(MX) - 2, Rd(MY) - 2, 2, 1, false); SkRect(Rd(MX) + 1, Rd(MY) + 2, 1, 1, false);
            Col(0, 0, 0, .88); Disc(MX + (p < 0.5 ? -1 : 1) * 12 * lit, MY, 6, 99, true);
        }
        if (S.sky == "cloudy")
        {
            double[] light = Mix(Mix(C(102, 92, 84), C(213, 196, 161), df), C(254, 128, 25), dk * 0.45), dark = Mix(light, C(29, 32, 33), 0.3);
            for (i = 0; i < CLOUDS.Count; i++)
            {
                Cloud cl = CLOUDS[i];
                cl.x += dt * (0.006 + S.wind / 100 * 0.05) * (S.speed / 100) * cl.sp * (300.0 / Math.Max(300, W));
                if (cl.x > 1) cl.x -= 1; else if (cl.x < 0) cl.x += 1;
                double cxp = cl.x * (W + 80) - 50;
                Col(dark, 1); for (k = 0; k < cl.dx.Length; k++) Disc(cxp + cl.dx[k], cl.y + 1, cl.r[k], 1, false);
                Col(light, 1); for (k = 0; k < cl.dx.Length; k++) Disc(cxp + cl.dx[k], cl.y - 1, cl.r[k], 0, false);
            }
        }
        float ga = (float)Math.Min(0.9, b * 1.3);
        int n = skRows * W;
        for (i = 0; i < n; i++)
        {
            float a = sk[i * 4 + 3] * ga; if (a <= 0) continue;
            int o = i * 4, q = i * 4;
            buf[o] += (sk[q] - buf[o]) * a; buf[o + 1] += (sk[q + 1] - buf[o + 1]) * a; buf[o + 2] += (sk[q + 2] - buf[o + 2]) * a; buf[o + 3] += (1 - buf[o + 3]) * a;
        }
    }

    /* ---------- fire: the classic "doom fire" grid, heat 0..36 rising from the bottom row ---------- */

    int FW = 1, FH = 1, ftime; const int fcell = 2; byte[] FIRE = new byte[1]; double facc;
    void FireInit()
    {
        FW = (int)Math.Ceiling(W / (double)fcell); FH = Math.Max(4, (int)Math.Ceiling(H * 0.8 / fcell));
        FIRE = new byte[FW * FH];
        for (int x = 0; x < FW; x++) FIRE[(FH - 1) * FW + x] = 36;
        if (S.weather == "fire") for (int n = 0; n < 90; n++) FireStep();
    }
    void FireStep()
    {
        double rows = Math.Max(4, (0.12 + S.amount / 600 * 0.55) * H / fcell), q = 36 / rows; int qi = (int)Math.Floor(q); double qf = q - qi;
        ftime += 1;
        int bas = (FH - 1) * FW;
        for (int bx = 0; bx < FW; bx++)
        {
            double nz = Math.Sin(bx * 0.21 + ftime * 0.11) + Math.Sin(bx * 0.083 - ftime * 0.07) + Math.Sin(bx * 0.47 + ftime * 0.23) * 0.6;
            FIRE[bas + bx] = (byte)Rd(36 * Clamp(0.64 + nz * 0.15 + (Rnd() - 0.5) * 0.28));
        }
        double gust = S.wind / 50 + Math.Sin(ftime * 0.045) * 0.22;
        for (int x = 0; x < FW; x++) for (int y = 1; y < FH; y++)
        {
            int src = y * FW + x, r = RndI(3) - 1;
            double push = gust + Math.Sin(ftime * 0.09 + y * 0.35 + x * 0.05) * 0.25;
            if (Rnd() < Math.Abs(push)) r += push > 0 ? 1 : -1;
            int dst = src - FW + r; if (dst < 0) continue;
            int v = FIRE[src] - qi - (Rnd() < qf ? 1 : 0);
            FIRE[dst] = (byte)(v > 0 ? v : 0);
        }
    }
    bool fireWarm;
    void DrawFire(double dt)
    {
        if (!fireWarm) { fireWarm = true; for (int n = 0; n < 90; n++) FireStep(); }
        facc += dt * (S.speed / 100) * 28;
        int steps = 0; while (facc >= 1 && steps < 3) { FireStep(); facc -= 1; steps++; }
        if (facc > 3) facc = 0;
        double b = Math.Min(1, S.bright / 100 * 1.5), sp = S.speed / 100; int oy = H - FH * fcell;
        double tall = (0.12 + S.amount / 600 * 0.55) * H;
        int gt = (int)(H - tall * 1.5); double g0 = b * (0.26 + 0.05 * Math.Sin(ftime * 0.3));
        for (int y = Math.Max(0, gt); y < H; y++) { Col(254, 128, 25, g0 * (y - gt) / (double)(H - gt)); Rect(0, y, W, 1); }
        for (int y = 0; y < FH; y++) for (int x = 0; x < FW; x++)
        {
            int v = FIRE[y * FW + x]; if (v == 0) continue;
            ColPal(v, b * Math.Min(1, v / 10.0)); Rect(x * fcell, oy + y * fcell, fcell, fcell);
        }
        double want = dt * sp * (3 + S.amount / 30) * (W / 300.0);
        while (want > 0 && EMB.Count < 160 * dens)
        {
            if (Rnd() < want)
            {
                int ex = RndI(FW), ey = FH - 1 - RndI((int)(tall * 0.7 / fcell) + 1);
                if (ey > 0 && FIRE[ey * FW + ex] > 8)
                {
                    double life = 1.2 + Rnd() * 2;
                    EMB.Add(new Pt { x = ex * fcell, y = oy + ey * fcell, vx = (Rnd() - 0.5) * H * 0.05, vy = -H * (0.1 + Rnd() * 0.2), t = life, life = life, w = Rnd() * 6.28 });
                }
            }
            want -= 1;
        }
        for (int e = EMB.Count - 1; e >= 0; e--)
        {
            Pt m = EMB[e]; m.t -= dt;
            if (m.t <= 0 || m.y < 0) { EMB.RemoveAt(e); continue; }
            m.w += dt * 5;
            m.x += dt * sp * (m.vx + S.wind / 50 * H * 0.12 + Math.Sin(m.w) * H * 0.03);
            m.y += dt * sp * m.vy;
            double f = m.t / m.life;
            ColPal(Rd(12 + f * 22), b * Math.Min(1, f * 2)); Rect(Rd(m.x), Rd(m.y), 1, 1);
        }
    }

    /* ---------- everything that falls: rain, thunderstorm rain, snow, blizzard, leaves, petals ---------- */

    static readonly double[][] LEAF = { C(254, 128, 25), C(214, 93, 14), C(250, 189, 47), C(204, 36, 29), C(215, 153, 33) };
    static readonly double[][] PETAL = { C(211, 134, 155), C(234, 182, 196), C(251, 241, 199), C(211, 134, 155) };
    void DrawFall(double dt)
    {
        string kd = S.weather; double b = S.bright / 100, sp = S.speed / 100, wind = S.wind / 100;
        bool rain = kd == "rain" || kd == "thunder", bliz = kd == "blizzard", leaf = kd == "leaves" || kd == "petals";
        double want = leaf ? Math.Max(6, S.amount / 4) : kd == "thunder" ? S.amount * 1.5 : bliz ? S.amount * 1.5 : S.amount;
        int n = Math.Min(P.Count, Rd(want * dens));
        double fall = kd == "thunder" ? 1.9 : 1.5, dir = S.wind < 0 ? -1 : 1, gust = 1 + 0.45 * Math.Sin(T * 0.8), hw = H / (double)W;
        double[][] cols = kd == "petals" ? PETAL : LEAF;
        if (bliz) { Col(235, 219, 178, b * 0.1 * gust); Rect(0, 0, W, H); }
        for (int i = 0; i < n; i++)
        {
            Pt p = P[i]; double z = 0.35 + p.z * 0.65;
            if (rain) { p.y += dt * sp * fall * z; p.x += dt * sp * fall * z * wind * hw; }
            else if (bliz) { p.t += dt * (2 + p.z * 2); p.y += dt * sp * (0.3 * z + Math.Sin(p.t) * 0.04); p.x += dt * sp * dir * (0.55 + Math.Abs(wind)) * gust * z; }
            else if (leaf) { p.t += dt * sp * (1.2 + p.z * 1.6); p.y += dt * sp * 0.085 * z * (1 + 0.5 * Math.Sin(p.t)); p.x += dt * sp * (wind * 0.28 * z + Math.Sin(p.t * 0.7) * 0.05) * hw; }
            else { p.t += dt * (0.6 + p.z); p.y += dt * sp * 0.16 * z; p.x += dt * (sp * 0.16 * z * wind * 2 + Math.Sin(p.t) * 0.012) * hw; }
            if (p.y > 1.05) { p.y = -0.05; p.x = Rnd(); }
            if (p.x > 1.05) p.x -= 1.1; else if (p.x < -0.05) p.x += 1.1;
            double X = p.x * W, Y = p.y * H, al = b * (0.3 + 0.7 * p.z);
            if (rain)
            {
                double len = 4 * z * (0.6 + sp * 0.5);
                Col(131, 165, 152, al);
                for (int k = 0; k < len; k++) Rect(Rd(X - wind * k), Rd(Y - k), 1, 1);
            }
            else if (bliz) { Col(235, 219, 178, Math.Min(1, al * 1.2)); R(X, Y, p.z > 0.6 ? 3 : 2, 1); }
            else if (leaf)
            {
                Col(cols[i % cols.Length], Math.Min(1, al * 1.9));
                double fl = Math.Sin(p.t * 2.2);                       /* the leaf turns over as it falls */
                if (fl > 0.35) R(X, Y, p.z > 0.5 ? 3 : 2, 1); else if (fl < -0.35) R(X, Y, 1, 2); else R(X, Y, 2, p.z > 0.5 ? 2 : 1);
            }
            else { Col(235, 219, 178, al); int s = p.z > 0.75 ? 2 : 1; Rect(Rd(X), Rd(Y), s, s); }
        }
    }

    /* ---------- lightning: a jagged bolt with side branches and a double flash ---------- */

    double LT_next = 1.2, LT_flash; List<int[]> LT_bolt = new List<int[]>();
    void DrawLightning(double dt)
    {
        LT_next -= dt * SP;
        if (LT_next <= 0)
        {
            LT_next = 2 + Rnd() * 5; LT_flash = 1; LT_bolt.Clear();
            double x = W * (0.15 + Rnd() * 0.7), end = H * (0.55 + Rnd() * 0.4), dx = 0, run = 0;
            var br = new List<double[]>();
            for (int y = 0; y < end; y++)
            {
                if (run-- <= 0) { dx = (Rnd() - 0.5) * 2.6; run = 2 + Rnd() * 6; }
                x += dx; LT_bolt.Add(new[] { Rd(x), y, 2 });
                if (y > 8 && Rnd() < 0.04) br.Add(new[] { x, y, dx > 0 ? -1.0 : 1.0 });
            }
            foreach (double[] o in br)
            {
                double bx = o[0], len = 8 + Rnd() * 20, d = o[2] * (0.6 + Rnd());
                for (int q = 0; q < len; q++) { bx += d + (Rnd() - 0.5) * 1.5; LT_bolt.Add(new[] { Rd(bx), (int)o[1] + q, 1 }); }
            }
        }
        if (LT_flash > 0)
        {
            LT_flash -= dt * 2.4;
            double f = Math.Max(0, LT_flash), fl = f * (f > 0.55 && f < 0.72 ? 0.2 : 1);
            Col(213, 196, 161, fl * B * 0.45); Rect(0, 0, W, H);
            Col(251, 241, 199, Math.Min(1, fl * (0.45 + B)));
            for (int n = 0; n < LT_bolt.Count; n++) Rect(LT_bolt[n][0], LT_bolt[n][1], LT_bolt[n][2], 1);
        }
    }

    /* ---------- extras ---------- */

    void DrawFog()
    {
        const int c = 4; double drift = T * (5 + S.wind * 0.25);
        double[] st = { 0, B * 0.14, B * 0.3, B * 0.46 };
        for (int y = 0; y < H; y += c)
        {
            double depth = 0.4 + 0.6 * y / H;
            for (int x = 0; x < W; x += c)
            {
                double xx = x - drift;
                double v = Math.Sin(xx * 0.021 + y * 0.013) + Math.Sin(xx * 0.047 + y * 0.09 + T * 0.2) * 0.6 + Math.Sin(y * 0.11 + T * 0.13 + xx * 0.008) * 0.5;
                v = (v / 4.2 + 0.5) * depth;
                int lv = v > 0.6 ? 3 : v > 0.47 ? 2 : v > 0.36 ? 1 : 0;
                if (lv == 0) continue;
                Col(213, 196, 161, st[lv]); Rect(x, y, c, c);
            }
        }
    }
    void DrawFlies()
    {
        for (int i = 0; i < FF.Count; i++)
        {
            Pt f = FF[i]; double t = T * f.s + f.p;
            double X = (f.x + Math.Sin(t * 0.31) * 0.06 + Math.Sin(t * 0.13 + i) * 0.04) * W, Y = (f.y + Math.Cos(t * 0.27 + i) * 0.06) * H;
            double gl = Math.Sin(t * 1.3 + i); gl = gl > 0 ? gl * gl : 0;
            if (gl < 0.04) continue;
            double[] c = i % 3 != 0 ? C(184, 187, 38) : C(250, 189, 47);
            if (gl > 0.4) { Col(c, Math.Min(1, B * 0.9) * gl); R(X - 1, Y, 3, 1); R(X, Y - 1, 1, 3); }
            Col(c, Math.Min(1, B * 2.6) * gl); R(X, Y, 1, 1);
        }
    }
    static readonly double[][] AUR = { C(177, 98, 134), C(131, 165, 152), C(142, 192, 124), C(142, 192, 124), C(184, 187, 38) };
    void DrawAurora()
    {
        double t = T * 0.35, a = Math.Min(1, B * 1.5);
        for (int x = 0; x < W; x += 2)
        {
            double w = Math.Sin(x * 0.035 + t) + Math.Sin(x * 0.011 - t * 0.6) * 1.3 + Math.Sin(x * 0.09 + t * 1.7) * 0.4;
            double inten = Clamp(0.5 + w * 0.3);
            if (inten < 0.08) continue;
            double top = H * (0.05 + 0.05 * Math.Sin(x * 0.017 + t * 0.4)); int seg = (int)Math.Ceiling(H * (0.1 + 0.28 * inten) / 5);
            for (int k = 0; k < 5; k++) { Col(AUR[k], a * inten * (0.14 + k * 0.12)); R(x, top + k * seg, 2, seg); }
        }
    }
    double SS_next = 0.8;
    void DrawShoot(double dt)
    {
        SS_next -= dt * SP;
        if (SS_next <= 0)
        {
            SS_next = 1.5 + Rnd() * 4;
            double d = Rnd() < 0.5 ? -1 : 1, v = 110 + Rnd() * 70, an = 0.3 + Rnd() * 0.4;
            SSL.Add(new Pt { x = W * (0.2 + Rnd() * 0.6), y = H * Rnd() * 0.3, dx = d * Math.Cos(an), dy = Math.Sin(an), v = v, t = 0, life = 0.6 + Rnd() * 0.5 });
        }
        for (int i = SSL.Count - 1; i >= 0; i--)
        {
            Pt s = SSL[i]; s.t += dt * SP;
            if (s.t > s.life) { SSL.RemoveAt(i); continue; }
            s.x += s.dx * s.v * dt * SP; s.y += s.dy * s.v * dt * SP;
            double fade = Math.Sin(Math.PI * s.t / s.life), a = Math.Min(1, B * 2.6) * fade;
            for (int k = 14; k >= 0; k--) { Col(251, 241, 199, a * (1 - k / 15.0)); R(s.x - s.dx * k, s.y - s.dy * k, 1, 1); }
        }
    }

    /* ---------- scenes ---------- */

    /* campfire: a small fire on crossed logs in the bottom right corner */
    const int CFW = 22, CFH = 28; byte[] CFA = new byte[CFW * CFH]; int cft; double cfacc; List<Pt> CFE = new List<Pt>();
    void CfInit() { CFA = new byte[CFW * CFH]; CFE.Clear(); for (int i = 0; i < 50; i++) CfStep(); }
    void CfStep()
    {
        cft++;
        int w = CFW, h = CFH, bas = (h - 1) * w, x, y; double c = (w - 1) / 2.0;
        for (x = 0; x < w; x++)
        {
            double sh = 1 - Math.Abs(x - c) / (c + 1);
            CFA[bas + x] = sh < 0.22 ? (byte)0 : (byte)Rd(36 * Clamp(sh * 1.3 + (Rnd() - 0.5) * 0.35 + Math.Sin(cft * 0.2 + x) * 0.1));
        }
        double lean = S.wind / 120;
        for (x = 0; x < w; x++) for (y = 1; y < h; y++)
        {
            int src = y * w + x, r = RndI(3) - 1;
            if (Rnd() < Math.Abs(lean)) r += lean > 0 ? 1 : -1;
            int dst = src - w + r; if (dst < 0) continue;
            int v = CFA[src] - 1 - (Rnd() < 0.7 ? 1 : 0);
            CFA[dst] = (byte)(v > 0 ? v : 0);
        }
    }
    void DrawCampfire(double dt)
    {
        cfacc += dt * SP * 24;
        int n = 0; while (cfacc >= 1 && n < 3) { CfStep(); cfacc -= 1; n++; }
        if (cfacc > 3) cfacc = 0;
        const int c = 2; int ox = W - CFW * c - 12, by = H - 7, oy = by - CFH * c, mx = ox + CFW; double a = Math.Min(1, B * 2);
        double g0 = B * (0.42 + 0.06 * Math.Sin(cft * 0.35)), gR = 254, gG = 128, gB = 25;
        if (tintOn) Tint(ref gR, ref gG, ref gB);
        float glr = (float)gR, glg = (float)gG, glb = (float)gB;
        for (int y = Math.Max(0, by - 70); y < Math.Min(H, by + 6); y++)
        {
            int i = (y * W + Math.Max(0, mx - 70)) * 4;
            for (int x = Math.Max(0, mx - 70); x < Math.Min(W, mx + 70); x++, i += 4)
            {
                double d = Math.Sqrt((x - mx) * (x - mx) + (y - by) * (y - by)) / 70;
                if (d >= 1) continue;
                float ga = (float)(g0 * (1 - d));
                buf[i] += (glr - buf[i]) * ga; buf[i + 1] += (glg - buf[i + 1]) * ga; buf[i + 2] += (glb - buf[i + 2]) * ga; buf[i + 3] += (1 - buf[i + 3]) * ga;
            }
        }
        Col(80, 73, 69, a); R(ox - 4, by + 1, 5, 3); R(ox + CFW * c - 1, by + 1, 5, 3); R(ox + 6, by + 3, 4, 2); R(ox + CFW * c - 12, by + 3, 5, 2);
        Col(92, 54, 26, a); R(ox + 2, by, CFW * c - 4, 3);
        Col(134, 82, 40, a); R(ox + 7, by - 3, CFW * c - 14, 3); R(ox + 2, by, 2, 3); R(ox + CFW * c - 4, by, 2, 3);
        for (int y = 0; y < CFH; y++) for (int x = 0; x < CFW; x++)
        {
            int v = CFA[y * CFW + x]; if (v == 0) continue;
            ColPal(v, Math.Min(1, B * 1.7) * Math.Min(1, v / 9.0)); Rect(ox + x * c, oy + y * c, c, c);
        }
        if (CFE.Count < 10 && Rnd() < dt * SP * 5) CFE.Add(new Pt { x = mx + (Rnd() - 0.5) * 14, y = by - 16, vx = (Rnd() - 0.5) * 8, t = 0, life = 1 + Rnd() * 1.6 });
        for (int e = CFE.Count - 1; e >= 0; e--)
        {
            Pt m = CFE[e]; m.t += dt * SP;
            if (m.t > m.life) { CFE.RemoveAt(e); continue; }
            m.y -= dt * SP * 22; m.x += dt * SP * (m.vx + S.wind * 0.3 + Math.Sin(m.t * 6 + e) * 6);
            double f = 1 - m.t / m.life;
            ColPal(Rd(12 + f * 22), Math.Min(1, B * 2.2) * f); R(m.x, m.y, 1, 1);
        }
    }

    /* ocean: four rolling wave bands with foam on the crests and a small boat */
    static readonly double[][] OL = { new[] { 0.68, 2, 0.060, 0.9, 80, 115, 120 }, new[] { 0.74, 2.5, 0.045, -1.1, 69, 133, 136 }, new[] { 0.81, 3, 0.034, 1.4, 40, 110, 125 }, new[] { 0.89, 3.5, 0.026, -1.7, 7, 102, 120 } };
    double WaveY(double[] l, double x) { return H * l[0] + l[1] * Math.Sin(x * l[2] + T * l[3]) + l[1] * 0.45 * Math.Sin(x * l[2] * 2.7 - T * l[3] * 1.4); }
    int[] wy = new int[1];
    void DrawOcean()
    {
        double a = Math.Min(1, B * 1.7);
        if (wy.Length != W) wy = new int[W];
        for (int n = 0; n < OL.Length; n++)
        {
            double[] l = OL[n];
            if (n == 2)                                   /* the boat rides the band behind this one */
            {
                int bx = Rd((T * 3.5) % (W + 40)) - 20, by = Rd(WaveY(OL[1], bx + 4)) - 1;
                Col(134, 82, 40, a); Rect(bx, by, 10, 2); Rect(bx + 1, by + 2, 8, 1);
                Col(80, 73, 69, a); Rect(bx + 4, by - 9, 1, 9);
                Col(235, 219, 178, a); for (int k = 0; k < 7; k++) Rect(bx + 5, by - 9 + k, 1 + (int)Math.Floor(k * 0.7), 1);
            }
            int ymin = H, x;
            for (x = 0; x < W; x++) { wy[x] = Rd(WaveY(l, x)); if (wy[x] < ymin) ymin = wy[x]; }
            double wR = l[4], wG = l[5], wB = l[6];
            if (tintOn) Tint(ref wR, ref wG, ref wB);
            float br = (float)wR, bg = (float)wG, bb = (float)wB, ba = (float)(a * 0.62);
            for (int y = Math.Max(0, ymin); y < H; y++)
            {
                int i = y * W * 4;
                for (x = 0; x < W; x++, i += 4)
                {
                    if (y < wy[x]) continue;
                    buf[i] += (br - buf[i]) * ba; buf[i + 1] += (bg - buf[i + 1]) * ba; buf[i + 2] += (bb - buf[i + 2]) * ba; buf[i + 3] += (1 - buf[i + 3]) * ba;
                }
            }
            for (x = 0; x < W; x++)
            {
                if (Math.Sin(x * l[2] + T * l[3]) > 0.78) Col(235, 219, 178, a * 0.9); else Col(131, 165, 152, a * 0.8);
                Rect(x, wy[x], 1, 1);
            }
        }
    }

    /* city skyline: two rows of buildings, windows switch on and off, red lights blink on the masts */
    List<int[]> CFAR = new List<int[]>(), CNEAR = new List<int[]>(); List<Pt> CWIN = new List<Pt>();
    void CityInit()
    {
        CFAR.Clear(); CNEAR.Clear(); CWIN.Clear();
        int x = -2, w, h, wx, wyy;
        while (x < W) { w = 8 + RndI(10); CFAR.Add(new[] { x, w, Rd(H * (0.2 + Rnd() * 0.22)) }); x += w + RndI(3); }
        x = -3;
        while (x < W)
        {
            w = 11 + RndI(14); h = Rd(H * (0.1 + Rnd() * 0.3));
            CNEAR.Add(new[] { x, w, h, h > H * 0.27 ? 1 : 0 });
            for (wyy = 3; wyy < h - 3; wyy += 4) for (wx = 2; wx < w - 3; wx += 3) CWIN.Add(new Pt { x = x + wx, y = wyy - h, on = Rnd() < 0.42, c = Rnd() < 0.85 ? 0 : 1 });
            x += w + 1 + RndI(4);
        }
    }
    void DrawCity(double dt)
    {
        double a = Math.Min(1, B * 2.4); int n;
        Col(60, 56, 54, a);
        for (n = 0; n < CFAR.Count; n++) { int[] b = CFAR[n]; Rect(b[0], H - b[2], b[1], b[2] + 1); }
        Col(24, 26, 27, a);
        for (n = 0; n < CNEAR.Count; n++) { int[] b = CNEAR[n]; Rect(b[0], H - b[2], b[1], b[2] + 1); if (b[3] == 1) Rect(b[0] + (b[1] >> 1), H - b[2] - 6, 1, 6); }
        double flips = dt * SP * 5 * dens;
        while (flips > 0 && CWIN.Count > 0) { if (Rnd() < flips) { Pt wn = CWIN[RndI(CWIN.Count)]; wn.on = !wn.on; } flips -= 1; }
        double wa = Math.Min(1, B * 2.1);
        for (n = 0; n < CWIN.Count; n++)
        {
            Pt wd = CWIN[n]; if (!wd.on) continue;
            if (wd.c == 0) Col(250, 189, 47, wa); else Col(131, 165, 152, wa);
            Rect((int)wd.x, H + (int)wd.y, 2, 2);
        }
        if (Math.Sin(T * 3) > 0)
        {
            Col(251, 73, 52, Math.Min(1, B * 2.6));
            for (n = 0; n < CNEAR.Count; n++) { int[] b = CNEAR[n]; if (b[3] == 1) Rect(b[0] + (b[1] >> 1), H - b[2] - 7, 1, 1); }
        }
    }

    /* waterfall: a rock chute on the right, water streaks, foam and mist where it lands */
    int WFX, WFW = 20; List<Pt> WST = new List<Pt>(), WMIST = new List<Pt>();
    void WfInit()
    {
        WFX = Rd(W * 0.72); WFW = Math.Max(16, Rd(W * 0.13)); WST.Clear(); WMIST.Clear();
        int n, streaks = (int)(WFW * 5 * Math.Max(1, H / 150.0));
        for (n = 0; n < streaks; n++) WST.Add(new Pt { c = RndI(WFW), y = Rnd(), l = 3 + RndI(9), v = 0.55 + Rnd() * 0.6, br = Rnd() < 0.35 });
        for (n = 0; n < 46 * WFW / 40 + 20; n++) WMIST.Add(new Pt { x = Rnd(), y = Rnd(), t = Rnd() * 6.28 });
    }
    void DrawWaterfall(double dt)
    {
        double a = Math.Min(1, B * 1.9); int x = WFX, w = WFW, pool = H - 9, y, n;
        for (y = 0; y < pool; y += 5)
        {
            int jl = (y * 7 + 3) % 5, jr = (y * 11 + 1) % 5;
            Col(60, 56, 54, a); Rect(x - 7 - jl, y, 7 + jl, 5); Rect(x + w, y, 7 + jr, 5);
            Col(80, 73, 69, a); Rect(x - 7 - jl, y, 2, 1); Rect(x + w + 4 + jr, y + 2, 2, 1);
        }
        Col(69, 133, 136, a * 0.72); Rect(x, 0, w, pool);
        for (n = 0; n < WST.Count; n++)
        {
            Pt s = WST[n]; s.y += dt * SP * s.v * (150.0 / Math.Max(150, H)); if (s.y > 1) { s.y -= 1.1; s.c = RndI(w); }
            int sy = Rd(s.y * pool), len = Math.Min(s.l, pool - sy); if (len <= 0 || sy < 0) continue;
            if (s.br) Col(235, 219, 178, a * 0.85); else Col(131, 165, 152, a);
            Rect(x + s.c, sy, 1, len);
        }
        Col(7, 102, 120, a * 0.8); Rect(x - 22, pool, w + 44, H - pool + 1);
        Col(131, 165, 152, a * 0.8);
        for (n = 0; n < 4; n++) R(x - 20 + ((T * (7 + n * 2) + n * 17) % (w + 34)), pool + 2 + n * 2, 5, 1);
        Col(251, 241, 199, a);
        for (n = -2; n < w + 2; n++) if (Math.Sin(n * 1.7 + T * 9) > -0.2) Rect(x + n, pool - 1 - (Math.Sin(n * 2.3 + T * 7) > 0.4 ? 1 : 0), 1, 2);
        for (n = 0; n < WMIST.Count; n++)
        {
            Pt m = WMIST[n]; double up = (m.y + T * 0.14) % 1;
            Col(235, 219, 178, a * 0.55 * (1 - up));
            R(x - 10 + m.x * (w + 20) + Math.Sin(T * 1.4 + m.t) * 3, pool - 1 - up * 20, 1, 1);
        }
    }

    /* aquarium: tinted water, fish going both ways, swaying weed, bubbles */
    static readonly string[][] SPR = {
        new[] { "b..aaaa..", "bbaaaaea.", "bbaaaaaaa", "bbaaaaaa.", "b..aaaa.." },
        new[] { "b.aaa.", "bbaaea", "b.aaa." },
        new[] { "...b...", "..aab..", "b.aaaa.", "bbaaaea", "b.aaaa.", "..aab..", "...b..." },
        new[] { "b..aaaaa...", "bbaabaabea.", "bbaabaabaaa", "b..aaaaa..." } };
    static readonly double[][][] FCOL = {
        new[] { C(254, 128, 25), C(250, 189, 47) }, new[] { C(250, 189, 47), C(214, 93, 14) }, new[] { C(142, 192, 124), C(69, 133, 136) },
        new[] { C(211, 134, 155), C(177, 98, 134) }, new[] { C(251, 73, 52), C(235, 219, 178) }, new[] { C(131, 165, 152), C(235, 219, 178) } };
    List<Pt> FISH = new List<Pt>(), BUB = new List<Pt>(), WEED = new List<Pt>();
    void AqInit()
    {
        FISH.Clear(); BUB.Clear(); WEED.Clear(); int i;
        for (i = 0; i < (int)(10 * dens); i++) FISH.Add(new Pt { kind = i % SPR.Length, c = i % FCOL.Length, x = Rnd(), y = 0.1 + Rnd() * 0.68, v = (0.025 + Rnd() * 0.045) * (i % 2 == 1 ? 1 : -1) * (300.0 / Math.Max(300, W)), p = Rnd() * 6.28 });
        for (i = 0; i < (int)(28 * dens); i++) BUB.Add(new Pt { x = Rnd(), y = Rnd(), v = (0.05 + Rnd() * 0.09) * (150.0 / Math.Max(150, H)), p = Rnd() * 6.28, big = Rnd() < 0.3 });
        int nw = Math.Max(9, W / 33);
        for (i = 0; i < nw; i++) WEED.Add(new Pt { x = (i + 0.2 + Rnd() * 0.6) / nw, l = 12 + RndI(22), p = Rnd() * 6.28 });
    }
    void DrawAquarium(double dt)
    {
        double a = Math.Min(1, B * 2); int n, k;
        Col(7, 102, 120, B * 0.4); Rect(0, 0, W, H);
        for (n = 0; n < WEED.Count; n++)
        {
            Pt wd = WEED[n]; double wx = wd.x * W;
            for (k = 0; k < wd.l; k++)
            {
                if (k % 5 < 3) Col(152, 151, 26, a * 0.9); else Col(121, 116, 14, a * 0.9);
                R(wx + Math.Sin(T * 1.1 + k * 0.28 + wd.p) * (k / (double)wd.l) * 4, H - 4 - k, 2, 1);
            }
        }
        Col(168, 153, 132, a * 0.75);
        for (n = 0; n < W; n += 3) { int sh = 3 + ((n * 7) % 11 > 6 ? 1 : 0); Rect(n, H - sh, 3, sh + 1); }
        for (n = 0; n < FISH.Count; n++)
        {
            Pt f = FISH[n]; string[] rows = SPR[f.kind]; double[][] col = FCOL[f.c];
            f.x += f.v * dt * SP; if (f.x > 1.08) f.x = -0.08; else if (f.x < -0.08) f.x = 1.08;
            int X = Rd(f.x * W), Y = Rd(f.y * H + Math.Sin(T * 0.9 + f.p) * 3); bool flip = f.v < 0;
            for (int r = 0; r < rows.Length; r++)
            {
                string row = rows[r];
                for (int c = 0; c < row.Length; c++)
                {
                    char ch = row[flip ? row.Length - 1 - c : c]; if (ch == '.') continue;
                    if (ch == 'a') Col(col[0], a); else if (ch == 'b') Col(col[1], a); else Col(29, 32, 33, a);
                    Rect(X + c, Y + r, 1, 1);
                }
            }
        }
        Col(189, 214, 198, a * 0.7);
        for (n = 0; n < BUB.Count; n++)
        {
            Pt u = BUB[n]; u.y -= u.v * dt * SP; if (u.y < -0.03) { u.y = 1; u.x = Rnd(); }
            double ux = u.x * W + Math.Sin(T * 2 + u.p) * 2, uy = u.y * H;
            if (u.big) { R(ux, uy, 2, 1); R(ux, uy + 2, 2, 1); R(ux - 1, uy + 1, 1, 1); R(ux + 2, uy + 1, 1, 1); } else R(ux, uy, 1, 1);
        }
    }

    /* lanterns: paper lanterns drifting up, nearer ones bigger and brighter */
    List<Pt> LAN = new List<Pt>();
    void LanInit()
    {
        LAN.Clear();
        for (int i = 0; i < (int)(16 * dens); i++) LAN.Add(new Pt { x = Rnd(), y = Rnd() * 1.2, z = Rnd(), p = Rnd() * 6.28 });
        LAN.Sort(delegate(Pt m, Pt n) { return m.z.CompareTo(n.z); });
    }
    void DrawLanterns(double dt)
    {
        double a = Math.Min(1, B * 2.1), hs = 150.0 / Math.Max(150, H);
        for (int n = 0; n < LAN.Count; n++)
        {
            Pt l = LAN[n];
            l.y -= dt * SP * (0.022 + 0.04 * l.z) * hs; if (l.y < -0.12) { l.y = 1.1; l.x = Rnd(); }
            int w = l.z > 0.66 ? 5 : l.z > 0.33 ? 4 : 3, h = w + 1; double al = a * (0.45 + 0.55 * l.z);
            int X = Rd((l.x + Math.Sin(T * 0.4 + l.p) * 0.02 + S.wind / 50 * 0.04 * (1 - l.y)) * W), Y = Rd(l.y * H);
            double fl = 0.8 + 0.2 * Math.Sin(T * 5 + l.p * 3);
            Col(254, 128, 25, al * 0.13); Rect(X - 3, Y - 3, w + 6, h + 6); Rect(X - 1, Y - 1, w + 2, h + 2);
            Col(214, 93, 14, al); Rect(X + 1, Y - 1, w - 2, 1); Rect(X + 1, Y + h, w - 2, 1);
            Col(254, 128, 25, al); Rect(X, Y, w, h);
            Col(250, 189, 47, al * fl); Rect(X + 1, Y + 1, w - 2, h - 2);
            Col(251, 241, 199, al * fl); Rect(X + (w >> 1), Y + h - 2, 1, 1);
        }
    }

    /* starfield: stars rushing out from the middle of the window */
    List<Pt> SF = new List<Pt>();
    void SfReset(Pt s, bool far) { s.x = Rnd() * 2 - 1; s.y = Rnd() * 2 - 1; s.z = far ? 1 : 0.05 + Rnd() * 0.95; }
    void SfInit() { SF.Clear(); for (int i = 0; i < (int)(170 * dens); i++) { var s = new Pt(); SfReset(s, false); SF.Add(s); } }
    void DrawStarfield(double dt)
    {
        double a = Math.Min(1, B * 2.4), hw = W / 2.0, hh = H / 2.0;
        for (int n = 0; n < SF.Count; n++)
        {
            Pt s = SF[n]; s.z -= dt * SP * 0.3;
            if (s.z <= 0.03) SfReset(s, true);
            double X = hw + s.x / s.z * hw, Y = hh + s.y / s.z * hh;
            if (X < 0 || X > W || Y < 0 || Y > H) { SfReset(s, true); continue; }
            double near = 1 - s.z;
            if (s.z < 0.45) { Col(131, 165, 152, a * near * 0.5); R(hw + s.x / (s.z + 0.035) * hw, hh + s.y / (s.z + 0.035) * hh, 1, 1); }
            int sz = s.z < 0.2 ? 2 : 1;
            Col(251, 241, 199, a * (0.25 + 0.75 * near)); R(X, Y, sz, sz);
        }
    }

    /* code rain: columns of small glyphs, a bright head with a fading green tail */
    int[] GP = new int[24]; int crCols, crRows; double[] crHead, crV; int[] crLen; byte[] crGl; bool gpMade;
    static readonly double[][] CRLV = { C(251, 241, 199), C(184, 187, 38), C(152, 151, 26), C(104, 112, 36) };
    void CrInit()
    {
        int n, j;
        if (!gpMade) { gpMade = true; for (n = 0; n < 24; n++) { int bits = 0; for (j = 0; j < 15; j++) if (Rnd() < 0.55) bits |= 1 << j; GP[n] = bits; } }
        crCols = (int)Math.Ceiling(W / 4.0); crRows = (int)Math.Ceiling(H / 6.0);
        crHead = new double[crCols]; crV = new double[crCols]; crLen = new int[crCols]; crGl = new byte[crCols * crRows];
        for (n = 0; n < crCols; n++) { crHead[n] = Rnd() * crRows * 1.6 - crRows * 0.4; crV[n] = 5 + Rnd() * 11; crLen[n] = 6 + RndI(14); }
        for (n = 0; n < crGl.Length; n++) crGl[n] = (byte)RndI(24);
    }
    void DrawCode(double dt)
    {
        double a = Math.Min(1, B * 2.2); int n, r;
        for (n = 0; n < crCols / 3; n++) crGl[RndI(crGl.Length)] = (byte)RndI(24);
        for (n = 0; n < crCols; n++)
        {
            crHead[n] += dt * SP * crV[n];
            if (crHead[n] - crLen[n] > crRows) { crHead[n] = -Rnd() * 12; crV[n] = 5 + Rnd() * 11; crLen[n] = 6 + RndI(14); }
            int hd = (int)Math.Floor(crHead[n]), len = crLen[n];
            for (r = Math.Max(0, hd - len); r <= hd && r < crRows; r++)
            {
                int d = hd - r, lv = d == 0 ? 0 : d < 3 ? 1 : d < len * 0.6 ? 2 : 3;
                Col(CRLV[lv], a * (d == 0 ? 1 : 1 - d / (double)len * 0.85));
                int bits = GP[crGl[r * crCols + n]];
                for (int q = 0; q < 15; q++) if ((bits >> q & 1) == 1) Rect(n * 4 + q % 3, r * 6 + q / 3, 1, 1);
            }
        }
    }

    /* lava lamp: slow blobs that merge and split, hot in the middle */
    List<Pt> LV = new List<Pt>(); double[] lbx = new double[7], lby = new double[7], lrr = new double[7];
    void LvInit()
    {
        if (LV.Count > 0) return;
        for (int i = 0; i < 7; i++) LV.Add(new Pt { w = 0.12 + Rnd() * 0.1, vx = 0.04 + Rnd() * 0.09, vy = 0.1 + Rnd() * 0.16, x = Rnd() * 6.28, y = Rnd() * 6.28 });
    }
    void DrawLava()
    {
        const int c = 3; int cols = (int)Math.Ceiling(W / (double)c), rows = (int)Math.Ceiling(H / (double)c), n = LV.Count, k, x, y; double m = Math.Min(W, H);
        for (k = 0; k < n; k++) { Pt b = LV[k]; lbx[k] = W * (0.5 + 0.42 * Math.Sin(T * b.vx + b.x)); lby[k] = H * (0.5 + 0.46 * Math.Sin(T * b.vy + b.y)); lrr[k] = m * b.w * m * b.w; }
        for (y = 0; y < rows; y++)
        {
            double py = (y + 0.5) * c; int run = 0, cur = 0;
            for (x = 0; x <= cols; x++)
            {
                int lv = 0;
                if (x < cols)
                {
                    double qx = (x + 0.5) * c, f = 0;
                    for (k = 0; k < n; k++) { double dx = qx - lbx[k], dy = py - lby[k]; f += lrr[k] / (dx * dx + dy * dy + 1); }
                    lv = f > 1.8 ? 3 : f > 1.1 ? 2 : f > 0.9 ? 1 : 0;
                }
                if (lv != cur)
                {
                    if (cur == 1) Col(204, 36, 29, A * 0.5); else if (cur == 2) Col(254, 128, 25, A * 0.62); else if (cur == 3) Col(250, 189, 47, A * 0.72);
                    if (cur != 0) Rect(run * c, y * c, (x - run) * c, c);
                    cur = lv; run = x;
                }
            }
        }
    }

    /* ---------- session 9: five new scenes and the birds extra ----------
       Each keeps its own state, lays itself out again when the size changes and draws plain blocks. They run only when their own value
       is picked, and they take their random numbers from R9() (the page's r9()), so the older effects see exactly the same Rnd() numbers as before. */

    uint r9s = 20261110;
    double R9()                                      /* mulberry32 */
    {
        unchecked
        {
            r9s += 0x6D2B79F5u;
            uint t = (r9s ^ (r9s >> 15)) * (1u | r9s);
            t = (t + (t ^ (t >> 7)) * (61u | t)) ^ t;
            return (t ^ (t >> 14)) / 4294967296.0;
        }
    }
    int R9i(int n) { return (int)Math.Floor(R9() * n); }
    static double Tri(double u) { u -= Math.Floor(u); return 1 - Math.Abs(2 * u - 1); }      /* a sharp up-and-down wave, 0..1 */
    List<Pt> PT9 = new List<Pt>();                   /* spare points: spawning lava, smoke and ripples allocates nothing once warm */
    Pt Get9() { int n = PT9.Count; if (n == 0) return new Pt(); Pt p = PT9[n - 1]; PT9.RemoveAt(n - 1); return p; }

    /* lighthouse: a striped tower on a rock at the right; its beam sweeps round over a dark sea */
    int lhW = -1, lhH = -1; int[] LH_y1 = new int[1], LH_y2 = new int[1]; bool[] LH_fo = new bool[1]; List<Pt> LH_gl = new List<Pt>();
    void LhInit()
    {
        lhW = W; lhH = H; LH_y1 = new int[W]; LH_y2 = new int[W]; LH_fo = new bool[W]; LH_gl.Clear();
        for (int n = 0; n < 22; n++) { Pt g = new Pt(); g.x = R9(); g.y = R9(); g.p = R9() * 6.28; LH_gl.Add(g); }
    }
    void DrawLighthouse(double dt)
    {
        if (lhW != W || lhH != H) LhInit();
        double a = Math.Min(1, B * 2.2); int sea = Rd(H * 0.74), near = Rd(H * 0.86), th = Math.Max(14, Rd(H * 0.4));
        int tx = Rd(W * 0.8), bw = Math.Max(5, Rd(th * 0.17)), tw = Math.Max(3, bw - 2), bas = sea - 3, top = bas - th + 1, ly = top - 3;
        double ang = T * 0.7, cs = Math.Cos(ang), L = W * 0.95 * Math.Abs(cs), bb = Math.Sin(ang) > 0 ? 1 : 0.5; int dir = cs < 0 ? -1 : 1;
        double flash = Math.Sin(ang) > 0 ? Math.Pow(1 - Math.Abs(cs), 8) : 0, e; int n, k, x, y, w, hh;
        for (k = 2; k < L; k += 2)                   /* the beam: wider and fainter further out, brighter while it swings towards us */
        {
            hh = 1 + (int)Math.Floor(k * 0.06); x = tx + dir * k - (dir < 0 ? 2 : 0); y = ly + Rd(k * 0.03);
            Col(250, 214, 130, a * 0.15 * bb * (1 - k / L)); Rect(x, y - hh, 2, hh * 2 + 1);
            if (hh > 1) { Col(251, 241, 199, a * 0.16 * bb * (1 - k / L)); Rect(x, y - 1, 2, 3); }
        }
        if (flash > 0.02)                            /* it looks straight at us: the lamp flares */
        {
            w = 3 + Rd(flash * 9); Col(251, 241, 199, a * 0.2 * flash);
            Rect(tx - w, ly - w, w * 2 + 1, w * 2 + 1); Rect(tx - (w >> 1), ly - (w >> 1), (w >> 1) * 2 + 1, (w >> 1) * 2 + 1);
        }
        for (x = 0; x < W; x++)
        {
            LH_y1[x] = Rd(sea + Math.Sin(x * 0.07 + T * 0.8) * 0.7 + Math.Sin(x * 0.21 - T * 1.3) * 0.5);
            e = Math.Sin(x * 0.045 - T * 1.1); LH_fo[x] = e > 0.8;
            LH_y2[x] = Rd(near + e * 1.5 + Math.Sin(x * 0.13 + T * 1.7) * 0.7);
        }
        Col(40, 92, 112, a * 0.6); for (x = 0; x < W; x++) Rect(x, LH_y1[x], 1, Math.Max(0, LH_y2[x] - LH_y1[x]));
        Col(131, 165, 152, a * 0.7); for (x = 0; x < W; x++) Rect(x, LH_y1[x], 1, 1);
        Col(251, 241, 199, a * 0.8 * bb);            /* glints where the beam falls on the water */
        for (n = 0; n < LH_gl.Count; n++)
        {
            Pt gp = LH_gl[n]; double gx = gp.x * W, off = (gx - tx) * dir;
            if (off > 4 && off < L && Math.Sin(T * 3 + gp.p) > 0.2) R(gx, sea + 2 + gp.y * (near - sea - 2), 2, 1);
        }
        Col(46, 44, 44, Math.Min(1, a * 1.3));       /* the rock */
        for (k = 0; k < near - bas + 2; k++) { w = bw + 2 + Rd(k * 1.6); Rect(tx - w, bas + k, w * 2 + 1, 1); }
        Col(80, 73, 69, a); Rect(tx - bw - 2, bas, 3, 1); Rect(tx - bw - 5, bas + 2, 3, 1);
        int band = Math.Max(3, Rd(th / 6.0));
        for (k = 0; k < th; k++)                     /* the tower, in red and white bands */
        {
            w = Rd(bw - (bw - tw) * k / (double)th); x = tx - (w >> 1); y = bas - k;
            if ((k / band) % 2 != 0) Col(235, 219, 178, a); else Col(204, 36, 29, a); Rect(x, y, w, 1);
            Col(29, 32, 33, a * 0.35); Rect(x + w - 1, y, 1, 1);
        }
        Col(29, 32, 33, a); Rect(tx - 1, bas - 2, 2, 3);
        x = tx - (tw >> 1);
        Col(60, 56, 54, a); Rect(x - 1, top - 1, tw + 2, 1);                       /* the gallery */
        Col(250, 189, 47, a * (0.75 + 0.25 * flash)); Rect(x, top - 4, tw, 3);     /* the lamp room */
        Col(251, 241, 199, a); Rect(tx, ly, 1, 1);
        Col(157, 0, 6, a); Rect(x, top - 5, tw, 1); Rect(x + 1, top - 6, Math.Max(1, tw - 2), 1);
        Col(7, 80, 104, a * 0.75); for (x = 0; x < W; x++) Rect(x, LH_y2[x], 1, H - LH_y2[x] + 1);
        Col(235, 219, 178, a * 0.85); for (x = 0; x < W; x++) if (LH_fo[x]) Rect(x, LH_y2[x], 1, 1);
        Col(131, 165, 152, a * 0.6); for (x = 0; x < W; x++) if (!LH_fo[x]) Rect(x, LH_y2[x], 1, 1);
        Col(251, 241, 199, a);                       /* spray where the waves hit the rock */
        for (k = 0; k < 6; k++) { e = Math.Sin(T * 2.4 + k * 1.9); if (e > 0.5) Rect(tx - bw - 6 + k * Rd((bw + 6) / 3.0), near - 1 - Rd((e - 0.5) * 6), 1, 1); }
    }

    /* peaks: three ranges of snowy mountains, a big moon rising slowly from behind them, thin clouds drifting past */
    static readonly double[][] PKSPEC = { new[] { 0.64, 0.36, 2.1 }, new[] { 0.76, 0.27, 3.3 }, new[] { 0.91, 0.1, 6.5 } };   /* valley line and peak height (parts of the height), peaks across */
    int pkW = -1, pkH = -1; int[][] PK_y = new int[3][], PK_sn = new int[2][]; bool[][] PK_lit = new bool[2][]; List<Pt> PK_cl = new List<Pt>(); List<int[]> PK_tr = new List<int[]>();
    void PkInit()
    {
        pkW = W; pkH = H; PK_cl.Clear(); PK_tr.Clear();
        int l, x, y, dep; double p1, p2, p3, u, h, line;
        for (l = 0; l < 3; l++)
        {
            PK_y[l] = new int[W]; if (l < 2) { PK_sn[l] = new int[W]; PK_lit[l] = new bool[W]; }
            p1 = R9(); p2 = R9(); p3 = R9();
            for (x = 0; x < W; x++)
            {
                u = x / (double)W * PKSPEC[l][2];
                h = Tri(u + p1) * 0.62 + Tri(u * 2.3 + p2) * 0.26 + Tri(u * 5.9 + p3) * 0.12;
                PK_y[l][x] = Rd(H * (PKSPEC[l][0] - PKSPEC[l][1] * h));
            }
            if (l < 2)
            {
                line = H * (PKSPEC[l][0] - PKSPEC[l][1] * 0.52);
                for (x = 0; x < W; x++)
                {
                    y = PK_y[l][x]; dep = y < line ? Rd(Math.Min(line - y, 1.5 + (line - y) * 0.45) + (Math.Sin(x * 0.7 + l * 3) + 1) * 0.8) : 0;
                    PK_sn[l][x] = dep; PK_lit[l][x] = PK_y[l][Math.Min(W - 1, x + 3)] >= PK_y[l][Math.Max(0, x - 3)];     /* slopes going down to the right face the moon */
                }
            }
        }
        for (x = 2; x < W - 2; x += 3) if (R9() < 0.4) PK_tr.Add(new[] { x, 3 + R9i(Math.Max(2, Rd(H * 0.04))) });
        for (l = 0; l < 4; l++) { Pt c = new Pt(); c.x = R9() * 1.3 - 0.15; c.y = 0.3 + R9() * 0.26; c.l = Math.Max(9, Rd((14 + R9i(18)) * Math.Min(1, W / 250.0))); c.s = 0.5 + R9(); PK_cl.Add(c); }
    }
    void DrawPeaks(double dt)
    {
        if (pkW != W || pkH != H) PkInit();
        double a = Math.Min(1, B * 2.6); int l, x, y, n, k, rr, half, y0, y1, col; int[] far = PK_y[0];
        /* the moon, column by column, cut off where the far range stands in front of it (so it hides even when see-through) */
        double ph = ((T + 50) % 170) / 170; int mr = Math.Max(4, Rd(H * 0.085)), mx = Rd(W * (0.55 + ph * 0.12)), my = Rd(H * 0.72 - ph * (H * 0.72 + mr * 2));
        for (k = 2; k >= 0; k--)
        {
            rr = mr + k * 3; if (k != 0) Col(213, 196, 161, a * 0.07); else Col(235, 219, 178, a);
            for (x = -rr; x <= rr; x++)
            {
                col = mx + x; if (col < 0 || col >= W) continue;
                half = (int)Math.Floor(Math.Sqrt(rr * rr - x * x) + 0.5); y0 = my - half; y1 = Math.Min(my + half, far[col] - 1);
                if (y1 >= y0) Rect(col, y0, 1, y1 - y0 + 1);
            }
        }
        Col(189, 174, 147, a);
        x = mx - (mr >> 1); if (x >= 0 && x < W && my < far[x] - 1) Rect(x, my - 1, 2, 2);
        x = mx + 1; if (x >= 0 && x < W && my + (mr >> 1) < far[x] - 1) Rect(x, my + (mr >> 1) - 1, 2, 1);
        for (l = 0; l < 3; l++)
        {
            int[] ys = PK_y[l];
            if (l == 0) Col(92, 100, 130, a); else if (l == 1) Col(58, 64, 90, a); else Col(28, 31, 40, a);
            for (x = 0; x < W; x++) Rect(x, ys[x], 1, H - ys[x] + 1);
            if (l < 2)
            {
                int[] sn = PK_sn[l]; bool[] lit = PK_lit[l];
                Col(235, 219, 178, a); for (x = 0; x < W; x++) if (sn[x] != 0 && lit[x]) Rect(x, ys[x], 1, sn[x]);
                Col(150, 158, 180, a); for (x = 0; x < W; x++) if (sn[x] != 0 && !lit[x]) Rect(x, ys[x], 1, sn[x]);
            }
            if (l == 0)                              /* thin clouds between the far range and the middle one */
            {
                Col(189, 174, 147, a * 0.3);
                for (n = 0; n < PK_cl.Count; n++)
                {
                    Pt c = PK_cl[n]; c.x += dt * SP * (0.006 + S.wind / 100 * 0.04) * c.s;
                    if (c.x > 1.15) c.x -= 1.3; else if (c.x < -0.15) c.x += 1.3;
                    x = Rd(c.x * W); y = Rd(c.y * H);
                    Rect(x + 3, y - 1, c.l - 7, 1); Rect(x, y, c.l, 1); Rect(x + 2, y + 1, c.l - 5, 1);
                }
            }
        }
        Col(28, 31, 40, a);                          /* pines on the near hills */
        for (n = 0; n < PK_tr.Count; n++) { int[] tr = PK_tr[n]; int ty = PK_y[2][tr[0]] - tr[1] - 1; for (k = 0; k <= tr[1]; k++) Rect(tr[0] - (k >> 1), ty + k, (k >> 1) * 2 + 1, 1); }
    }

    /* jellyfish: a deep sea with faint light from above, sinking specks, and jellyfish that pulse their way up */
    static readonly double[][] JCOL = { C(234, 140, 190), C(180, 130, 240), C(110, 200, 225), C(150, 220, 160) };
    static readonly double[][] JLITE = MakeJLite();
    static double[][] MakeJLite()                    /* mix(col, [251, 241, 199], 0.5), rounded the way the page's rgb() rounds it */
    {
        var l = new double[JCOL.Length][];
        for (int i = 0; i < JCOL.Length; i++) { double[] m = Mix(JCOL[i], C(251, 241, 199), 0.5); l[i] = C(Rd(m[0]), Rd(m[1]), Rd(m[2])); }
        return l;
    }
    List<Pt> JL, JSN = new List<Pt>();
    void JlInit()
    {
        JL = new List<Pt>(); JSN.Clear(); int n;
        for (n = 0; n < 8; n++) { Pt j = new Pt(); j.x = R9(); j.y = R9() * 1.2; j.z = R9(); j.p = R9() * 6.28; j.s = 0.75 + R9() * 0.5; j.c = n % JCOL.Length; JL.Add(j); }
        JL.Sort(delegate(Pt m, Pt q) { return m.z.CompareTo(q.z); });
        for (n = 0; n < 46; n++) { Pt s = new Pt(); s.x = R9(); s.y = R9(); s.v = 0.012 + R9() * 0.02; s.p = R9() * 6.28; JSN.Add(s); }
    }
    void DrawJelly(double dt)
    {
        if (JL == null) JlInit();
        double a = Math.Min(1, B * 2.4), x, sz = Math.Max(0.6, Math.Min(1.6, H / 80.0)); int n, k, i, y;
        Col(6, 26, 62, B * 0.5); Rect(0, 0, W, H);
        for (k = 0; k < 3; k++)                      /* three shafts of light, fainter further down */
        {
            x = W * (0.12 + k * 0.31) + Math.Sin(T * 0.13 + k * 2.1) * W * 0.04;
            for (i = 0; i < 4; i++)
            {
                Col(131, 190, 200, a * 0.05 * (1 - i / 4.0));
                for (y = Rd(i * H * 0.18); y < Rd((i + 1) * H * 0.18); y += 2) R(x + y * 0.3, y, 5 + Rd(y * 0.05), 2);
            }
        }
        Col(189, 214, 198, a * 0.4);
        for (n = 0; n < JSN.Count; n++) { Pt s = JSN[n]; s.y += s.v * dt * SP; if (s.y > 1.02) { s.y = -0.02; s.x = R9(); } R(s.x * W + Math.Sin(T * 0.5 + s.p) * 2, s.y * H, 1, 1); }
        for (n = 0; n < JL.Count; n++)
        {
            Pt j = JL[n]; double[] col = JCOL[j.c], lite = JLITE[j.c]; int bw = Rd((2.5 + j.z * 4.5) * sz); double al = a * (0.5 + 0.5 * j.z);
            j.p += dt * SP * j.s * 2.2;
            double pu = Math.Pow(Math.Max(0, Math.Sin(j.p)), 2);                   /* 1 = the bell squeezed: that pushes it up */
            j.y -= dt * SP * (0.004 + pu * 0.045) * (0.6 + j.z * 0.7);
            j.x += dt * SP * (Math.Sin(j.p * 0.13 + n) * 0.004 + S.wind / 6000);
            if (j.y < -0.3) { j.y = 1.1; j.x = R9(); }
            if (j.x > 1.1) j.x -= 1.2; else if (j.x < -0.1) j.x += 1.2;
            int X = Rd(j.x * W), Y = Rd(j.y * H), hw = Math.Max(2, Rd(bw * (1 - 0.3 * pu))), bh = Math.Max(2, Rd(bw * (0.85 + 0.35 * pu))), tl = Rd(bw * 2 + 2 + 3 * (1 - pu));
            Col(col, al * (0.05 + 0.07 * pu)); Rect(X - hw - 3, Y - 3, hw * 2 + 7, bh + 6 + (tl >> 1));
            Col(col, al * 0.45);
            int nt = hw > 3 ? 4 : 3;
            for (k = 0; k < nt; k++)                 /* the tentacles trail and wave */
            {
                int tx = X - hw + 1 + Rd(k * (hw * 2 - 2) / (double)(nt - 1));
                for (i = 0; i < tl; i++) if (i < tl * 0.6 || i % 2 == 0) R(tx + Math.Sin(T * 2 + k * 1.4 + i * 0.4 + j.p * 0.5) * i * 0.13, Y + bh + i, 1, 1);
            }
            Col(lite, al * 0.5);                     /* the frilly arms in the middle */
            for (i = 0; i < tl * 0.7; i++) R(X - 1 + Math.Sin(T * 1.6 + i * 0.5 + n) * 0.8, Y + bh + i, 2, 1);
            Col(col, al * 0.9);                      /* the bell, round on top */
            for (i = 0; i < bh; i++) { double tt = (bh - i) / (double)bh; int w2 = Math.Max(1, Rd(hw * Math.Sqrt(1 - tt * tt * 0.8))); Rect(X - w2, Y + i, w2 * 2 + 1, 1); }
            Col(lite, al * (0.65 + 0.35 * pu)); Rect(X - hw, Y + bh - 1, hw * 2 + 1, 1); Rect(X - 1, Y + 1, 2, 1);
        }
    }

    /* volcano: a dark cone on the right, glowing at the top, lava running down, bursts of lava, smoke and falling ash */
    int voW = -1, voH = -1, VO_vx, VO_pk, VO_cw; int[] VO_top = new int[1]; int[][] VO_rx = new int[3][], VO_ry = new int[3][]; double[] VO_rph = new double[3];
    List<Pt> VO_fx = new List<Pt>(), VO_sm = new List<Pt>(), VO_ash = new List<Pt>(); double VO_next = 1.5, VO_boom, VO_smT;
    void VoInit()
    {
        voW = W; voH = H; PT9.AddRange(VO_fx); PT9.AddRange(VO_sm); VO_fx.Clear(); VO_sm.Clear(); VO_ash.Clear(); VO_next = 1.5; VO_boom = 0; VO_smT = 0;
        int vx = Rd(W * 0.68), pk = Rd(H * 0.46), cw = Math.Max(3, Rd(W * 0.03)), gr = Rd(H * 0.93), x, y, r, k, i; double half = W * 0.34, d, yy, q;
        VO_vx = vx; VO_pk = pk; VO_cw = cw; VO_top = new int[W];
        for (x = 0; x < W; x++)
        {
            d = Math.Abs(x - vx) - cw;
            yy = d <= 0 ? pk + (d < -1 ? 2 : 0) : pk + (gr - pk) * Math.Pow(Math.Min(1, d / half), 0.7) + (R9() - 0.5) * 1.4;
            VO_top[x] = Rd(yy);
        }
        for (r = 0; r < 3; r++)                      /* lava runs down the face from the rim, staying inside the slope */
        {
            int side = r % 2 != 0 ? 1 : -1; double fr = 0.25 + r * 0.22, wob = R9() * 6;
            int cnt = Math.Max(0, gr - (pk + 1)); VO_rx[r] = new int[cnt]; VO_ry[r] = new int[cnt];
            for (y = pk + 1, i = 0; y < gr; y++, i++) { q = (y - pk) / (double)(gr - pk); VO_rx[r][i] = Rd(vx + side * (cw + half * Math.Pow(q, 1 / 0.7) * fr + Math.Sin(y * 0.35 + wob) * 1.2)); VO_ry[r][i] = y; }
            VO_rph[r] = R9() * 6;
        }
        for (k = 0; k < 40; k++) { Pt o = new Pt(); o.x = R9(); o.y = R9(); o.v = 0.02 + R9() * 0.03; o.p = R9() * 6.28; o.br = R9() < 0.15; VO_ash.Add(o); }
    }
    void DrawVolcano(double dt)
    {
        if (voW != W || voH != H) VoInit();
        double a = Math.Min(1, B * 2.2), f, m; int vx = VO_vx, pk = VO_pk, cw = VO_cw, n, k, i, x, r; Pt o;
        VO_boom = Math.Max(0, VO_boom - dt * SP * 0.8); VO_next -= dt * SP;
        double spawn = dt * SP * 9;
        if (VO_next <= 0) { VO_next = 3 + R9() * 5; VO_boom = 1; spawn += 28; }
        VO_smT += dt * SP;                           /* smoke: puffs rise out of the crater, grow, and lean with the wind */
        if (VO_smT > 0.45 && VO_sm.Count < 22) { VO_smT = 0; o = Get9(); o.x = vx + (R9() - 0.5) * cw; o.y = pk - 2; o.t = 0; o.life = 6 + R9() * 4; VO_sm.Add(o); }
        for (n = VO_sm.Count - 1; n >= 0; n--)
        {
            o = VO_sm[n]; o.t += dt * SP;
            if (o.t > o.life) { VO_sm.RemoveAt(n); PT9.Add(o); continue; }
            f = o.t / o.life; o.y -= dt * SP * (7 - f * 4); o.x += dt * SP * (1.5 + S.wind * 0.3 * f);
            r = Rd(2 + f * 8); m = Math.Min(1, f * 3);
            Col(Rd(150 + (102 - 150) * m), Rd(60 + (92 - 60) * m), Rd(30 + (84 - 30) * m), a * 0.22 * (1 - f));
            R(o.x - r, o.y - (r >> 1), r * 2, r); R(o.x - (r >> 1), o.y - r, r, r * 2);
        }
        double pul = 0.7 + 0.3 * Math.Sin(T * 2.3) + VO_boom * 0.8; int gh = cw + 10;   /* the glow over the crater: two soft domes */
        for (k = 0; k < 2; k++)
        {
            Col(254, 128, 25, a * (k != 0 ? 0.1 : 0.06) * pul);
            double gr2 = k != 0 ? gh * 0.6 : gh;
            for (i = 0; i < gr2; i++) { int gw = Rd((cw + gr2) * Math.Sqrt(1 - (i / gr2) * (i / gr2))); Rect(vx - gw, pk - i, gw * 2 + 1, 1); }
        }
        Col(34, 24, 26, Math.Min(1, a * 1.3)); for (x = 0; x < W; x++) Rect(x, VO_top[x], 1, H - VO_top[x] + 1);
        Col(92, 54, 40, a); for (x = 0; x < W; x++) if (VO_top[x] < H * 0.92) Rect(x, VO_top[x], 1, 1);
        Col(204, 36, 29, a * (0.12 + 0.1 * VO_boom));
        for (k = 0; k < 4; k++) Rect(vx - cw - 1 - k * 2, pk + 1 + k * 2, (cw + 1 + k * 2) * 2 + 1, 2);
        for (k = 0; k < 3; k++)                      /* lava: bright pulses run down it */
        {
            ColPal(k == 0 ? 20 : k == 1 ? 28 : 34, a);
            for (n = 0; n < 3; n++)
            {
                int[] rx = VO_rx[n], ry = VO_ry[n]; double rph = VO_rph[n];
                for (i = 0; i < rx.Length; i++) { double hv = Math.Sin(i * 0.45 - T * 3 + rph); int lv = hv > 0.6 ? 2 : hv > -0.2 ? 1 : 0; if (lv == k) Rect(rx[i], ry[i], i > rx.Length * 0.6 ? 2 : 1, 1); }
            }
        }
        while (spawn > 0 && VO_fx.Count < 90)        /* lava thrown up: a little all the time, a burst now and then */
        {
            if (R9() < spawn) { bool big = VO_boom > 0.95; o = Get9(); o.x = vx + (R9() - 0.5) * cw * 2; o.y = pk - 1; o.vx = (R9() - 0.5) * (big ? 30 : 12); o.vy = -(10 + R9() * (big ? 34 : 16)); o.t = 0; o.life = 1.2 + R9() * 1.4; VO_fx.Add(o); }
            spawn -= 1;
        }
        for (n = VO_fx.Count - 1; n >= 0; n--)
        {
            o = VO_fx[n]; o.t += dt * SP; o.vy += 30 * dt * SP; o.x += (o.vx + S.wind * 0.15) * dt * SP; o.y += o.vy * dt * SP;
            x = Rd(o.x);
            if (o.t > o.life || x < 0 || x >= W || o.y > VO_top[x]) { VO_fx.RemoveAt(n); PT9.Add(o); continue; }
            f = 1 - o.t / o.life; ColPal(Rd(12 + f * 24), a * Math.Min(1, f * 2)); R(o.x, o.y, 1, 1);
        }
        for (n = 0; n < VO_ash.Count; n++)
        {
            o = VO_ash[n]; o.y += o.v * dt * SP; o.x += dt * SP * (S.wind / 100 * 0.05 + Math.Sin(T * 0.7 + o.p) * 0.004);
            if (o.y > 1.02) { o.y = -0.02; o.x = R9(); }
            if (o.x > 1.02) o.x -= 1.04; else if (o.x < -0.02) o.x += 1.04;
            if (o.br) Col(254, 128, 25, a * (0.5 + 0.5 * Math.Sin(T * 5 + o.p))); else Col(146, 131, 116, a * 0.45);
            R(o.x * W, o.y * H, 1, 1);
        }
    }

    /* neon street: dark blocks at night, neon signs that hum and sometimes flicker, their colours in the wet street, a car now and then */
    static readonly Dictionary<char, string[]> NF9 = MakeNF9();
    static Dictionary<char, string[]> MakeNF9()
    {
        var d = new Dictionary<char, string[]>();
        d['A'] = new[] { ".x.", "x.x", "xxx", "x.x", "x.x" }; d['B'] = new[] { "xx.", "x.x", "xx.", "x.x", "xx." }; d['C'] = new[] { ".xx", "x..", "x..", "x..", ".xx" };
        d['E'] = new[] { "xxx", "x..", "xx.", "x..", "xxx" }; d['F'] = new[] { "xxx", "x..", "xx.", "x..", "x.." }; d['H'] = new[] { "x.x", "x.x", "xxx", "x.x", "x.x" };
        d['I'] = new[] { "xxx", ".x.", ".x.", ".x.", "xxx" }; d['L'] = new[] { "x..", "x..", "x..", "x..", "xxx" }; d['M'] = new[] { "x.x", "xxx", "xxx", "x.x", "x.x" };
        d['N'] = new[] { "xx.", "x.x", "x.x", "x.x", "x.x" }; d['O'] = new[] { ".x.", "x.x", "x.x", "x.x", ".x." }; d['P'] = new[] { "xx.", "x.x", "xx.", "x..", "x.." };
        d['R'] = new[] { "xx.", "x.x", "xx.", "x.x", "x.x" }; d['T'] = new[] { "xxx", ".x.", ".x.", ".x.", ".x." };
        d['2'] = new[] { "xx.", "..x", ".x.", "x..", "xxx" }; d['4'] = new[] { "x.x", "x.x", "xxx", "..x", "..x" };
        return d;
    }
    static readonly double[][] NCOL = { C(255, 92, 180), C(92, 232, 246), C(190, 120, 255), C(250, 189, 47), C(142, 236, 120) };
    static readonly string[] NWORD = { "BAR", "OPEN", "24H", "RAMEN", "CAFE", "HOTEL" }, NSHORT = { "INN", "BAR", "TEA", "24H" };
    sealed class Sign9 { public int x, y, w, h, c, f; public List<int[]> rr = new List<int[]>(); public double fl; public bool bad; }
    static Sign9 NeSign(string word, bool vert, int x, int y, int c, int fs)   /* a sign as rectangles: {x, y, w, h, 0 = letters / 1 = frame}; fs = how big one font pixel is */
    {
        var s = new Sign9 { x = x, y = y, w = (vert ? 7 : word.Length * 4 + 3) * fs, h = (vert ? word.Length * 6 + 3 : 9) * fs, c = c, f = (c + 2) % NCOL.Length };
        for (int k = 0; k < word.Length; k++)
        {
            string[] gl = NF9[word[k]];
            int ox = vert ? 2 : 2 + k * 4, oy = vert ? 2 + k * 6 : 2;
            for (int r = 0; r < 5; r++) for (int q = 0, st = -1; q <= 3; q++)
            {
                bool on = q < 3 && gl[r][q] == 'x';
                if (on && st < 0) st = q;
                if (!on && st >= 0) { s.rr.Add(new[] { (ox + st) * fs, (oy + r) * fs, (q - st) * fs, fs, 0 }); st = -1; }
            }
        }
        s.rr.Add(new[] { 0, 0, s.w, fs, 1 }); s.rr.Add(new[] { 0, s.h - fs, s.w, fs, 1 }); s.rr.Add(new[] { 0, fs, fs, s.h - 2 * fs, 1 }); s.rr.Add(new[] { s.w - fs, fs, fs, s.h - 2 * fs, 1 });
        return s;
    }
    int neW = -1, neH = -1, NE_yH; List<int[]> NE_bl = new List<int[]>(), NE_wn = new List<int[]>(); List<Sign9> NE_sg = new List<Sign9>(); List<Pt> NE_rp = new List<Pt>();
    double NE_ra, carX, carV; int carD; bool carOn;
    void NeInit()
    {
        int fs = H >= 90 ? 2 : 1;                    /* in a big window the signs and blocks are drawn twice as chunky */
        neW = W; neH = H; NE_yH = Rd(H * 0.72); NE_bl.Clear(); NE_sg.Clear(); NE_wn.Clear(); PT9.AddRange(NE_rp); NE_rp.Clear(); NE_ra = 0; carOn = false;
        int x = -2 * fs, n = 0, w, h, yH = NE_yH, sw, sh, wx, wy; string word;
        while (x < W)
        {
            w = (13 + R9i(15)) * fs; h = Rd(yH * (0.32 + R9() * 0.5));
            NE_bl.Add(new[] { x, w, h });
            for (wy = yH - h + 3 * fs; wy < yH - 3 * fs; wy += 4 * fs) for (wx = 2 * fs; wx < w - 2 * fs; wx += 3 * fs) if (R9() < 0.1) NE_wn.Add(new[] { x + wx, wy, R9() < 0.3 ? 1 : 0 });
            word = NWORD[n % NWORD.Length]; sw = (word.Length * 4 + 3) * fs; sh = 21 * fs;
            if (n % 5 != 4)
            {
                if (n % 3 == 1 && h >= sh + 5 * fs) NE_sg.Add(NeSign(NSHORT[n % NSHORT.Length], true, x + w - 3 * fs, yH - h + 3 * fs + R9i(Math.Max(1, h - sh - 6 * fs)), n % NCOL.Length, fs));
                else
                {
                    if (sw > w - 2 * fs) { word = NSHORT[n % NSHORT.Length]; sw = 15 * fs; }
                    if (sw <= w - 2 * fs && h >= 13 * fs)   /* most hang low on the front, near the street, so the street shows them; some sit up top */
                        NE_sg.Add(NeSign(word, false, x + ((w - sw) >> 1), n % 2 != 0 ? yH - h + 3 * fs : Math.Max(yH - h + 2 * fs, yH - 12 * fs - R9i(Math.Max(1, Rd(h * 0.3)))), n % NCOL.Length, fs));
                }
            }
            x += w + (1 + R9i(3)) * fs; n++;
        }
        if (NE_sg.Count > 0) NE_sg[R9i(NE_sg.Count)].bad = true;           /* one of them has a loose wire */
    }
    void DrawNeon(double dt)
    {
        if (neW != W || neH != H) NeInit();
        double a = Math.Min(1, B * 2.4); int yH = NE_yH, n, k, i, x, y; int[] o; Sign9 s; Pt p; bool wet = S.weather == "rain" || S.weather == "thunder";
        Col(22, 22, 32, a); for (n = 0; n < NE_bl.Count; n++) { o = NE_bl[n]; Rect(o[0], yH - o[2], o[1], o[2]); }
        Col(44, 42, 60, a); for (n = 0; n < NE_bl.Count; n++) { o = NE_bl[n]; Rect(o[0], yH - o[2], o[1], 1); }
        for (k = 0; k < 2; k++) { if (k != 0) Col(120, 90, 170, a * 0.6); else Col(120, 96, 60, a * 0.6); for (n = 0; n < NE_wn.Count; n++) { o = NE_wn[n]; if (o[2] == k) Rect(o[0], o[1], 2, 1); } }
        Col(18, 18, 26, a * 0.8); Rect(0, yH, W, H - yH + 1);          /* the wet street */
        Col(70, 66, 84, a); Rect(0, yH, W, 1);
        Col(80, 73, 69, a * 0.45); for (x = 2; x < W; x += 14) Rect(x, Rd(yH + (H - yH) * 0.55), 6, 1);
        for (n = 0; n < NE_sg.Count; n++)
        {
            s = NE_sg[n];
            if (s.fl > 0) s.fl -= dt * SP; else if (R9() < dt * SP * (s.bad ? 0.5 : 0.06)) s.fl = 0.25 + R9() * 0.6;
            double lit = s.fl > 0 && (int)Math.Floor(s.fl * 22) % 3 == 0 ? 0.18 : 1; double[] tc = NCOL[s.c], fc = NCOL[s.f]; int gy;
            Col(tc, a * 0.07 * lit); Rect(s.x - 3, s.y - 3, s.w + 6, s.h + 6);
            Col(tc, a * 0.1 * lit); Rect(s.x - 1, s.y - 1, s.w + 2, s.h + 2);
            Col(16, 14, 22, a); Rect(s.x + 1, s.y + 1, s.w - 2, s.h - 2);
            for (k = 0; k < 2; k++)
            {
                Col(k != 0 ? fc : tc, a * lit * (k != 0 ? 0.85 : 1));
                for (i = 0; i < s.rr.Count; i++) { o = s.rr[i]; if (o[4] == k) Rect(s.x + o[0], s.y + o[1], o[2], o[3]); }
            }
            gy = yH + 1 + Rd((yH - s.y - s.h) * 0.7);                    /* its reflection, squashed and broken up by ripples */
            if (gy < H) { Col(tc, a * 0.05 * lit); Rect(s.x - 2, gy, s.w + 4, Math.Min(Rd(s.h * 0.7) + 2, H - gy)); }
            for (k = 0; k < 2; k++)
            {
                Col(k != 0 ? fc : tc, a * lit * 0.3);
                for (i = 0; i < s.rr.Count; i++)
                {
                    o = s.rr[i]; if (o[4] != k) continue;
                    for (y = 0; y < o[3]; y++)
                    {
                        int ry = yH + 1 + Rd((yH - (s.y + o[1] + y)) * 0.7);
                        if (ry <= yH || ry >= H || (ry + Math.Floor(T * 6)) % 3 == 0) continue;
                        Rect(s.x + o[0] + Rd(Math.Sin(ry * 1.3 + T * 3) * 1.2), ry, o[2], 1);
                    }
                }
            }
        }
        NE_ra += dt * SP * (wet ? 16 : 2);          /* rings on the puddles, many more while it rains */
        if (NE_ra > 40) NE_ra = 40;                    /* a wild speed in a hand-edited file must not stall the frame */
        while (NE_ra >= 1) { NE_ra -= 1; if (NE_rp.Count < 40) { p = Get9(); p.x = R9() * W; p.y = yH + 2 + R9() * (H - yH - 2); p.t = 0; NE_rp.Add(p); } }
        for (n = NE_rp.Count - 1; n >= 0; n--)
        {
            p = NE_rp[n]; p.t += dt * SP; if (p.t > 0.7) { NE_rp.RemoveAt(n); PT9.Add(p); continue; }
            k = 1 + Rd(p.t * 9); Col(131, 165, 152, a * 0.55 * (1 - p.t / 0.7)); R(p.x - (k >> 1), p.y, k, 1);
        }
        if (!carOn && R9() < dt * SP * 0.2) { k = R9() < 0.5 ? 1 : -1; carOn = true; carX = k > 0 ? -20 : W + 20; carD = k; carV = 35 + R9() * 25; }
        if (carOn)
        {
            carX += carD * carV * dt * SP;
            if (carX < -30 || carX > W + 30) carOn = false;
            else
            {
                y = yH + (carD > 0 ? 4 : 7); x = Rd(carX);
                int fx = carD > 0 ? x + 13 : x, bx = carD > 0 ? x : x + 13;
                Col(251, 241, 199, a * 0.12); Rect(carD > 0 ? fx + 1 : fx - 14, y - 2, 14, 2);        /* headlight beam */
                Col(251, 241, 199, a * 0.25); for (i = 1; i < 6; i += 2) Rect(fx, y + i, 1, 1);      /* and the lights in the wet */
                Col(251, 73, 52, a * 0.25); for (i = 1; i < 5; i += 2) Rect(bx, y + i, 1, 1);
                Col(12, 12, 16, Math.Min(1, a * 1.3)); Rect(x, y - 2, 14, 2); Rect(x + 3, y - 4, 7, 2);
                Col(251, 241, 199, a); Rect(fx, y - 2, 1, 1);
                Col(251, 73, 52, a); Rect(bx, y - 2, 1, 1);
            }
        }
    }

    /* birds (an extra): now and then a flock flies across the sky in a loose V, with the wind; nearer flocks are bigger */
    static readonly int[][][] BSP = {                /* wings up, level, down; far then near */
        new[] { new[] { -1, -1 }, new[] { 0, 0 }, new[] { 1, -1 } }, new[] { new[] { -1, 0 }, new[] { 0, 0 }, new[] { 1, 0 } }, new[] { new[] { -1, 1 }, new[] { 0, 0 }, new[] { 1, 1 } },
        new[] { new[] { -2, -2 }, new[] { -1, -1 }, new[] { 0, 0 }, new[] { 1, -1 }, new[] { 2, -2 } }, new[] { new[] { -2, 0 }, new[] { -1, -1 }, new[] { 0, 0 }, new[] { 1, -1 }, new[] { 2, 0 } },
        new[] { new[] { -2, 1 }, new[] { -1, 0 }, new[] { 0, 0 }, new[] { 1, 0 }, new[] { 2, 1 } } };
    sealed class Flock9 { public int d, nb; public bool near; public double x, y, v, back; public Pt[] b = new Pt[10]; }
    List<Flock9> BD_fl = new List<Flock9>(), BD_free = new List<Flock9>(); double BD_next = 0.3; bool BD_first = true;
    void DrawBirds(double dt)
    {
        double a = Math.Min(1, B * 2.4); int n, k, i; Flock9 f; Pt b;
        BD_next -= dt * SP;
        if (BD_next <= 0)
        {
            BD_next = 5 + R9() * 7;
            if (BD_fl.Count < 2)
            {
                int d = S.wind > 0 ? 1 : S.wind < 0 ? -1 : (R9() < 0.5 ? 1 : -1); bool near = R9() < 0.45; int cnt = 3 + R9i(near ? 5 : 8), gap = near ? 7 : 5;
                if (BD_free.Count > 0) { f = BD_free[BD_free.Count - 1]; BD_free.RemoveAt(BD_free.Count - 1); } else f = new Flock9();
                f.d = d; f.near = near; f.x = BD_first ? W * (d > 0 ? 0.3 : 0.7) : d > 0 ? -12 : W + 12; f.y = H * (0.08 + R9() * 0.3);
                f.v = (near ? 20 : 12) * (1 + Math.Abs(S.wind) / 100); f.back = (cnt >> 1) * gap + 8; f.nb = cnt;
                for (k = 0; k < cnt; k++)
                {
                    int rank = (k + 1) >> 1, side = k % 2 != 0 ? 1 : -1; b = f.b[k]; if (b == null) b = f.b[k] = new Pt();
                    b.dx = -d * rank * gap + (R9() - 0.5) * 2; b.dy = side * rank * (near ? 3 : 2) + (R9() - 0.5) * 2; b.p = R9() * 6.28;
                }
                BD_fl.Add(f); BD_first = false;
            }
        }
        for (n = BD_fl.Count - 1; n >= 0; n--)
        {
            f = BD_fl[n]; f.x += f.d * f.v * dt * SP;
            if ((f.d > 0 && f.x - f.back > W + 4) || (f.d < 0 && f.x + f.back < -4)) { BD_fl.RemoveAt(n); BD_free.Add(f); continue; }
            Col(235, 219, 178, a * (f.near ? 0.95 : 0.6));
            for (k = 0; k < f.nb; k++)
            {
                b = f.b[k]; double w = Math.Sin(T * (f.near ? 7 : 9) + b.p); int[][] sp = BSP[(w > 0.3 ? 0 : w < -0.3 ? 2 : 1) + (f.near ? 3 : 0)];
                int bx = Rd(f.x + b.dx), by = Rd(f.y + b.dy + Math.Sin(T * 1.2 + b.p) * 0.8);
                for (i = 0; i < sp.Length; i++) Rect(bx + sp[i][0], by + sp[i][1], 1, 1);
            }
        }
    }

    /* ---------- session 11: six new scenes and the fireworks extra ----------
       Same rules as the session 9 ones: own state, laid out again (lazily, on the first frame) when the size changes, plain blocks, state made once
       and reused, and random numbers only from R11() (the page's r11()), so every older effect sees exactly the same Rnd() numbers as before. */

    uint r11s = 20261111;
    double R11()                                     /* mulberry32 */
    {
        unchecked
        {
            r11s += 0x6D2B79F5u;
            uint t = (r11s ^ (r11s >> 15)) * (1u | r11s);
            t = (t + (t ^ (t >> 7)) * (61u | t)) ^ t;
            return (t ^ (t >> 14)) / 4294967296.0;
        }
    }
    int R11i(int n) { return (int)Math.Floor(R11() * n); }

    /* a ground outline as plain blocks, worked out once per size: top[x] = the first ground row of column x, the colour of a block comes from
       Cls11 (mode 0: 1 on the top row, 0 below it; mode 1, dunes: lit[x] ? (top row ? 2 : 1) : 0). Flat list {x, y, w, h, colour, ...}, colour by colour. */
    static int Cls11(int[] top, int[] lit, int mode, int x, int y)
    {
        if (mode == 0) return y == top[x] ? 1 : 0;
        return lit[x] != 0 ? (y == top[x] ? 2 : 1) : 0;
    }
    static int[] Runs11(int[] top, int[] lit, int mode, int nc, int y1)
    {
        int lo = 1000000000, hi = -1000000000, n = top.Length, x, y, c, st; bool on; List<int> o = new List<int>();
        for (x = 0; x < n; x++) { if (top[x] < lo) lo = top[x]; if (top[x] > hi) hi = top[x]; }
        if (hi > y1) hi = y1;
        for (c = 0; c < nc; c++)
        {
            for (y = lo; y <= hi; y++) for (x = 0, st = -1; x <= n; x++)
            {
                on = x < n && top[x] <= y && Cls11(top, lit, mode, x, y) == c;
                if (on && st < 0) st = x;
                if (!on && st >= 0) { o.Add(st); o.Add(y); o.Add(x - st); o.Add(1); o.Add(c); st = -1; }
            }
            if (hi < y1) for (x = 0, st = -1; x <= n; x++)      /* under the lowest dip every column is ground: whole runs of columns */
            {
                on = x < n && Cls11(top, lit, mode, x, hi + 1) == c;
                if (on && st < 0) st = x;
                if (!on && st >= 0) { o.Add(st); o.Add(hi + 1); o.Add(x - st); o.Add(y1 - hi); o.Add(c); st = -1; }
            }
        }
        return o.ToArray();
    }
    double[] ra11 = new double[3];                   /* the alpha of each colour for RunsDraw */
    void RunsDraw(int[] rr, double[][] cols)         /* cols[colour] = the fill for that colour, ra11[colour] = its alpha */
    {
        int c = -1;
        for (int i = 0; i < rr.Length; i += 5)
        {
            if (rr[i + 4] != c) { c = rr[i + 4]; Col(cols[c], ra11[c]); }
            Rect(rr[i], rr[i + 1], rr[i + 2], rr[i + 3]);
        }
    }
    static int[] Spr11(string[] rows)                /* a picture of 'x' and '.' as runs {column, row, length, ...} */
    {
        List<int> o = new List<int>(); int r, q, st;
        for (r = 0; r < rows.Length; r++) for (q = 0, st = -1; q <= rows[r].Length; q++)
        {
            bool on = q < rows[r].Length && rows[r][q] == 'x';
            if (on && st < 0) st = q;
            if (!on && st >= 0) { o.Add(st); o.Add(r); o.Add(q - st); st = -1; }
        }
        return o.ToArray();
    }
    void SprDraw(int[] rr, int x, int y, int fs) { for (int i = 0; i < rr.Length; i += 3) Rect(x + rr[i] * fs, y + rr[i + 1] * fs, rr[i + 2] * fs, fs); }
    sealed class Dot11 { public double x, y, p; public int w, c; }

    /* night train: a stone viaduct over a river, hills with a few village lights; now and then a train with lit windows
       crosses (the signal turns green first, red behind it), its smoke hangs in the air and its windows shine in the water */
    sealed class Smoke11 { public bool on; public double x, y, t, life = 1; }
    static readonly double[][] TRHILL = { C(24, 30, 48), C(44, 52, 74) };
    int trW = -1, trH = -1, tr_fs, tr_deck, tr_riv, tr_dh, tr_pw, tr_lo, tr_sx, tr_smI, tr_n, tr_d = 1, tr_dir = 1, tr_sig;
    bool tr_on; double tr_x, tr_v, tr_next, tr_spark, tr_spx, tr_lx, tr_smT; int[] tr_win = new int[8];
    int[] tr_hill = new int[1], tr_cols = new int[1], tr_pier = new int[1], tr_mk = new int[1];
    List<Dot11> tr_vil = new List<Dot11>(), tr_gl = new List<Dot11>(); Smoke11[] tr_sm = new Smoke11[28];
    void TrInit()
    {
        trW = W; trH = H;
        int fs = H >= 90 ? 2 : 1, deck = Rd(H * 0.64), riv = Rd(H * 0.87), dh = Math.Max(2, Rd(H * 0.025));
        int span = Math.Max(12, Rd(H * 0.19)), pw = Math.Max(3, Rd(span * 0.24)), off = R11i(span); double p1 = R11(), p2 = R11();
        int[] hill = new int[W], bot = new int[W]; int x, k, q, b = 0; double u;
        tr_fs = fs; tr_deck = deck; tr_riv = riv; tr_dh = dh; tr_pw = pw; tr_lo = 16 * fs; tr_sx = Rd(W * 0.1); tr_smI = 0; tr_smT = 0;
        tr_on = false; tr_x = 0; tr_d = 1; tr_v = 0; tr_n = 0; for (k = 0; k < 8; k++) tr_win[k] = 0; tr_next = 2.5; tr_dir = 1; tr_sig = 0; tr_spark = 0; tr_spx = 0; tr_lx = 0;
        tr_vil.Clear(); tr_gl.Clear();
        for (x = 0; x < W; x++) { u = x / (double)W; hill[x] = Rd(H * (0.6 - 0.15 * (Tri(u * 1.7 + p1) * 0.65 + Tri(u * 4.3 + p2) * 0.35))); }
        tr_hill = Runs11(hill, null, 0, 2, riv);
        for (k = 0; k < 18; k++)
        {
            x = 2 + R11i(Math.Max(1, W - 4));
            if (hill[x] < deck - 3) { Dot11 d = new Dot11(); d.x = x; d.y = hill[x] + 2 + R11i(deck - hill[x] - 3); d.p = R11() * 6.28; d.c = R11() < 0.25 ? 1 : 0; tr_vil.Add(d); }
        }
        int crown = deck + dh, spring = crown + Math.Max(3, Rd(span * 0.42)), last = -1, st = 0; double half = (span - pw) / 2.0;
        List<int> cols = new List<int>(), pier = new List<int>(), mk = new List<int>();
        for (x = 0; x <= W; x++)                     /* the stone under the deck, column by column (equal ones merged): piers go down to the water, arches curve up */
        {
            if (x < W)
            {
                q = (x + off) % span;
                if (q < pw) b = riv;
                else { u = q - pw - half + 0.5; b = Rd(spring - Math.Sqrt(Math.Max(0, half * half - u * u)) * (spring - crown) / half); }
                if (q == 0 || (x == 0 && q < pw)) pier.Add(x - q);
                bot[x] = b;
            }
            if (x == W || b != last) { if (x > 0) { cols.Add(st); cols.Add(x - st); cols.Add(last); } st = x; last = b; }
        }
        for (k = 0; k < Rd(W / 5.0); k++)
        {
            x = R11i(W - 2); q = deck + dh + 1 + R11i(Math.Max(1, riv - deck - dh - 2));
            if (q < bot[x] - 1 && q < bot[x + 1] - 1) { mk.Add(x); mk.Add(q); }
        }
        tr_cols = cols.ToArray(); tr_pier = pier.ToArray(); tr_mk = mk.ToArray();
        for (k = 0; k < 12; k++) { Dot11 g = new Dot11(); g.x = R11() * W; g.y = riv + 2 + R11i(Math.Max(1, H - riv - 2)); g.w = 2 + R11i(4); g.p = R11() * 6.28; tr_gl.Add(g); }
        for (k = 0; k < 28; k++) tr_sm[k] = new Smoke11();
        TrGo(0.45);                                  /* the scene starts with a train already on the bridge */
    }
    void TrGo(double at)                             /* a train sets off; at >= 0: it is already that far across */
    {
        int k; double len;
        tr_on = true; tr_d = tr_dir; tr_dir = -tr_dir; tr_n = 4 + R11i(4); tr_v = Math.Max(24, W * (0.1 + R11() * 0.06)); len = tr_lo + tr_n * 14 * tr_fs;
        tr_x = at >= 0 ? W * at - len : tr_d > 0 ? -len - 4 : W + 4; tr_smT = 0;
        for (k = 0; k < tr_n; k++) tr_win[k] = 1 + R11i(15);       /* which of its 4 windows are lit, as bits */
    }
    double TrX(int q, int w) { return tr_d > 0 ? tr_lx + q : tr_lx + tr_lo - q - w; }      /* a part of the engine, measured from its back, facing the way it runs */
    double TrCar(int k, int cl, int fs) { return tr_d > 0 ? tr_x + k * (cl + fs) : tr_x + tr_lo + fs + k * (cl + fs); }
    void DrawTrain(double dt)
    {
        if (trW != W || trH != H) TrInit();
        double a = Math.Min(1, B * 2.2), x, s; int fs = tr_fs, deck = tr_deck, riv = tr_riv, ch = 5 * fs, cl = 13 * fs, lo = tr_lo, n, k, i, y, w, len = lo + tr_n * (cl + fs), p, xi; Smoke11 sm; Dot11 d;
        if (!tr_on)                                  /* waiting: the signal goes green a little before the train comes */
        {
            tr_next -= dt * SP; tr_sig = tr_next < 2.5 ? 1 : 0;
            if (tr_next <= 0) { TrGo(-1); len = lo + tr_n * (cl + fs); }
        }
        else
        {
            tr_x += tr_d * tr_v * dt * SP;
            x = tr_d > 0 ? tr_x + len : tr_x; if ((tr_d > 0 && x > tr_sx) || (tr_d < 0 && x < tr_sx)) tr_sig = 0;
            if ((tr_d > 0 && tr_x > W + 4) || (tr_d < 0 && tr_x + len < -4)) { tr_on = false; tr_next = 6 + R11() * 9; }
        }
        tr_lx = tr_d > 0 ? tr_x + tr_n * (cl + fs) : tr_x;
        ra11[0] = a; ra11[1] = a; RunsDraw(tr_hill, TRHILL);
        for (n = 0; n < tr_vil.Count; n++) { d = tr_vil[n]; if (d.c != 0) Col(131, 165, 152, a * (0.5 + 0.35 * Math.Sin(T * 0.6 + d.p))); else Col(250, 189, 47, a * (0.5 + 0.35 * Math.Sin(T * 0.6 + d.p))); R(d.x, d.y, 1, 1); }
        Col(10, 26, 40, Math.Min(1, a * 1.1)); R(0, riv, W, H - riv + 1);                                    /* the river */
        Col(50, 74, 96, a * 0.8); R(0, riv, W, 1);
        Col(26, 28, 36, a * 0.7); k = Rd((riv - deck) * 0.45);                                               /* the piers in the water, broken up by ripples */
        for (n = 0; n < tr_pier.Length; n++) for (i = 0; i < k; i += 2) R(tr_pier[n] + Rd(Math.Sin(T * 1.6 + i * 0.8 + n) * 0.8), riv + 1 + i, tr_pw, 1);
        Col(131, 165, 152, a * 0.45);
        for (n = 0; n < tr_gl.Count; n++) { d = tr_gl[n]; d.x += dt * SP * (2 + S.wind * 0.04); if (d.x > W) d.x -= W + 6; else if (d.x < -6) d.x += W + 6; if (Math.Sin(T * 1.3 + d.p) > -0.2) R(d.x, d.y, d.w, 1); }
        Col(50, 46, 52, a); R(0, deck, W, tr_dh);                                                            /* the viaduct */
        Col(38, 35, 42, a); for (n = 0; n < tr_cols.Length; n += 3) R(tr_cols[n], deck + tr_dh, tr_cols[n + 1], tr_cols[n + 2] - deck - tr_dh);
        Col(58, 54, 60, a); for (n = 0; n < tr_mk.Length; n += 2) R(tr_mk[n], tr_mk[n + 1], 2, 1);
        x = tr_sx;                                                                                           /* the signal */
        Col(20, 20, 26, a); R(x, deck - 10 * fs, fs, 10 * fs);
        if (tr_sig != 0) Col(110, 240, 140, a * 0.14); else Col(251, 73, 52, a * 0.14);
        R(x - 2 * fs, deck - 13 * fs, 5 * fs, 5 * fs);
        if (tr_sig != 0) Col(110, 240, 140, a); else Col(251, 73, 52, a);
        R(x, deck - 11 * fs, fs, fs);
        if (tr_on)
        {
            tr_smT += dt * SP;
            while (tr_smT > 0.11) { tr_smT -= 0.11; sm = tr_sm[tr_smI]; tr_smI = (tr_smI + 1) % tr_sm.Length; sm.on = true; sm.x = TrX(11 * fs, 2 * fs) + fs; sm.y = deck - 1 - ch - 3 * fs; sm.t = 0; sm.life = 2.4 + R11() * 2; }
        }
        for (n = 0; n < tr_sm.Length; n++)           /* the smoke stays where it was let out: it rises, grows, leans with the wind and thins */
        {
            sm = tr_sm[n]; if (!sm.on) continue;
            sm.t += dt * SP; if (sm.t > sm.life) { sm.on = false; continue; }
            s = sm.t / sm.life; sm.y -= dt * SP * (6 - s * 4) * fs; sm.x += dt * SP * (S.wind * 0.25 + 1);
            w = Rd((1 + s * 3) * fs); Col(150, 150, 168, a * 0.3 * (1 - s));
            R(sm.x - w, sm.y - (w >> 1), w * 2, w); if (w > 1) R(sm.x - (w >> 1), sm.y - w, w, w * 2);
        }
        y = deck - 1 - ch;
        if (tr_on)
        {
            Col(24, 24, 32, Math.Min(1, a * 1.3));
            for (k = 0; k < tr_n; k++) R(TrCar(k, cl, fs), y, cl, ch);
            R(tr_x, y + 3 * fs, len, fs);            /* couplings */
            R(TrX(0, 5 * fs), y - 2 * fs, 5 * fs, ch + 2 * fs); R(TrX(5 * fs, 10 * fs), y + fs, 10 * fs, ch - fs);        /* the engine: cab, boiler, dome, chimney, buffer */
            R(TrX(7 * fs, 2 * fs), y, 2 * fs, fs); R(TrX(11 * fs, 2 * fs), y - 2 * fs, 2 * fs, 3 * fs); R(TrX(15 * fs, fs), y + 2 * fs, fs, ch - 2 * fs);
            Col(52, 54, 70, a); for (k = 0; k < tr_n; k++) R(TrCar(k, cl, fs) + fs, y, cl - 2 * fs, fs);
            for (i = 0; i < 2; i++)                  /* windows: lit ones warm, the others dim */
            {
                if (i != 0) Col(250, 200, 110, a); else Col(60, 56, 64, a);
                for (k = 0; k < tr_n; k++) { x = TrCar(k, cl, fs) + fs; for (n = 0; n < 4; n++) if (((tr_win[k] >> n) & 1) == i) R(x + n * 3 * fs, y + fs + fs, 2 * fs, 2 * fs); }
            }
            Col(254, 150, 50, a * (0.75 + 0.25 * Math.Sin(T * 13))); R(TrX(fs, 2 * fs), y - fs, 2 * fs, 2 * fs);           /* firelight in the cab */
            x = TrX(15 * fs, fs); Col(255, 244, 200, a); R(x, y + fs, fs, fs);                                                  /* the headlamp and its beam */
            for (k = 0; k < 4; k++) { w = 8 * fs; Col(251, 241, 199, a * 0.08 * (1 - k / 4.0)); R(tr_d > 0 ? x + fs + k * w : x - (k + 1) * w, y + fs - k * fs / 2.0 - (k >> 1), w, fs + k); }
            if (tr_spark > 0) tr_spark -= dt * SP; else if (R11() < dt * SP * 1.2) { tr_spark = 0.07; tr_spx = tr_x + R11() * len; }
            if (tr_spark > 0) { Col(200, 225, 255, a); R(tr_spx, deck - 1, fs, fs); }
            Col(250, 200, 110, a * 0.22);                                                                                       /* its windows in the river */
            p = riv + 2 + Rd((riv - y) * 0.3);
            for (k = 0; k < tr_n; k++) { x = TrCar(k, cl, fs) + fs; for (n = 0; n < 4; n++) if (((tr_win[k] >> n) & 1) != 0 && (n + k + (int)Math.Floor(T * 4)) % 4 != 0) R(x + n * 3 * fs + Rd(Math.Sin(T * 2 + x * 0.3 + n)), p + (n & 1), 2 * fs, 1); }
        }
        Col(64, 60, 66, a); R(0, deck - 1, W, 1);                                                            /* the rail and a thin railing in front of the train */
        Col(40, 38, 46, a * 0.8); R(0, deck - 1 - 2 * fs, W, 1); for (xi = 1; xi < W; xi += 6 * fs) R(xi, deck - 2 * fs, 1, 2 * fs - 1);
    }

    /* hot-air balloons: striped balloons drift over rolling hills with the wind; when one sinks below its height the pilot
       fires the burner (a flame and a glow) and it climbs again, now and then just a short blip */
    sealed class Bal11 { public double z, x, y, cy, vy, burn; public int c, r0, eh; public int[] hw; }
    sealed class Mist11 { public double x, y, sp; public int w; }
    static readonly double[][][] BLC = {
        new[] { C(204, 56, 48), C(250, 189, 47) }, new[] { C(60, 120, 180), C(235, 219, 178) }, new[] { C(120, 170, 90), C(250, 189, 47) },
        new[] { C(211, 134, 155), C(131, 165, 152) }, new[] { C(254, 128, 25), C(130, 80, 160) }, new[] { C(250, 189, 47), C(69, 133, 136) } };
    static readonly double[][][] BLCOL = MakeBlcol();       /* per balloon, per band k: the colour, the lit one, the shaded one, rounded the way the page's rgb() rounds them */
    static double[][][] MakeBlcol()
    {
        var o = new double[BLC.Length][][];
        for (int c = 0; c < BLC.Length; c++)
        {
            o[c] = new double[6][];
            for (int k = 0; k < 6; k++)
            {
                double[] cc = BLC[c][k & 1], m = k < 2 ? cc : k < 4 ? Mix(cc, C(255, 236, 200), 0.35) : Mix(cc, C(16, 16, 34), 0.45);
                o[c][k] = C(Rd(m[0]), Rd(m[1]), Rd(m[2]));
            }
        }
        return o;
    }
    static readonly double[][][] BLHC = { new[] { C(50, 62, 86), C(78, 90, 114) }, new[] { C(38, 56, 66), C(66, 90, 92) }, new[] { C(26, 38, 40), C(46, 64, 56) } };
    static readonly double[] BLMY = { 0.83, 0.9, 0.96 };
    int blW = -1, blH = -1; double bl_sz; int[][] bl_hl = new int[3][]; List<int> bl_trees = new List<int>(); List<Bal11> bl_bl = new List<Bal11>(); Mist11[] bl_mist = new Mist11[3];
    static readonly double[][] BLSPEC = { new[] { 0.79, 0.07, 1.3 }, new[] { 0.87, 0.07, 2.2 }, new[] { 0.95, 0.06, 3.4 } };
    void BlInit()
    {
        blW = W; blH = H; bl_sz = Math.Max(0.55, Math.Min(1.7, H / 140.0)); bl_trees.Clear(); bl_bl.Clear();
        int l, x, k, i, r0, eh, bx; double u, p1, p2, z, uu; int[] top;
        for (l = 0; l < 3; l++)
        {
            p1 = R11() * 6.28; p2 = R11() * 6.28; top = new int[W];
            for (x = 0; x < W; x++) { u = x / (double)W * BLSPEC[l][2] * 6.28; top[x] = Rd(H * (BLSPEC[l][0] - BLSPEC[l][1] * (0.5 + 0.35 * Math.Sin(u + p1) + 0.15 * Math.Sin(u * 2.7 + p2)))); }
            bl_hl[l] = Runs11(top, null, 0, 2, H);
            if (l == 1) for (k = 0; k < 10; k++) { bx = 1 + R11i(Math.Max(1, W - 2)); bl_trees.Add(bx); bl_trees.Add(top[bx]); }
        }
        for (k = 0; k < 6; k++)
        {
            Bal11 b = new Bal11();
            z = (k + R11()) / 6; b.z = z; b.x = R11() * 1.2 - 0.1; b.c = k % BLC.Length; b.burn = 0; b.vy = 0;
            r0 = Math.Max(2, Rd((2 + z * 5) * bl_sz)); eh = Rd(r0 * 2.2); b.hw = new int[eh];
            for (i = 0; i < eh; i++) { uu = i / (double)eh; b.hw[i] = Math.Max(1, Rd(uu < 0.6 ? r0 * Math.Sqrt(1 - Math.Pow((0.6 - uu) / 0.6, 2)) : r0 * (1 - (uu - 0.6) / 0.4 * 0.72))); }
            b.r0 = r0; b.eh = eh; b.cy = H * (z < 0.5 ? 0.08 + R11() * 0.18 : 0.26 + R11() * 0.2); b.y = b.cy + (R11() - 0.5) * 6;
            bl_bl.Add(b);
        }
        for (k = 0; k < 3; k++) { Mist11 m = new Mist11(); m.x = R11(); m.y = BLMY[k]; m.w = Math.Max(10, Rd((20 + R11i(24)) * bl_sz)); m.sp = 0.5 + R11(); bl_mist[k] = m; }
    }
    void DrawBalloons(double dt)
    {
        if (blW != W || blH != H) BlInit();
        double a = Math.Min(1, B * 2.2), sz = bl_sz, al, fl; int n, k, i, w, X, Y, bs, m, ey, bh; Bal11 b; Mist11 o; double[][] bc;
        for (n = 0; n < bl_bl.Count; n++)
        {
            b = bl_bl[n];
            if (b.burn > 0) { b.burn -= dt * SP; b.vy -= dt * SP * 2.6 * sz; }
            else { b.vy += dt * SP * 0.9 * sz; if ((b.y > b.cy + 2 && b.vy > 0) || R11() < dt * SP * 0.03) b.burn = 0.8 + R11() * 1.8; }
            b.vy = Math.Max(-3.5 * sz, Math.Min(2.2 * sz, b.vy)); b.y += b.vy * dt * SP;
            b.x += dt * SP * (0.004 + S.wind / 100 * 0.03) * (0.35 + 0.65 * b.z);
            if (b.x > 1.12) b.x -= 1.24; else if (b.x < -0.12) b.x += 1.24;
            X = Rd(b.x * W); Y = Rd(b.y); al = a * (0.5 + 0.5 * b.z); bs = Math.Max(1, Rd(b.r0 * 0.5));
            fl = b.burn > 0 ? 0.6 + 0.4 * Math.Sin(T * 40 + n) : 0;
            bc = BLCOL[b.c];
            for (k = 0; k < 6; k++)                  /* the envelope: two colours in bands, each lit on the left and shaded on the right */
            {
                Col(bc[k], al);
                for (i = 0; i < b.eh; i++)
                {
                    if (((i / bs) & 1) != (k & 1)) continue;
                    w = b.hw[i];
                    if (k < 2) Rect(X - w, Y + i, w * 2 + 1, 1); else if (k < 4) Rect(X - w, Y + i, Math.Max(1, Rd(w * 0.55)), 1); else Rect(X + w + 1 - Math.Max(1, Rd(w * 0.45)), Y + i, Math.Max(1, Rd(w * 0.45)), 1);
                }
            }
            m = Math.Max(1, Rd(b.r0 * 0.28)); ey = Y + b.eh; bh = Math.Max(2, Rd(b.r0 * 0.45));
            Col(60, 50, 44, al); Rect(X - m, ey, 1, bh); Rect(X + m, ey, 1, bh);                              /* ropes and the basket */
            Col(120, 76, 44, al); Rect(X - m, ey + bh, m * 2 + 1, Math.Max(1, Rd(bh * 0.8)));
            if (fl > 0)                              /* the burner: a flame, and the mouth of the balloon glowing */
            {
                Col(254, 128, 25, al * 0.3 * fl); Rect(X - b.hw[b.eh - 1] - 1, ey - 3, b.hw[b.eh - 1] * 2 + 3, 4);
                Col(250, 214, 100, al * fl); Rect(X, ey, 1, Math.Max(1, bh - 1));
            }
        }
        for (k = 0; k < 3; k++)
        {
            ra11[0] = a; ra11[1] = a; RunsDraw(bl_hl[k], BLHC[k]);
            if (k == 1) { Col(24, 36, 36, a); for (n = 0; n < bl_trees.Count; n += 2) { Rect(bl_trees[n] - 1, bl_trees[n + 1] - 3, 3, 2); Rect(bl_trees[n], bl_trees[n + 1] - 4, 1, 4); } }
            o = bl_mist[k]; o.x += dt * SP * (0.003 + S.wind / 100 * 0.02) * o.sp;                       /* a band of mist in each valley */
            if (o.x > 1.2) o.x -= 1.4; else if (o.x < -0.2) o.x += 1.4;
            Col(213, 196, 180, a * 0.16); X = Rd(o.x * W); Y = Rd(o.y * H);
            Rect(X + 3, Y - 1, o.w - 6, 1); Rect(X, Y, o.w, 2); Rect(X + 2, Y + 2, o.w - 4, 1);
        }
    }

    /* desert dunes under the night sky: a camel caravan with a lantern walks the middle ridge, sand blows off the crests with
       the wind (a lot more when it is strong), and now and then a sandstorm sweeps through */
    static readonly string[] CAMEL0 = { ".........xxx", "...xx....xx.", "..xxxx...x..", ".xxxxxx.xx..", ".xxxxxxxxx..", "x.xxxxxxx...", "..xxxxxxx..." };
    static readonly string[] CAMEL1 = { "..x..x.x..x.", ".x...x.x...x" }, CAMEL2 = { "...xx...xx..", "...xx...xx.." };
    static readonly int[] CAMB = Spr11(CAMEL0), CAML1 = Spr11(CAMEL1), CAML2 = Spr11(CAMEL2);
    static readonly double[][][] DNC = {
        new[] { C(50, 42, 56), C(80, 66, 72), C(112, 92, 88) }, new[] { C(58, 44, 50), C(100, 76, 66), C(144, 112, 88) }, new[] { C(66, 46, 42), C(120, 88, 66), C(170, 128, 92) } };
    static readonly double[][] DNSPEC = { new[] { 0.72, 0.1, 1.2 }, new[] { 0.81, 0.11, 1.9 }, new[] { 0.93, 0.09, 2.8 } };
    sealed class Sand11 { public bool on; public double x, y, vx, vy, t, life = 1; public int l = 1; }
    sealed class Streak11 { public double x, y, v; public int w; }
    static double Dune11(double u)                   /* a wind-shaped dune: a long gentle rise, a crest, a short steep fall */
    {
        u -= Math.Floor(u);
        if (u < 0.72) { u /= 0.72; return u * u * (3 - 2 * u); }
        return 1 - (u - 0.72) / 0.28;
    }
    int dnW = -1, dnH = -1, dn_fs, dn_sI; double dn_sAcc, dn_st = -1, dn_dur = 1, dn_next, dn_cx0; int[][] dn_top = new int[3][], dn_rr = new int[3][]; int[] dn_cr = new int[1];
    Sand11[] dn_sa = new Sand11[70]; Streak11[] dn_sk = new Streak11[50];
    void DnInit()
    {
        dnW = W; dnH = H; dn_fs = H >= 180 ? 2 : 1; dn_sI = 0; dn_sAcc = 0; dn_st = -1; dn_dur = 1; dn_next = 14 + R11() * 10; dn_cx0 = W * 0.25;
        int l, x, k; double p, u; int[] top, lit; List<int> cr = new List<int>();
        for (l = 0; l < 3; l++)
        {
            p = R11(); top = new int[W]; lit = new int[W];
            for (x = 0; x < W; x++)                  /* every dune its own height; which side is lit comes from where we are on the dune */
            {
                u = x / (double)W * DNSPEC[l][2] + p;
                top[x] = Rd(H * (DNSPEC[l][0] - DNSPEC[l][1] * Dune11(u) * (0.7 + 0.3 * Math.Sin(u * 2.3 + p * 9))));
                lit[x] = u - Math.Floor(u) < 0.72 ? 1 : 0;
            }
            dn_top[l] = top; dn_rr[l] = Runs11(top, lit, 1, 3, H);
            if (l != 0) for (x = 4; x < W - 4; x++) if (top[x] <= top[x - 1] && top[x] < top[x + 1] && top[x] < top[x - 4] && top[x] < top[x + 4]) { cr.Add(x); cr.Add(top[x]); cr.Add(l); }
        }
        dn_cr = cr.ToArray();
        for (k = 0; k < 70; k++) dn_sa[k] = new Sand11();
        for (k = 0; k < 50; k++) { Streak11 s = new Streak11(); s.x = R11() * W; s.y = H * (0.3 + R11() * 0.68); s.w = 2 + R11i(6); s.v = 50 + R11() * 70; dn_sk[k] = s; }
    }
    void DrawDunes(double dt)
    {
        if (dnW != W || dnH != H) DnInit();
        double a = Math.Min(1, B * 2.2), gust = Math.Abs(S.wind) / 50, e = 0, kk; int fs = dn_fs, dir = S.wind < 0 ? -1 : 1, l, n, k, x, y; Sand11 o;
        if (dn_st < 0) { dn_next -= dt * SP * (1 + gust * 2); if (dn_next <= 0) { dn_st = 0; dn_dur = 7 + R11() * 5; } }      /* the storm swells and dies down */
        else { dn_st += dt * SP; if (dn_st > dn_dur) { dn_st = -1; dn_next = 30 + R11() * 25; } else e = Math.Sin(Math.PI * dn_st / dn_dur); }
        e = Math.Max(e, (gust - 0.6) * 1.5);         /* a strong wind keeps some sand in the air all the time */
        for (l = 0; l < 3; l++)
        {
            ra11[0] = a; ra11[1] = a; ra11[2] = a; RunsDraw(dn_rr[l], DNC[l]);
            if (l != 1) continue;
            /* the caravan walks the middle ridge: five camels, a rider on the first one, and his lantern */
            int[] top = dn_top[1]; int gap = 14 * fs, fr = (int)Math.Floor(T * 2.2) % 2, lx = -99, ly = 0, ft = 0;
            dn_cx0 += dt * SP * 4 * fs;
            if (dn_cx0 - 5 * gap > W + 4) dn_cx0 = -12 * fs - R11() * 40;
            Col(30, 22, 28, Math.Min(1, a * 1.3));
            for (n = 0; n < 5; n++)
            {
                x = Rd(dn_cx0 - n * gap); if (x < -12 * fs || x >= W) continue;
                k = top[Math.Max(0, Math.Min(W - 1, x + 6 * fs))]; y = k - 9 * fs + 1;
                SprDraw(CAMB, x, y, fs); SprDraw(((fr + n) & 1) != 0 ? CAML2 : CAML1, x, y + 7 * fs, fs);
                if (n == 0) { Rect(x + 3 * fs, y - fs, 2 * fs, 2 * fs); Rect(x + 4 * fs, y - 2 * fs, fs, fs); lx = x + 11 * fs; ly = y + 3 * fs + Rd(Math.Sin(T * 3)); ft = k; }
            }
            if (lx > -99)
            {
                kk = 0.8 + 0.2 * Math.Sin(T * 9);
                Col(250, 180, 70, a * 0.1 * kk); Rect(lx - 2 * fs, ly - 2 * fs, 5 * fs, 5 * fs); Rect(lx - 4 * fs, ft, 9 * fs, fs);
                Col(250, 180, 70, a * 0.18 * kk); Rect(lx - fs, ly - fs, 3 * fs, 3 * fs);
                Col(252, 214, 120, a); Rect(lx, ly, fs, fs);
            }
        }
        dn_sAcc += dt * SP * (2 + gust * 14 + e * 30);          /* sand blown off the crests */
        while (dn_sAcc >= 1)
        {
            dn_sAcc -= 1; if (dn_cr.Length == 0) break;
            k = R11i(dn_cr.Length / 3) * 3; o = dn_sa[dn_sI]; dn_sI = (dn_sI + 1) % dn_sa.Length;
            o.on = true; o.x = dn_cr[k]; o.y = dn_cr[k + 1]; o.l = dn_cr[k + 2]; o.vx = dir * (5 + R11() * 9 + gust * 20); o.vy = -(1 + R11() * 3); o.t = 0; o.life = 1.2 + R11() * 1.8;
        }
        for (n = 0; n < dn_sa.Length; n++)
        {
            o = dn_sa[n]; if (!o.on) continue;
            o.t += dt * SP; if (o.t > o.life) { o.on = false; continue; }
            o.vy += dt * SP * 3; o.x += o.vx * dt * SP; o.y += o.vy * dt * SP;
            Col(DNC[o.l][2], a * 0.7 * (1 - o.t / o.life)); R(o.x, o.y, 1, 1);
        }
        if (e > 0)                                   /* the storm: a haze over the land and streaks of sand racing past */
        {
            Col(150, 112, 78, a * 0.16 * e); R(0, Rd(H * 0.3), W, H);
            Col(200, 160, 116, a * 0.45 * e);
            k = Rd(dn_sk.Length * Math.Min(1, e));
            for (n = 0; n < k; n++) { Streak11 q = dn_sk[n]; q.x += dir * q.v * dt * SP * (0.6 + gust); if (q.x > W + 8) q.x -= W + 16; else if (q.x < -8) q.x += W + 16; R(q.x, q.y, q.w, 1); }
        }
    }

    /* synth sunset: a striped sun sinking behind a neon grid that rolls towards you, purple ranges with glowing rims, a palm on
       each side swaying in the wind; now and then a spark runs down one of the grid lines */
    static readonly double[][] PALM11 = { new[] { -2.95, 1 }, new[] { -2.45, 1 }, new[] { -1.95, 0.75 }, new[] { -1.25, 0.75 }, new[] { -0.7, 1 }, new[] { -0.2, 1 } };   /* frond directions (radians) and lengths */
    static readonly double[][] SYMT = { C(30, 12, 54), C(255, 90, 210) };
    sealed class Star11 { public int x, y; public double p; }
    int syW = -1, syH = -1, sy_yH, sy_sr, sy_gk; double sy_gt = -1, sy_next = 1.5; int[] sy_mt = new int[1]; Star11[] sy_st = new Star11[26];
    void SyInit()
    {
        syW = W; syH = H;
        int yH = Rd(H * 0.6), x, k; double p1 = R11(), p2 = R11(), u, d; int[] top = new int[W];
        sy_yH = yH; sy_sr = Math.Max(6, Rd(H * 0.21)); sy_gk = 0; sy_gt = -1; sy_next = 1.5;
        for (x = 0; x < W; x++) { u = x / (double)W; d = Clamp((Math.Abs(u - 0.5) - 0.1) / 0.3); top[x] = Rd(yH - H * 0.25 * d * (0.35 + 0.65 * d) * (Tri(u * 3.1 + p1) * 0.7 + Tri(u * 7.7 + p2) * 0.3)); }
        sy_mt = Runs11(top, null, 0, 2, yH - 1);
        for (k = 0; k < 26; k++) { Star11 s = new Star11(); s.x = R11i(W); s.y = R11i(Math.Max(1, Rd(H * 0.42))); s.p = R11() * 6.28; sy_st[k] = s; }
    }
    void SyPalm(int px, int side)
    {
        int th = Rd(H * 0.4), i, j, L, f; double sw = S.wind / 50 * 2 + Math.Sin(T * 0.9 + px) * 0.7, x, tx, ty, an, c, s;
        for (i = 0; i < th; i++) { x = px + side * Math.Sin(i / (double)th * 1.3) * th * 0.14 + sw * (i / (double)th) * (i / (double)th) * 2; R(x, H - i, i < th * 0.3 ? 3 : 2, 1); }
        tx = px + side * Math.Sin(1.3) * th * 0.14 + sw * 2; ty = H - th;
        for (f = 0; f < PALM11.Length; f++)
        {
            an = PALM11[f][0] + sw * 0.06; c = Math.Cos(an); s = Math.Sin(an); L = Math.Max(3, Rd(th * 0.42 * PALM11[f][1]));
            for (j = 1; j <= L; j++) R(tx + c * j, ty + s * j + (j / (double)L) * (j / (double)L) * L * 0.6, j < L * 0.7 ? 2 : 1, 1);
        }
    }
    void DrawSynth(double dt)
    {
        if (syW != W || syH != H) SyInit();
        double a = Math.Min(1, B * 2.2), q, sd, xd, tm; int yH = sy_yH, sr = sy_sr, scx = Rd(W / 2.0), scy = yH - Rd(sr * 0.25), gh = H - yH, n, k, y, dy, hw, iq, per, si, sp, K, x0, y0, q0; Star11 o;
        for (n = 0; n < sy_st.Length; n++) { o = sy_st[n]; q = Math.Sin(T * 1.1 + o.p); if (q > -0.3) { Col(235, 219, 230, a * (0.25 + 0.35 * q)); R(o.x, o.y, 1, 1); } }
        Col(255, 80, 170, a * 0.07);                                                  /* a soft glow round the sun */
        for (y = scy - sr - 4; y < yH; y++) { dy = y - scy; iq = (sr + 4) * (sr + 4) - dy * dy; if (iq <= 0) continue; hw = Rd(Math.Sqrt(iq)); R(scx - hw, y, hw * 2 + 1, 1); }
        per = Math.Max(5, Rd(sr * 0.32));
        for (y = scy - sr; y < yH; y++)              /* the sun, yellow to pink, cut into bands near the bottom that slide down */
        {
            dy = y - scy; iq = sr * sr - dy * dy; if (iq < 0) continue;
            si = y - (scy - Rd(sr * 0.2));
            if (si > 0 && ((si - (int)Math.Floor(T * 3)) % per + per) % per < 1 + (int)Math.Floor(si * 2.6 / sr)) continue;
            hw = Rd(Math.Sqrt(iq)); tm = Clamp((y - scy + sr) / (sr * 1.7));
            Col(Rd(255 + (255 - 255) * tm), Rd(222 + (64 - 222) * tm), Rd(110 + (150 - 110) * tm), a * 0.75); R(scx - hw, y, hw * 2 + 1, 1);
        }
        ra11[0] = a; ra11[1] = a * (0.75 + 0.25 * Math.Sin(T * 2)); RunsDraw(sy_mt, SYMT);
        Col(14, 6, 30, Math.Min(1, a * 1.2)); R(0, yH, W, gh + 1);                    /* the floor, the sun in it, the horizon */
        Col(255, 120, 160, a * 0.16);
        for (k = 1; k < Math.Min(gh, 14); k += 2) { hw = Rd(sr * 0.8 * (1 - k / 16.0) + Math.Sin(T * 3 + k)); R(scx - hw, yH + k, hw * 2 + 1, 1); }
        Col(255, 120, 220, a); R(0, yH, W, 1);
        q = (T * 0.9) % 1;                           /* the grid: lines across come closer and spread out ... */
        for (k = 1; k < 15; k++)
        {
            sd = k - q; if (sd < 1) continue;
            y = yH + Rd((gh + 2) / sd); if (y >= H || y <= yH + 1) continue;
            Col(255, 70, 200, a * Math.Min(0.6, 0.1 + 0.5 / sd)); R(0, y, W, 1);
        }
        Col(255, 70, 200, a * 0.32);                 /* ... and lines going away meet in the middle of the horizon */
        sp = Math.Max(6, Rd(W * 0.1)); K = (int)Math.Ceiling(W / (double)sp);
        for (k = -K; k <= K; k++)
        {
            sd = (double)(k * sp) / gh; x0 = 0; y0 = 0;
            for (y = yH + 1; y < H; y++)
            {
                xd = scx + sd * (y - yH);
                if (xd < -1 || xd > W + 1) break;
                if (sd > 1 || sd < -1) { R(sd > 0 ? xd - sd : xd, y, (int)Math.Ceiling(Math.Abs(sd)), 1); continue; }
                q0 = Rd(xd);
                if (y0 == 0 || q0 != x0) { if (y0 != 0) R(x0, y0, 1, y - y0); x0 = q0; y0 = y; }
            }
            if (y0 != 0 && sd <= 1 && sd >= -1) R(x0, y0, 1, y - y0);
        }
        if (sy_gt < 0) { sy_next -= dt * SP; if (sy_next <= 0) { sy_gt = 0; sy_gk = R11i(7) - 3; } }       /* a spark racing down one line */
        else
        {
            sy_gt += dt * SP * 0.8;
            if (sy_gt >= 1) { sy_gt = -1; sy_next = 2 + R11() * 4; }
            else for (n = 0; n < 4; n++) { q = sy_gt - n * 0.035; if (q <= 0) break; y = yH + 1 + Rd(q * q * (gh - 2)); xd = scx + (double)(sy_gk * sp) / gh * (y - yH); Col(255, 240, 250, a * (1 - n * 0.25)); R(xd - (n != 0 ? 0 : 1), y, n != 0 ? 1 : 3, 1); }
        }
        Col(12, 4, 22, Math.Min(1, a * 1.4)); SyPalm(Rd(W * 0.07), 1); SyPalm(Rd(W * 0.93), -1);
    }

    /* koi pond, seen from above: koi glide round the edge of the pond under lily pads and a lotus, their bodies swinging; now and
       then one darts or comes up to the surface (a ring of ripples), a dragonfly visits the pads; rain on the pond makes rings everywhere */
    static readonly double[][] KCOL = { C(236, 230, 218), C(240, 112, 40), C(205, 48, 32), C(34, 30, 30), C(242, 190, 70) };
    static readonly double[][] KFIN = MakeKfin();    /* mix(colour, [20, 60, 70], 0.3), rounded the way the page's rgb() rounds it */
    static double[][] MakeKfin()
    {
        var o = new double[KCOL.Length][];
        for (int i = 0; i < KCOL.Length; i++) { double[] m = Mix(KCOL[i], C(20, 60, 70), 0.3); o[i] = C(Rd(m[0]), Rd(m[1]), Rd(m[2])); }
        return o;
    }
    static readonly int[][] KPAT = { new[] { 0, 1, 1, 0, 0, 2, 0, 0, 0, 0 }, new[] { 1, 1, 0, 0, 1, 1, 1, 0, 0, 1 }, new[] { 0, 3, 0, 2, 2, 0, 3, 0, 0, 0 }, new[] { 4, 4, 4, 4, 4, 4, 4, 4, 4, 4 }, new[] { 0, 0, 2, 2, 0, 0, 0, 1, 0, 0 }, new[] { 3, 3, 1, 3, 3, 1, 3, 3, 3, 3 } };
    static readonly int[] KW = { 2, 3, 3, 3, 3, 2, 2, 2, 1, 1 };
    static readonly double[][] PADS11 = { new[] { 0.05, 0.84, 1.2 }, new[] { 0.14, 0.94, 0.9 }, new[] { 0.03, 0.62, 0.8 }, new[] { 0.24, 0.97, 0.65 }, new[] { 0.93, 0.1, 1.1 }, new[] { 0.84, 0.05, 0.8 }, new[] { 0.97, 0.27, 0.75 }, new[] { 0.91, 0.9, 1 }, new[] { 0.98, 0.72, 0.7 }, new[] { 0.4, 0.03, 0.6 } };
    sealed class Fish11 { public double s, ax, ay, w1, w2, v, dart, z, kiss; public int d; public int[] pat; public double[] px = new double[10], py = new double[10]; }
    sealed class Pad11 { public int x, y, r; public int[] rows; public double p; public bool lotus; }
    sealed class Rip11 { public bool on; public double x, y, t; }
    int koW = -1, koH = -1, ko_rI; double ko_sz, ko_rAcc, ko_flyNext; Fish11[] ko_fish = new Fish11[6]; Pad11[] ko_pads = new Pad11[10]; Rip11[] ko_rip = new Rip11[16]; Dot11[] ko_gl = new Dot11[16];
    int[] ko_peb = new int[56]; double[] ko_cs = new double[64];
    bool fly_on; double fly_x, fly_y, fly_tx, fly_ty, fly_h; int fly_hops, fly_m;
    void KoInit()
    {
        koW = W; koH = H; ko_sz = Math.Max(0.6, Math.Min(1.8, H / 100.0)); ko_rI = 0; ko_rAcc = 0;
        fly_on = false; fly_x = 0; fly_y = 0; fly_tx = 0; fly_ty = 0; fly_h = 0; fly_hops = 0; fly_m = 0; ko_flyNext = 6 + R11() * 8;
        int n, k, dy, hw, cut, nd, r; double[] p; List<int> rows;
        for (k = 0; k < 32; k++) { ko_cs[k * 2] = Math.Cos(k / 32.0 * 6.2832); ko_cs[k * 2 + 1] = Math.Sin(k / 32.0 * 6.2832); }
        for (n = 0; n < 6; n++)
        {
            Fish11 f = new Fish11();
            f.s = R11() * 6.28; f.d = n % 2 != 0 ? 1 : -1; f.ax = 0.33 + R11() * 0.11; f.ay = 0.3 + R11() * 0.1; f.w1 = R11() * 6.28; f.w2 = R11() * 6.28; f.v = 8 + R11() * 6; f.dart = 0;
            f.z = 0.8 + R11() * 0.5; f.pat = KPAT[n]; f.kiss = 3 + R11() * 9;
            ko_fish[n] = f;
        }
        for (n = 0; n < PADS11.Length; n++)
        {
            p = PADS11[n]; r = Math.Max(2, Rd(4.2 * p[2] * ko_sz)); rows = new List<int>(); nd = R11() < 0.5 ? 1 : -1;
            for (dy = -r; dy <= r; dy++)             /* a round pad with a slice cut out of one side */
            {
                hw = Rd(Math.Sqrt(r * r - dy * dy)); cut = Math.Min(hw, Rd(Math.Abs(dy) / 0.45));
                rows.Add(nd > 0 ? -hw : -cut); rows.Add(dy); rows.Add(hw + cut + 1);
            }
            Pad11 pd = new Pad11(); pd.x = Rd(p[0] * W); pd.y = Rd(p[1] * H); pd.r = r; pd.rows = rows.ToArray(); pd.p = R11() * 6.28; pd.lotus = n == 0 || n == 4 || n == 7;
            ko_pads[n] = pd;
        }
        for (k = 0; k < 16; k++) ko_rip[k] = new Rip11();
        for (k = 0; k < 16; k++) { Dot11 g = new Dot11(); g.x = R11(); g.y = R11(); g.p = R11() * 6.28; ko_gl[k] = g; }
        for (k = 0; k < 28; k++) { ko_peb[k * 2] = R11i(W); ko_peb[k * 2 + 1] = R11i(H); }
    }
    void KoRip(double x, double y) { Rip11 o = ko_rip[ko_rI]; ko_rI = (ko_rI + 1) % ko_rip.Length; o.on = true; o.x = x; o.y = y; o.t = 0; }
    void KoHop() { Pad11 p = ko_pads[R11i(ko_pads.Length)]; fly_tx = p.x + R11i(5) - 2; fly_ty = p.y - p.r - 2; fly_m = 0; }       /* the dragonfly picks a pad to hover over */
    void DrawKoi(double dt)
    {
        if (koW != W || koH != H) KoInit();
        double a = Math.Min(1, B * 2.2), sz = ko_sz, ds, rav, dx, dy, ln, wf, rr; bool wet = S.weather == "rain" || S.weather == "thunder"; int n, k, i, w, c, x, y, pts; Fish11 f; Rip11 o; Pad11 pd;
        Col(6, 34, 42, B * 0.55); Rect(0, 0, W, H);
        Col(24, 58, 60, a * 0.45); for (n = 0; n < ko_peb.Length; n += 2) R(ko_peb[n], ko_peb[n + 1], 2, 1);
        Col(150, 200, 190, a * 0.3);
        for (n = 0; n < ko_gl.Length; n++) { Dot11 g = ko_gl[n]; if (Math.Sin(T * 0.8 + g.p) > 0.6) R(g.x * W + Math.Sin(T * 0.3 + g.p) * 3, g.y * H, 2, 1); }
        for (n = 0; n < ko_fish.Length; n++)         /* where every fish is: its head on a wobbly loop round the pond, the body following the same loop */
        {
            f = ko_fish[n]; rav = (W * f.ax + H * f.ay) / 2;
            if (f.dart > 0) f.dart -= dt * SP; else if (R11() < dt * SP * 0.06) f.dart = 0.7;
            f.s += f.d * dt * SP * f.v * sz * (f.dart > 0 ? 3 : 1) / rav;
            ds = 1.25 * sz * f.z / rav;
            for (i = 0; i < 10; i++)
            {
                double si = f.s - f.d * i * ds;
                f.px[i] = W * (0.5 + f.ax * Math.Cos(si) + 0.05 * Math.Cos(2 * si + f.w1));
                f.py[i] = H * (0.5 + f.ay * Math.Sin(si) + 0.05 * Math.Sin(3 * si + f.w2));
            }
            for (i = 1; i < 10; i++)                 /* the body swings from side to side, more towards the tail */
            {
                dx = f.px[i - 1] - f.px[i]; dy = f.py[i - 1] - f.py[i]; ln = Math.Sqrt(dx * dx + dy * dy); if (ln == 0 || double.IsNaN(ln)) ln = 1;
                wf = Math.Sin(T * 6 - i * 0.7) * 0.12 * i * sz * (f.dart > 0 ? 1.6 : 1);
                f.px[i] -= dy / ln * wf; f.py[i] += dx / ln * wf;
            }
            f.kiss -= dt * SP; if (f.kiss <= 0) { f.kiss = 4 + R11() * 9; KoRip(f.px[0], f.py[0]); }
        }
        Col(2, 14, 18, a * 0.4);                     /* their shadows on the bottom */
        for (n = 0; n < ko_fish.Length; n++) { f = ko_fish[n]; for (i = 0; i < 10; i++) { w = Math.Max(1, Rd(KW[i] * sz * f.z * 0.7)); R(f.px[i] - (w >> 1) + 2, f.py[i] - (w >> 1) + 3, w, w); } }
        for (n = 0; n < ko_fish.Length; n++)
        {
            f = ko_fish[n]; c = -1;
            for (i = 9; i >= 0; i--) { w = Math.Max(1, Rd(KW[i] * sz * f.z * 0.7)); if (f.pat[i] != c) { c = f.pat[i]; Col(KCOL[c], a * 0.95); } R(f.px[i] - (w >> 1), f.py[i] - (w >> 1), w, w); }
            dx = f.px[8] - f.px[9]; dy = f.py[8] - f.py[9]; ln = Math.Sqrt(dx * dx + dy * dy); if (ln == 0 || double.IsNaN(ln)) ln = 1; dx /= ln; dy /= ln;
            double tw = Math.Sin(T * 7 + n) * 1.2, tx = f.px[9] - dx * 1.5, ty = f.py[9] - dy * 1.5;
            Col(KFIN[f.pat[9]], a * 0.75);           /* the tail fin, waving */
            R(tx - dy * (1 + tw) - dx, ty + dx * (1 + tw) - dy, 1, 1); R(tx + dy * (1 - tw) - dx, ty - dx * (1 - tw) - dy, 1, 1);
            dx = f.px[1] - f.px[3]; dy = f.py[1] - f.py[3]; ln = Math.Sqrt(dx * dx + dy * dy); if (ln == 0 || double.IsNaN(ln)) ln = 1; dx /= ln; dy /= ln; wf = Math.Max(1, Rd(3 * sz * f.z * 0.7)) * 0.5 + 0.8;
            Col(236, 230, 218, a * 0.5); R(f.px[2] - dy * wf, f.py[2] + dx * wf, 1, 1); R(f.px[2] + dy * wf, f.py[2] - dx * wf, 1, 1);      /* the side fins */
        }
        if (wet) { ko_rAcc += dt * SP * 6; while (ko_rAcc >= 1) { ko_rAcc -= 1; double rx = R11() * W; double ry = R11() * H; KoRip(rx, ry); } }
        for (n = 0; n < ko_rip.Length; n++)          /* rings of ripples, growing and fading */
        {
            o = ko_rip[n]; if (!o.on) continue;
            o.t += dt * SP; if (o.t > 1.6) { o.on = false; continue; }
            rr = 1 + o.t * 7 * sz; pts = Math.Min(32, 8 + Rd(rr * 1.6));
            Col(170, 214, 205, a * 0.5 * (1 - o.t / 1.6));
            for (k = 0; k < pts; k++) { i = ((k * 32) / pts) * 2; R(o.x + ko_cs[i] * rr, o.y + ko_cs[i + 1] * rr, 1, 1); }
        }
        for (k = 0; k < 3; k++)                      /* the lily pads, bobbing a little: the pad, a lit top edge, a dark bottom edge */
        {
            if (k == 0) Col(58, 104, 50, a); else if (k == 1) Col(104, 152, 70, a); else Col(34, 66, 36, a);
            for (n = 0; n < ko_pads.Length; n++)
            {
                pd = ko_pads[n]; y = pd.y + Rd(Math.Sin(T * 0.4 + pd.p) * 0.6);
                if (k == 0) for (i = 0; i < pd.rows.Length; i += 3) R(pd.x + pd.rows[i], y + pd.rows[i + 1], pd.rows[i + 2], 1);
                else { i = k == 1 ? 0 : pd.rows.Length - 3; R(pd.x + pd.rows[i], y + pd.rows[i + 1], pd.rows[i + 2], 1); }
            }
        }
        for (n = 0; n < ko_pads.Length; n++)         /* lotus flowers that open and close slowly */
        {
            pd = ko_pads[n]; if (!pd.lotus) continue;
            x = pd.x - (pd.r >> 2); y = pd.y - (pd.r >> 2) + Rd(Math.Sin(T * 0.4 + pd.p) * 0.6); bool open = Math.Sin(T * 0.12 + pd.p) > -0.2;
            Col(226, 140, 180, a); if (open) { R(x - 2, y - 1, 5, 3); R(x - 1, y - 2, 3, 5); } else { R(x - 1, y - 1, 3, 3); R(x, y - 2, 1, 1); }
            Col(250, 206, 224, a); if (open) { R(x - 2, y - 1, 1, 1); R(x + 2, y - 1, 1, 1); R(x, y - 2, 1, 1); } else R(x, y - 1, 1, 1);
            if (open) { Col(250, 200, 80, a); R(x, y, 1, 1); }
        }
        /* the dragonfly: darts from pad to pad, hovers, leaves */
        if (!fly_on) { ko_flyNext -= dt * SP; if (ko_flyNext <= 0) { fly_on = true; fly_hops = 3 + R11i(4); fly_x = R11() < 0.5 ? -4 : W + 4; fly_y = H * (0.1 + R11() * 0.8); KoHop(); } }
        if (fly_on)
        {
            if (fly_m == 1) { fly_h -= dt * SP; if (fly_h <= 0) { fly_hops--; if (fly_hops > 0) KoHop(); else { fly_tx = fly_x < W / 2.0 ? -8 : W + 8; fly_ty = fly_y - 10; fly_m = 2; } } }
            else
            {
                dx = fly_tx - fly_x; dy = fly_ty - fly_y; ln = Math.Sqrt(dx * dx + dy * dy); double step = 70 * sz * dt * SP;
                if (ln <= step) { fly_x = fly_tx; fly_y = fly_ty; if (fly_m == 2) { fly_on = false; ko_flyNext = 14 + R11() * 16; } else { fly_m = 1; fly_h = 0.6 + R11() * 1.4; } }
                else { fly_x += dx / ln * step; fly_y += dy / ln * step; }
            }
            if (fly_on)
            {
                x = Rd(fly_x); y = Rd(fly_y + (fly_m == 1 ? Math.Sin(T * 9) * 0.6 : 0)); k = fly_tx >= fly_x ? 1 : -1;
                Col(70, 190, 180, a); R(x - 2, y, 5, 1);
                Col(30, 80, 90, a); R(x + 2 * k, y, 1, 1);
                if (((long)Math.Floor(T * 40) & 1) != 0) { Col(210, 236, 244, a * 0.55); R(x - 1, y - 1, 3, 1); R(x - 1, y + 1, 3, 1); }
            }
        }
    }

    /* rainy window: the city out of focus behind wet glass (soft lights breathing, a traffic light, a car passing now and then),
       drops gather on the glass, grow heavy and run down in jerks, swallowing the drops in their way and leaving a trail;
       a mug steams on the sill. Much wetter while it rains */
    static readonly double[][] PNC = { C(250, 180, 80), C(240, 90, 60), C(120, 200, 210), C(250, 236, 210), C(150, 220, 130), C(210, 120, 220) };
    static readonly double[] PNGREEN = C(120, 230, 140), PNAMBER = C(250, 189, 47), PNRED = C(251, 73, 52), PNCARRED = C(250, 70, 50), PNCARWHITE = C(255, 240, 200);
    sealed class Bokeh11 { public double x, y, p, sp; public int r, c; }
    sealed class Drop11 { public bool on; public int x, y, s = 1; }
    sealed class Run11 { public bool on; public double x, y, v, stop, acc; public double[] tx = new double[10], ty = new double[10]; public int ti, tn; }
    int pnW = -1, pnH = -1, pn_fw, pn_sill, pn_dI, pn_mx, pn_tlx, pn_tly, pn_tlr; double pn_sz, pn_dAcc, pn_carNext; Bokeh11[] pn_bo = new Bokeh11[30]; Drop11[] pn_dr = new Drop11[160]; Run11[] pn_ru = new Run11[12];
    bool car_on; double car_x, car_v; int car_y, car_d, car_c;
    void PnInit()
    {
        pnW = W; pnH = H; pn_sz = Math.Max(0.6, Math.Min(1.8, H / 100.0)); pn_fw = Math.Max(3, Rd(W * 0.025)); pn_sill = Math.Max(4, Rd(H * 0.07)); pn_dI = 0; pn_dAcc = 0;
        car_on = false; car_x = 0; car_y = 0; car_d = 1; car_v = 0; car_c = 0; pn_carNext = 1.5 + R11() * 3; pn_mx = Rd(W * 0.84);
        int n; double y;
        for (n = 0; n < 30; n++)
        {
            Bokeh11 b = new Bokeh11(); y = 0.4 + Math.Pow(R11(), 0.6) * 0.5; b.x = R11() * W; b.y = y * H; b.r = Math.Max(1, Rd((1.2 + R11() * 3.8) * pn_sz * (0.5 + y * 0.7))); b.c = R11i(PNC.Length); b.p = R11() * 6.28; b.sp = 0.2 + R11() * 0.6;
            pn_bo[n] = b;
        }
        pn_tlx = Rd(W * 0.7); pn_tly = Rd(H * 0.52); pn_tlr = Math.Max(1, Rd(2.4 * pn_sz));
        for (n = 0; n < 160; n++) pn_dr[n] = new Drop11();
        for (n = 0; n < 12; n++) pn_ru[n] = new Run11();
        for (n = 0; n < 60; n++) { double dx = pn_fw + 1 + R11() * (W - 2 * pn_fw - 3); double dy = R11() * (H - pn_sill - 2); PnDrop(dx, dy); }
    }
    void PnDrop(double x, double y) { Drop11 o = pn_dr[pn_dI]; pn_dI = (pn_dI + 1) % pn_dr.Length; o.on = true; o.x = Rd(x); o.y = Rd(y); o.s = R11() < 0.3 ? 2 : 1; }
    void PnBokeh(double x, double y, int r, double[] c, double al)       /* a soft round light: two crossed blocks, brighter where they overlap */
    {
        Col(c, al); R(x - r, y - r + 1, r * 2 + 1, r * 2 - 1); R(x - r + 1, y - r, r * 2 - 1, r * 2 + 1);
        if (r > 2) R(x - (r >> 1), y - (r >> 1), (r >> 1) * 2 + 1, (r >> 1) * 2 + 1);
    }
    void DrawPane(double dt)
    {
        if (pnW != W || pnH != H) PnInit();
        double a = Math.Min(1, B * 2.2), sz = pn_sz, q, qq; bool wet = S.weather == "rain" || S.weather == "thunder"; int fw = pn_fw, gy = H - pn_sill, n, k, i, x, mw, mh, my; double[] cc; Run11 o; Drop11 dd;
        Col(12, 16, 26, B * 0.4); Rect(0, 0, W, H);
        for (n = 0; n < pn_bo.Length; n++) { Bokeh11 b = pn_bo[n]; PnBokeh(b.x, b.y, b.r, PNC[b.c], a * (0.13 + 0.07 * Math.Sin(T * b.sp + b.p))); }
        q = T % 16; PnBokeh(pn_tlx, pn_tly, pn_tlr, q < 7 ? PNGREEN : q < 9 ? PNAMBER : PNRED, a * 0.3);
        /* a car down the street: two soft headlights one way, two red tail lights the other */
        if (!car_on) { pn_carNext -= dt * SP; if (pn_carNext <= 0) { car_on = true; car_d = R11() < 0.5 ? 1 : -1; car_c = car_d > 0 ? 0 : 1; car_x = car_d > 0 ? -24 : W + 24; car_y = Rd(H * (0.8 + R11() * 0.07)); car_v = (30 + R11() * 25) * sz; } }
        else
        {
            car_x += car_d * car_v * dt * SP; if (car_x < -30 || car_x > W + 30) { car_on = false; pn_carNext = 4 + R11() * 7; }
            cc = car_c != 0 ? PNCARRED : PNCARWHITE; k = Math.Max(2, Rd(3.2 * sz)); i = Rd(7 * sz);
            Col(cc, a * 0.08); R(car_x - 14, car_y, i + 28, 1);
            PnBokeh(car_x, car_y, k, cc, a * 0.28); PnBokeh(car_x + i, car_y, k, cc, a * 0.28);
        }
        pn_dAcc += dt * SP * (wet ? 26 : 5);         /* new drops land on the glass */
        while (pn_dAcc >= 1) { pn_dAcc -= 1; double dx = fw + 1 + R11() * (W - 2 * fw - 3); double dy = R11() * (gy - 2); PnDrop(dx, dy); }
        if (R11() < dt * SP * (wet ? 1.4 : 0.4))     /* one grows heavy and starts to run */
        {
            for (k = 0; k < pn_ru.Length; k++) if (!pn_ru[k].on) break;
            dd = pn_dr[R11i(pn_dr.Length)];
            if (k < pn_ru.Length && dd.on && dd.y < gy * 0.7) { dd.on = false; o = pn_ru[k]; o.on = true; o.x = dd.x; o.y = dd.y; o.v = (12 + R11() * 22) * sz; o.stop = 0; o.acc = 0; o.tn = 0; o.ti = 0; }
        }
        for (n = 0; n < pn_ru.Length; n++)
        {
            o = pn_ru[n]; if (!o.on) continue;
            if (o.stop > 0) o.stop -= dt * SP;
            else
            {
                qq = o.v * dt * SP; o.y += qq; o.x += S.wind * 0.004 * qq; o.acc += qq;
                if (R11() < dt * SP * 1.1) o.stop = 0.1 + R11() * 0.5;
                if (R11() < dt * SP * 1.5) o.x += R11() < 0.5 ? -1 : 1;
                if (o.acc >= 2) { o.acc -= 2; o.tx[o.ti] = o.x; o.ty[o.ti] = o.y; o.ti = (o.ti + 1) % 10; if (o.tn < 10) o.tn++; if (R11() < 0.12) PnDrop(o.x, o.y - 2); }
                for (k = 0; k < pn_dr.Length; k++) { dd = pn_dr[k]; if (dd.on && Math.Abs(dd.x - o.x) <= 1 && dd.y - o.y <= 2 && dd.y - o.y >= -1) { dd.on = false; o.v += 1.5 * sz; } }
            }
            if (o.y >= gy - 1 || o.x < fw || o.x > W - fw - 2) o.on = false;
        }
        Col(170, 190, 200, a * 0.45);                /* the drops sitting on the glass, the bigger ones with a highlight */
        for (n = 0; n < pn_dr.Length; n++) { dd = pn_dr[n]; if (dd.on) R(dd.x, dd.y, dd.s, dd.s); }
        Col(240, 248, 255, a * 0.8);
        for (n = 0; n < pn_dr.Length; n++) { dd = pn_dr[n]; if (dd.on && dd.s == 2) R(dd.x, dd.y, 1, 1); }
        for (n = 0; n < pn_ru.Length; n++)           /* the running drops and their trails */
        {
            o = pn_ru[n]; if (!o.on) continue;
            for (k = 0; k < o.tn; k++) { i = (o.ti - 1 - k + 10) % 10; Col(160, 180, 192, a * 0.4 * (1 - k / 10.0)); R(o.tx[i], o.ty[i] - 1, 1, 2); }
        }
        Col(190, 206, 214, a * 0.7); for (n = 0; n < pn_ru.Length; n++) { o = pn_ru[n]; if (o.on) R(o.x, o.y - 1, 2, 3); }
        Col(250, 252, 255, a * 0.9); for (n = 0; n < pn_ru.Length; n++) { o = pn_ru[n]; if (o.on) R(o.x, o.y, 1, 1); }
        Col(200, 210, 220, a * 0.04); for (k = 1; k <= 3; k++) R(fw, gy - k * 3, W - 2 * fw, k * 3);       /* the glass fogs up a little near the sill */
        Col(20, 18, 22, Math.Min(1, a * 1.4)); R(0, 0, fw, H); R(W - fw, 0, fw, H); R(0, gy, W, H - gy + 1);        /* the window frame */
        Col(58, 52, 56, a); R(fw - 1, 0, 1, gy); R(W - fw, 0, 1, gy); R(0, gy, W, 1);
        x = pn_mx; mw = Math.Max(4, Rd(5 * sz)); mh = Math.Max(3, Rd(4 * sz)); my = gy - mh;           /* a mug on the sill, steaming */
        Col(150, 70, 60, a); R(x, my, mw, mh); R(x + mw, my + 1, 2, 1); R(x + mw + 1, my + 1, 1, Math.Max(1, mh - 2)); R(x + mw, my + mh - 2, 2, 1);
        Col(200, 120, 100, a); R(x, my, mw, 1);
        for (k = 0; k < 2; k++)
        {
            Col(220, 220, 225, a * (k != 0 ? 0.1 : 0.2));
            for (i = k * 5; i < 5 + k * 5; i++) for (int j = 0; j < 2; j++) R(x + (mw >> 1) + Math.Sin(T * 1.3 - i * 0.55 + j * 2.1) * (0.5 + i * 0.25) * sz + (j != 0 ? 1 : -1), my - 2 - i * 1.6 * sz, 1, 1);
        }
    }

    /* fireworks (an extra): rockets climb from behind the scene and burst into peonies, rings, golden willows and crackle that
       winks out; every half minute or so a quick finale of five. Bursts drift with the wind */
    static readonly double[][][] FWC = {
        new[] { C(255, 96, 96), C(255, 214, 140) }, new[] { C(110, 190, 255), C(235, 248, 255) }, new[] { C(190, 120, 255), C(255, 170, 235) }, new[] { C(130, 236, 120), C(250, 244, 170) }, new[] { C(250, 186, 80), C(255, 236, 170) } };
    sealed class Rk11 { public bool on; public double x, y, vx, vy; }
    sealed class Bu11 { public bool on; public double t, life = 1; public int c, ty, n; public float[] x = new float[40], y = new float[40], vx = new float[40], vy = new float[40], k = new float[40]; }   /* float arrays: the page keeps these in Float32Arrays */
    int fwW = -1, fwH = -1, fk_fq, fk_fc, fk_bI; double fk_next, fk_fin, fk_fl; Rk11[] fk_rk = new Rk11[6]; Bu11[] fk_bu = new Bu11[10];
    void FwInit()
    {
        fwW = W; fwH = H; fk_next = 0.4; fk_fin = 16 + R11() * 10; fk_fq = 0; fk_fl = 0; fk_fc = 0; fk_bI = 0;
        int n; for (n = 0; n < 6; n++) fk_rk[n] = new Rk11();
        for (n = 0; n < 10; n++) fk_bu[n] = new Bu11();
    }
    void FwBurst(double x, double y)
    {
        Bu11 b = fk_bu[fk_bI]; int ty = R11i(4), n = ty == 1 ? 28 : ty == 2 ? 30 : 36, j; double s0 = H * (0.2 + R11() * 0.1), an, sp;
        fk_bI = (fk_bI + 1) % fk_bu.Length;
        b.on = true; b.t = 0; b.ty = ty; b.n = n; b.c = ty == 2 ? 4 : R11i(4); b.life = ty == 2 ? 2.8 + R11() * 0.6 : 1.5 + R11() * 0.5;
        for (j = 0; j < n; j++)
        {
            an = j / (double)n * 6.2832 + R11() * 0.2; sp = ty == 1 ? s0 : s0 * (0.4 + R11() * 0.6);
            b.x[j] = (float)x; b.y[j] = (float)y; b.vx[j] = (float)(Math.Cos(an) * sp); b.vy[j] = (float)(Math.Sin(an) * sp); b.k[j] = (float)(0.7 + R11() * 0.3);
        }
        fk_fl = 1; fk_fc = b.c;
    }
    void DrawFireworks(double dt)
    {
        if (fwW != W || fwH != H) FwInit();
        double a = Math.Min(1, B * 2.4), G = H * 0.5, al, f, h, drg, m; int k, i; Rk11 r; Bu11 b; double[][] c;
        fk_next -= dt * SP; fk_fin -= dt * SP;
        if (fk_fin <= 0) { fk_fin = 25 + R11() * 15; fk_fq = 5; fk_next = 0; }
        if (fk_next <= 0)
        {
            fk_next = fk_fq > 0 ? 0.18 + R11() * 0.2 : 1.1 + R11() * 2.6; if (fk_fq > 0) fk_fq--;
            for (k = 0; k < fk_rk.Length; k++) if (!fk_rk[k].on) break;
            if (k < fk_rk.Length) { r = fk_rk[k]; r.on = true; r.x = W * (0.1 + R11() * 0.8); r.y = H + 2; h = H + 2 - H * (0.08 + R11() * 0.3); r.vy = -Math.Sqrt(2 * G * h); r.vx = (R11() - 0.5) * H * 0.06; }
        }
        for (k = 0; k < fk_rk.Length; k++)           /* rockets: a bright head and a short golden trail, slowing as they climb */
        {
            r = fk_rk[k]; if (!r.on) continue;
            r.vy += G * dt * SP; r.x += (r.vx + S.wind * 0.1) * dt * SP; r.y += r.vy * dt * SP;
            if (r.vy >= -H * 0.03) { r.on = false; FwBurst(r.x, r.y); continue; }
            Col(250, 200, 120, a * 0.5); for (i = 1; i < 4; i++) R(r.x - r.vx * 0.012 * i, r.y - r.vy * 0.025 * i, 1, 1);
            Col(255, 244, 214, a * 0.9); R(r.x, r.y, 1, 1);
        }
        for (k = 0; k < fk_bu.Length; k++)
        {
            b = fk_bu[k]; if (!b.on) continue;
            b.t += dt * SP; f = b.t / b.life; if (f >= 1) { b.on = false; continue; }
            drg = Math.Max(0, 1 - (b.ty == 2 ? 2.4 : 1.7) * dt * SP); h = G * (b.ty == 2 ? 0.16 : 0.26) * dt * SP;
            c = FWC[b.c]; al = a * Math.Pow(1 - f, 0.6);
            if (b.ty == 3 && f > 0.5) Col(255, 250, 235, al);
            else { m = Math.Min(1, f * 3); Col(Rd(c[1][0] + (c[0][0] - c[1][0]) * m), Rd(c[1][1] + (c[0][1] - c[1][1]) * m), Rd(c[1][2] + (c[0][2] - c[1][2]) * m), al); }
            for (i = 0; i < b.n; i++)
            {
                b.vx[i] = (float)(b.vx[i] * drg); b.vy[i] = (float)(b.vy[i] * drg + h); b.x[i] = (float)(b.x[i] + (b.vx[i] + S.wind * 0.15) * dt * SP); b.y[i] = (float)(b.y[i] + b.vy[i] * dt * SP);
                if (f > b.k[i]) continue;
                if (b.ty == 3 && f > 0.5 && (i * 7 + (int)Math.Floor(b.t * 18)) % 3 != 0) continue;           /* crackle: they wink on and off at the end */
                R(b.x[i], b.y[i], 1, 1);
            }
            if (b.ty == 2 || f < 0.25)               /* willow trails, and a short tail on every star while the burst is fresh */
            {
                Col(c[0], al * 0.45);
                for (i = 0; i < b.n; i++) if (f <= b.k[i]) { R(b.x[i] - b.vx[i] * 0.05, b.y[i] - b.vy[i] * 0.05, 1, 1); if (b.ty == 2) R(b.x[i] - b.vx[i] * 0.1, b.y[i] - b.vy[i] * 0.1 - 1, 1, 1); }
            }
        }
        if (fk_fl > 0) { Col(FWC[fk_fc][0], a * 0.035 * fk_fl); R(0, 0, W, H); fk_fl -= dt * SP * 5; }        /* the sky lights up for a moment */
    }

    /* ---------- one frame ---------- */

    public void Draw(double dt, double time)
    {
        B = S.bright / 100; SP = S.speed / 100; A = Math.Min(1, B * 1.8); T += dt * SP;
        float r0 = (float)BgR, g0 = (float)BgG, b0 = (float)BgB;
        for (int i = 0; i < buf.Length; i += 4) { buf[i] = r0; buf[i + 1] = g0; buf[i + 2] = b0; buf[i + 3] = 0; }
        tintOn = false;
        if (S.tintScene || S.tintWeather || S.tintExtras) SetHue(Rd(S.rainbow ? S.tintHue + time * 360 / Math.Max(1, S.rainbowSpeed) : S.tintHue) % 360);
        if (S.sky != "off") DrawSky(dt, time);
        tintOn = S.tintExtras;
        if (S.aurora) DrawAurora();
        if (S.shoot) DrawShoot(dt);
        if (S.birds) DrawBirds(dt);
        if (S.fireworks) DrawFireworks(dt);
        tintOn = S.tintScene;
        switch (S.scene)
        {
            case "campfire": DrawCampfire(dt); break;
            case "ocean": DrawOcean(); break;
            case "city": DrawCity(dt); break;
            case "waterfall": DrawWaterfall(dt); break;
            case "aquarium": DrawAquarium(dt); break;
            case "lanterns": DrawLanterns(dt); break;
            case "starfield": DrawStarfield(dt); break;
            case "code": DrawCode(dt); break;
            case "lava": DrawLava(); break;
            case "lighthouse": DrawLighthouse(dt); break;
            case "peaks": DrawPeaks(dt); break;
            case "jelly": DrawJelly(dt); break;
            case "volcano": DrawVolcano(dt); break;
            case "neon": DrawNeon(dt); break;
            case "train": DrawTrain(dt); break;
            case "balloons": DrawBalloons(dt); break;
            case "dunes": DrawDunes(dt); break;
            case "synth": DrawSynth(dt); break;
            case "koi": DrawKoi(dt); break;
            case "pane": DrawPane(dt); break;
        }
        tintOn = S.tintWeather;
        if (S.weather == "fire") DrawFire(dt);
        else { fireWarm = false; if (S.weather != "off") DrawFall(dt); }
        if (S.weather == "thunder") DrawLightning(dt);
        tintOn = S.tintExtras;
        if (S.fog) DrawFog();
        if (S.fireflies) DrawFlies();
        tintOn = false;
        if (ent != null) EntStep(dt);                           /* a look that has just changed comes in over the old one (Ent.cs) */

        /* Output is see-through wherever no effect drew (so the wallpaper still shows through the terminal).
           Where an effect drew, the terminal covers it with its own background, so the colour is pushed further
           from that background to make up for it. Stored premultiplied: colour x cover. */
        float k = (float)Boost;
        if (Soft) { OutSoft(r0, g0, b0, k); return; }
        for (int i = 0, o = 0; o < Out.Length; i += 4, o++)
        {
            float cov = buf[i + 3];
            if (cov <= 0.002f) { Out[o] = 0; continue; }
            float top = 255 * cov;
            float r = r0 * cov + (buf[i] - r0) * k, g = g0 * cov + (buf[i + 1] - g0) * k, b = b0 * cov + (buf[i + 2] - b0) * k;
            int ri = r < 0 ? 0 : r > top ? (int)top : (int)r, gi = g < 0 ? 0 : g > top ? (int)top : (int)g, bi = b < 0 ? 0 : b > top ? (int)top : (int)b;
            Out[o] = (int)top << 24 | ri << 16 | gi << 8 | bi;
        }
    }

    /* ---------- the same last step, behind a File Explorer window ----------
       Explorer is faded as a whole and stays 78-85% solid, so far less of the backdrop gets through than through a terminal, and most colours would
       need more push than there is room for. Cutting red, green and blue off one by one (as above) then turns a bright shape grey and flat.
       Here the three are scaled together, so a shape keeps its colour, and the push is eased off along a curve, so it keeps its shading.
       A colour can only be pushed as far as its cover goes, so a faint shape with a strong colour also covers more of what is behind it. */

    const int RollN = 2048;
    float[] roll; double rollK = -1;

    /* roll[i] = the share of its distance from the background a colour keeps, when it asks for i / (RollN - 1) x k "rooms"
       (one room = the furthest from the background the faded window can show). Up to half a room nothing changes; from there the distances are squeezed
       along a log curve that starts at the same slope and puts the brightest colour there can be (k rooms) exactly on the edge of the room. */
    void MakeRoll(double k)
    {
        rollK = k; roll = new float[RollN];
        const double a = 0.5; double c = 0;
        if (k > 1.001)
        {
            double want = (k - a) / (1 - a), lo = 1e-6, hi = 1e6;                      /* c / ln(1 + c) = want: the slope of the curve where it takes over */
            for (int i = 0; i < 80; i++) { c = Math.Sqrt(lo * hi); if (c / Math.Log(1 + c) < want) lo = c; else hi = c; }
        }
        for (int i = 0; i < RollN; i++)
        {
            double x = i * k / (RollN - 1);
            if (x <= a || c <= 0) { roll[i] = 1; continue; }
            double t = Math.Min(1, (x - a) / (k - a));
            roll[i] = (float)((a + (1 - a) * Math.Log(1 + c * t) / Math.Log(1 + c)) / x);
        }
    }

    void OutSoft(float r0, float g0, float b0, float k)
    {
        if (roll == null || rollK != Boost) MakeRoll(Boost);
        float hi = Math.Max(r0, Math.Max(g0, b0)), lo = Math.Min(r0, Math.Min(g0, b0));
        bool up = 255 - hi >= lo;                                                      /* a dark window: shapes stand out by being lighter. A light one: by being darker */
        float lim = Math.Max(0.01f, (up ? 255 - hi : lo) / k);                         /* one room, as a distance in the picture */
        float ix = (RollN - 1) / (lim * k);
        for (int i = 0, o = 0; o < Out.Length; i += 4, o++)
        {
            float cov = buf[i + 3];
            if (cov <= 0.002f) { Out[o] = 0; continue; }
            if (cov > 1) cov = 1;
            float dr = buf[i] - r0, dg = buf[i + 1] - g0, db = buf[i + 2] - b0;
            float far = up ? Math.Max(dr, Math.Max(dg, db)) : -Math.Min(dr, Math.Min(dg, db));
            if (far > 0)
            {
                int t = (int)(far * ix + 0.5f); float f = roll[t < RollN ? t : RollN - 1];
                dr *= f; dg *= f; db *= f;
                float need = far * f / lim;                                            /* the cover this colour needs to fit */
                if (need > cov) cov = need < 1 ? need : 1;
            }
            float top = 255 * cov;
            float r = r0 * cov + dr * k, g = g0 * cov + dg * k, b = b0 * cov + db * k;
            int ri = r < 0 ? 0 : r > top ? (int)top : (int)r, gi = g < 0 ? 0 : g > top ? (int)top : (int)g, bi = b < 0 ? 0 : b > top ? (int)top : (int)b;
            Out[o] = (int)top << 24 | ri << 16 | gi << 8 | bi;
        }
    }
}
