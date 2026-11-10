// Terminal Weather effects. A straight port of the canvas code in preview/terminal-weather.html (pixel style only),
// drawn into a small "art pixel" buffer. Sizes below are in art pixels unless noted.
using System;
using System.Collections.Generic;

public sealed class Settings
{
    public string weather = "off", scene = "none", sky = "off";
    public bool fog, fireflies, aurora, shoot;
    public double amount = 220, speed = 100, bright = 35, wind = 15;
    public bool clockReal = true;
    public double hour = 12;
    public int fps = 30;
    public bool tintScene, tintWeather, tintExtras, rainbow;     /* recolouring: which layers, and whether the colour cycles */
    public double tintHue = 200, rainbowSpeed = 30;              /* hue 0-359; seconds for one full loop of colours */

    public bool Animated { get { return weather != "off" || scene != "none" || sky != "off" || fog || fireflies || aurora || shoot; } }
}

public sealed class Fx
{
    public Settings S = new Settings();
    public int W = 1, H = 1;
    public int[] Out = new int[1];                 // BGRA premultiplied, what the backdrop window shows
    public double BgR = 69, BgG = 51, BgB = 31;    // the terminal's own background colour
    public double Boost = 3.33;                    // makes up for the terminal covering the backdrop (1 / see-through share)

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
        }
        tintOn = S.tintWeather;
        if (S.weather == "fire") DrawFire(dt);
        else { fireWarm = false; if (S.weather != "off") DrawFall(dt); }
        if (S.weather == "thunder") DrawLightning(dt);
        tintOn = S.tintExtras;
        if (S.fog) DrawFog();
        if (S.fireflies) DrawFlies();
        tintOn = false;

        /* Output is see-through wherever no effect drew (so the wallpaper still shows through the terminal).
           Where an effect drew, the terminal covers it with its own background, so the colour is pushed further
           from that background to make up for it. Stored premultiplied: colour x cover. */
        float k = (float)Boost;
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
}
