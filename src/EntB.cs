// Terminal Themes entrances, part B: sand, bars, ripple, trails, melt, gust, shower, smoulder, tube, veil. Ported from assets/picker.html (afterDraw). See Ent.cs for the tools.
using System;
using System.Collections.Generic;

public sealed partial class Fx
{
    partial void RegB()
    {
        byScene["dunes"] = new Ent(1600, SandInit, SandDraw);
        byScene["synth"] = new Ent(1400, delegate { }, BarsDraw);
        byScene["koi"] = new Ent(1700, RippleInit, RippleDraw);
        byScene["pane"] = new Ent(1800, TrailsInit, TrailsDraw);
        byWeather["rain"] = new Ent(1500, MeltInit, MeltDraw);
        byWeather["leaves"] = new Ent(1600, GustInit, GustDraw);
        byWeather["petals"] = new Ent(1700, ShowerInit, ShowerDraw);
        byWeather["fire"] = new Ent(1500, SmoulderInit, SmoulderDraw);
        byWeather["off"] = new Ent(1100, delegate { }, TubeDraw);
        entVeil = new Ent(1600, VeilInit, VeilDraw);
    }

    /* ---------- Dunes: the wind blows the old look away as sand, from the left, grain by grain ---------- */

    void SandInit()
    {
        int aw = W, ah = H, x, y, i; double s = ERnd() * 50, m = 0, v; float[] F = eF, F2 = eF2;
        for (y = 0, i = 0; y < ah; y++) for (x = 0; x < aw; x++, i++)
        {
            v = x / (double)aw * 0.6 + Vn(x / 30.0, y / 3.5, s) * 0.3 + Vn(x / 6.0, y / 1.5, s + 4) * 0.1; F[i] = (float)v; if (v > m) m = v;
            F2[i] = (float)EHash(i * 1.618 + s);                     /* F2: each grain's own number */
        }
        for (i = 0; i < F.Length; i++) F[i] /= (float)m;             /* F: when the wind gets here */
    }
    void SandDraw(double p, double dt, double t)
    {
        int aw = W, ah = H, n = aw * ah, i, j; double f = 1.2 * p - 0.1, k = aw / 190.0, d, q, h2; float[] M = eM, G = eG, F = eF, F2 = eF2; Ep o;
        for (i = 0, j = 0; i < n; i++, j += 4)
        {
            d = F[i] - f;
            if (d > 0.09) { M[i] = 255; G[j + 3] = 0; continue; }
            h2 = F2[i] * 7.31 % 1;
            if (d > 0)                                               /* thinning: more and more grains are gone */
            {
                q = d / 0.09; M[i] = F2[i] < 0.12 + 0.88 * q ? 255 : 0;
                if (h2 < 0.34 * (1 - q)) { G[j] = h2 < 0.12 ? 244 : 214; G[j + 1] = h2 < 0.12 ? 214 : 170; G[j + 2] = h2 < 0.12 ? 150 : 100; G[j + 3] = 235; } else G[j + 3] = 0;
                if (q < 0.5 && ERnd() < 0.0016) eParts.Add(new Ep { x = i % aw, y = i / aw, vx = (80 + ERnd() * 110) * k, vy = -10 + ERnd() * 26, l = 0.25 + ERnd() * 0.3 });
            }
            else
            {
                M[i] = 0;
                if (d > -0.05 && h2 < 0.22 * (1 + d / 0.05)) { G[j] = 226; G[j + 1] = 188; G[j + 2] = 120; G[j + 3] = 215; } else G[j + 3] = 0;
            }
        }
        Lay();
        for (i = eParts.Count - 1; i >= 0; i--)                      /* grains on the wind */
        {
            o = eParts[i]; o.l -= dt; if (o.l <= 0) { eParts.RemoveAt(i); continue; }
            o.x += o.vx * dt; o.y += o.vy * dt;
            Ink(236, 200, 132, Math.Min(1, o.l * 4)); Rect(Rd(o.x), Rd(o.y), 2, 1);
        }
    }

    /* ---------- Synth sunset: a line is drawn across each stripe, the lowest first, and the stripe opens from it, pink above and blue below ---------- */

    void BarsDraw(double p, double dt, double t)
    {
        int aw = W, ah = H, nb = Math.Max(6, Rd(ah / 13.0)), k, y0, y1, c, a, b, w; double q, o;
        for (k = 0; k < nb; k++)
        {
            y0 = Rd(k * ah / (double)nb); y1 = Rd((k + 1) * ah / (double)nb); c = (y0 + y1) >> 1; q = (p - 0.08 - 0.5 * (1 - k / (double)(nb - 1))) / 0.38;
            if (q <= 0)
            {
                OldAt(0, y0, aw, y1 - y0);
                if (q > -0.2) { w = Rd(aw * (1 + q / 0.2)); Ink(255, 60, 170, 1); Rect(0, c, w, 1); Ink(255, 236, 250, 1); Rect(Math.Max(0, w - 3), c, Math.Min(3, w), 1); }
                continue;
            }
            if (q >= 1) continue;
            o = Ease(q) * (y1 - y0) / 2; a = Math.Max(y0, Rd(c - o)); b = Math.Min(y1, Rd(c + o) + 1);
            OldAt(0, y0, aw, a - y0); OldAt(0, b, aw, y1 - b);
            Glare(255, 60, 170, 0.16 * (1 - q), 0, a, aw, b - a);
            Ink(255, 60, 170, 1); Rect(0, a, aw, 1); if (b - a > 1) { Ink(60, 220, 255, 1); Rect(0, b - 1, aw, 1); }
        }
    }

    /* ---------- Koi pond: something stirs the water. The old look wobbles apart like a reflection, a koi glides through, and the water settles on the new look ---------- */

    void RippleInit() { eBits.Add(new[] { H * (0.3 + ERnd() * 0.4), ERnd() * 6.3 }); }
    void RippleDraw(double p, double dt, double t)
    {
        int aw = W, ah = H, y, dx, fx, fy, wag; double A = 5 * Math.Sin(p * Math.PI), ao = 1 - Ease((p - 0.25) / 0.45), v, q; int m = (int)Math.Ceiling(A * 1.5); double[] bt = eBits[0];
        KeepNew();                                                   /* the new look, kept */
        Clear(0, 0, aw, ah);
        for (y = 0; y < ah; y += 2)                                  /* two rows at a time, each pushed sideways by the ripples; the old look fades into the new */
        {
            v = Math.Sin(y * 0.21 + t * 0.011) + 0.5 * Math.Sin(y * 0.09 - t * 0.007); dx = Rd(A * v);
            if (ao < 1) Blit(eNew, 0, y, aw, 2, Rd(dx * 0.6) - m, y, aw + 2 * m, 2, 1 - ao, 1);
            if (ao > 0) Blit(eOld, 0, y, aw, 2, -dx - m, y, aw + 2 * m, 2, ao, 2);
            if (v > 1.1) { Ink(210, 244, 255, 0.012 * A); Rect(0, y, aw, 2); }                                                  /* light on the crests */
        }
        q = (p - 0.1) / 0.8;
        if (q > 0 && q < 1)                                          /* the koi, right to left */
        {
            fx = Rd(aw + 8 - q * (aw + 30)); fy = Rd(bt[0] + Math.Sin(q * 7 + bt[1]) * 5); wag = Math.Sin(t * 0.02) > 0 ? 1 : 0;
            Ink(10, 30, 40, 0.25); Rect(fx + 1, fy + 3, 10, 2);
            Ink(240, 120, 40, 1); Rect(fx, fy - 1, 10, 3); Rect(fx + 1, fy - 2, 7, 5); Rect(fx + 10, fy - 1 + wag, 2, 2); Rect(fx + 12, fy - 2 + wag, 2, 4);
            Ink(250, 244, 230, 1); Rect(fx + 3, fy - 2, 2, 2); Rect(fx + 6, fy, 3, 2); Rect(fx + 13, fy - 2 + wag, 1, 1);
            Ink(20, 20, 30, 1); Rect(fx + 1, fy - 1, 1, 1);
        }
    }

    /* ---------- Rainy window: the glass mists over, drops run down it and leave clear trails, and then the rest of the mist goes ---------- */

    sealed class TrailsDrop { public double s, d; public int hw; public int[] xs; }      /* a drop: when it starts, how long it runs, half its width, where it is on each row */
    readonly List<TrailsDrop> trailsDrops = new List<TrailsDrop>();
    void TrailsInit()
    {
        int aw = W, ah = H, n, x0, y, i, k, xx, hw; double s = ERnd() * 50, x, T; float[] F = eF; TrailsDrop b;
        n = Math.Max(14, Rd(aw / 7.0));
        for (y = 0, i = 0; y < ah; y++) for (x0 = 0; x0 < aw; x0++, i++) F[i] = (float)(0.8 + 0.17 * Vn(x0 / 9.0, y / 9.0, s));      /* F: when this pixel clears. What no drop crosses clears last */
        trailsDrops.Clear();
        for (k = 0; k < n; k++)
        {
            b = new TrailsDrop { s = 0.04 + 0.5 * (k + ERnd()) / n, d = 0.2 + ERnd() * 0.16, hw = 1 + (int)Math.Floor(ERnd() * 3), xs = new int[ah] }; x = ERnd() * aw;
            for (y = 0; y < ah; y++)
            {
                if (y % 5 == 0) x += Math.Floor(ERnd() * 3 - 1) * (ERnd() < 0.3 ? 2 : 1);
                b.xs[y] = Rd(x); T = b.s + b.d * Math.Pow(y / (double)ah, 0.8); hw = b.hw;
                for (xx = -hw; xx <= hw; xx++) { x0 = Rd(x) + xx; i = y * aw + x0; if (x0 >= 0 && x0 < aw && T + Math.Abs(xx) * 0.006 < F[i]) F[i] = (float)(T + Math.Abs(xx) * 0.006); }
            }
            trailsDrops.Add(b);
        }
    }
    void TrailsDraw(double p, double dt, double t)
    {
        int aw = W, ah = H, n = aw * ah, i, j, k, x, y; double fog = 84 * Clamp(p / 0.12), d, a, q; float[] M = eM, G = eG, F = eF; TrailsDrop b;
        for (i = 0, j = 0; i < n; i++, j += 4)
        {
            d = F[i] - p;
            if (d > 0) { a = F[i] >= 0.8 ? Clamp(d / 0.05) : 1; M[i] = (float)(255 * a); G[j] = 206; G[j + 1] = 218; G[j + 2] = 230; G[j + 3] = (float)(fog * a); continue; }      /* misted; the last of it thins out softly */
            M[i] = 0;
            if (d > -0.03 && F[i] < 0.8) { G[j] = 232; G[j + 1] = 246; G[j + 2] = 255; G[j + 3] = (float)(170 * (1 + d / 0.03)); } else G[j + 3] = 0;                          /* a trail is still wet just behind its drop */
        }
        Lay();
        for (k = 0; k < trailsDrops.Count; k++)                      /* the drops */
        {
            b = trailsDrops[k]; q = (p - b.s) / b.d; if (q <= 0 || q >= 1 || b.xs.Length != ah) continue;
            y = Math.Min(ah - 1, Rd(ah * Math.Pow(q, 1.25))); x = b.xs[y];
            Ink(200, 226, 244, 0.9); Rect(x - b.hw, y - 1, b.hw * 2 + 1, 3); Ink(244, 252, 255, 1); Rect(x - b.hw, y - 1, 1, 1); Rect(x - b.hw + 1, y + 2, Math.Max(1, b.hw * 2 - 1), 1);
        }
    }

    /* ---------- Rain: the old look runs down the glass like wet paint, strip by strip ---------- */

    double[] meltGo = new double[0];                                 /* each strip: when it lets go */
    void MeltInit()
    {
        int n = (int)Math.Ceiling(W / 2.0), k; double v = ERnd() * 0.3;
        meltGo = new double[n];
        for (k = 0; k < n; k++) { v = Math.Max(0, Math.Min(0.34, v + (ERnd() - 0.5) * 0.11)); meltGo[k] = v; }
    }
    void MeltDraw(double p, double dt, double t)
    {
        int aw = W, ah = H, k, x, off; double q;
        for (k = 0; k < meltGo.Length; k++)
        {
            x = k * 2; q = (p - meltGo[k]) / 0.62;
            if (q <= 0) { OldAt(x, 0, 2, ah); continue; }
            off = Rd((ah + 8) * q * q); if (off >= ah) continue;
            Blit(eOld, x, 0, 2, ah - off, x, off, 2, ah - off, 1, 0);
            Ink(190, 226, 255, 0.85); Rect(x, off - 1, 2, 2); Ink(150, 200, 240, 0.3); Rect(x, off - 7, 1, 6);       /* a drop rides the top of each strip */
        }
    }

    /* ---------- Leaves: a gust from the right strips the old look away. Leaves cling along the edge, then let go and tumble off ---------- */

    static readonly int[][] ELEAF = { new[] { 214, 93, 14 }, new[] { 250, 189, 47 }, new[] { 204, 36, 29 }, new[] { 152, 151, 26 } };
    void GustInit()
    {
        int aw = W, ah = H, x, y, i; double s = ERnd() * 50, m = 0, v, b; float[] F = eF, F2 = eF2;
        for (y = 0, i = 0; y < ah; y++) for (x = 0; x < aw; x++, i++)
        {
            v = (aw - x) / (double)aw * 0.5 + y / (double)ah * 0.2 + Vn(x / 8.0, y / 8.0, s) * 0.22 + Vn(x / 3.0, y / 3.0, s + 7) * 0.06; F[i] = (float)v; if (v > m) m = v;
            b = (x / 3) * 7.13 + Math.Floor((y + ((x / 3) & 1)) / 2.0) * 3.31 + s; F2[i] = (float)(Math.Floor(EHash(b * 1.7) * 4) + EHash(b) * 0.999);      /* F2: a leaf-sized patch: its colour (the whole part) and its own number */
        }
        for (i = 0; i < F.Length; i++) F[i] /= (float)m;
    }
    void GustDraw(double p, double dt, double t)
    {
        int aw = W, ah = H, n = aw * ah, i, j, c; double f = 1.2 * p - 0.1, k = aw / 190.0, d, v; float[] M = eM, G = eG, F = eF, F2 = eF2; Ep o; int[] lc;
        for (i = 0, j = 0; i < n; i++, j += 4)
        {
            d = F[i] - f;
            if (d > 0.08 || d < -0.05) { M[i] = d > 0 ? 255 : 0; G[j + 3] = 0; continue; }
            c = (int)F2[i]; v = F2[i] - c; if (c < 0) c = 0; else if (c > 3) c = 3; M[i] = d > 0 ? 255 : 0;
            if (v < (d > 0 ? 0.6 * (1 - d / 0.08) : 0.34 * (1 + d / 0.05))) { lc = ELEAF[c]; G[j] = lc[0]; G[j + 1] = lc[1]; G[j + 2] = lc[2]; G[j + 3] = 240; } else G[j + 3] = 0;
            if (d < 0 && d > -0.006 && ERnd() < 0.02) eParts.Add(new Ep { x = i % aw, y = i / aw, vx = -(50 + ERnd() * 90) * k, vy = 8 + ERnd() * 50, l = 0.4 + ERnd() * 0.5, n = c, ph = ERnd() * 6.3 });
        }
        Lay();
        for (i = eParts.Count - 1; i >= 0; i--)                      /* leaves in the air, turning over as they go */
        {
            o = eParts[i]; o.l -= dt; if (o.l <= 0) { eParts.RemoveAt(i); continue; }
            o.x += o.vx * dt; o.y += (o.vy + Math.Sin(o.l * 14 + o.ph) * 30) * dt;
            Ink(ELEAF[o.n], Math.Min(1, o.l * 3));
            if (Math.Sin(o.l * 22 + o.ph) > 0) Rect(Rd(o.x), Rd(o.y), 3, 2); else Rect(Rd(o.x), Rd(o.y), 2, 3);
        }
    }

    /* ---------- Cherry petals: a shower of petals comes down, and under it the old look fades softly into the new, from the top ---------- */

    static readonly int[][] EPETAL = { new[] { 255, 183, 197 }, new[] { 255, 214, 224 }, new[] { 244, 143, 177 } };
    void ShowerInit()
    {
        int aw = W, ah = H, n = Rd(aw * 1.3), x, y, i, k; double s = ERnd() * 50, m = 0, v, y0; float[] F = eF;
        for (y = 0, i = 0; y < ah; y++) for (x = 0; x < aw; x++, i++) { v = y / (double)ah * 0.8 + Vn(x / 14.0, y / 14.0, s) * 0.2; F[i] = (float)v; if (v > m) m = v; }
        for (i = 0; i < F.Length; i++) F[i] /= (float)m;
        for (k = 0; k < n; k++) { y0 = -2 - ERnd() * ah * 1.1; eParts.Add(new Ep { x = ERnd() * aw * 1.3, y = y0, v = (ah + 4 - y0) / (0.72 + 0.26 * ERnd()), ph = ERnd() * 6.3, n = k % 3 }); }      /* every petal is past the bottom before the end */
    }
    void ShowerDraw(double p, double dt, double t)
    {
        int aw = W, ah = H, n = aw * ah, i, j, x, y; double f = 1.62 * p - 0.31, a; float[] M = eM, G = eG, F = eF; Ep b;
        for (i = 0, j = 0; i < n; i++, j += 4)
        {
            a = (F[i] - f) / 0.3; a = a < 0 ? 0 : a > 1 ? 1 : a; M[i] = (float)(255 * a);
            if (a > 0 && a < 1) { G[j] = 255; G[j + 1] = 196; G[j + 2] = 214; G[j + 3] = (float)(30 * Math.Sin(a * 3.1416)); } else G[j + 3] = 0;       /* a pink haze where the two looks meet */
        }
        Lay();
        for (i = 0; i < eParts.Count; i++)
        {
            b = eParts[i]; y = Rd(b.y + b.v * p); if (y < -2 || y >= ah) continue;
            x = Rd(b.x - p * aw * 0.3 + Math.Sin(t * 0.005 + b.ph) * 3); Ink(EPETAL[b.n], 0.92);
            if (Math.Sin(t * 0.011 + b.ph * 3) > 0) Rect(x, y, 3, 1); else Rect(x, y, 2, 2);
        }
    }

    /* ---------- Fire: the old look glows hot and burns through in holes, like film in a projector. Embers on every edge, sparks going up ---------- */

    void SmoulderInit()
    {
        int aw = W, ah = H, x, y, i; double s = ERnd() * 50, lo = 9, hi = 0, v; float[] F = eF;
        for (y = 0, i = 0; y < ah; y++) for (x = 0; x < aw; x++, i++) { v = Vn(x / 15.0, y / 15.0, s) * 0.6 + Vn(x / 6.0, y / 6.0, s + 3) * 0.3 + Vn(x / 2.5, y / 2.5, s + 7) * 0.1; F[i] = (float)v; if (v > hi) hi = v; if (v < lo) lo = v; }
        for (i = 0; i < F.Length; i++) F[i] = (float)((F[i] - lo) / (hi - lo));                 /* F: when this pixel burns through */
    }
    void SmoulderDraw(double p, double dt, double t)
    {
        int aw = W, ah = H, n = aw * ah, i, j; double f = 1.2 * p - 0.09, heat = 70 * Clamp(p / 0.3), d, a; float[] M = eM, G = eG, F = eF;
        for (i = 0, j = 0; i < n; i++, j += 4)
        {
            d = F[i] - f; M[i] = d > 0 ? 255 : 0;
            if (d > 0.07) { G[j] = 255; G[j + 1] = 70; G[j + 2] = 20; G[j + 3] = (float)heat; }                                                        /* still whole, but hot */
            else if (d > 0.012) { a = (d - 0.012) / 0.058; G[j] = (float)(20 + 235 * a); G[j + 1] = (float)(9 + 61 * a); G[j + 2] = (float)(5 + 15 * a); G[j + 3] = (float)(235 - (235 - heat) * a); }   /* charring */
            else if (d > -0.012)
            {
                G[j] = 255; G[j + 1] = 222; G[j + 2] = 120; G[j + 3] = 255;
                if (ERnd() < 0.004) eParts.Add(new Ep { x = i % aw, y = i / aw, vx = (ERnd() - 0.5) * 12, vy = -(0.2 + ERnd() * 0.5) * ah, l = 0.3 + ERnd() * 0.5 });
            }
            else if (d > -0.09) { a = 1 - (-d - 0.012) / 0.078; G[j] = 250; G[j + 1] = (float)(90 + 90 * a); G[j + 2] = 30; G[j + 3] = (float)(210 * a * a * (0.7 + 0.3 * ERnd())); }
            else G[j + 3] = 0;
        }
        Lay(); Sparks(dt, 255, 196, 84);
    }

    /* ---------- Off: the picture is switched off like an old television. It folds to a bright line, the line to a dot, the dot fades ---------- */

    void TubeDraw(double p, double dt, double t)
    {
        int aw = W, ah = H, hh, y, mx0 = aw >> 1, my0 = ah >> 1, w; double e = Ease(p / 0.42), q;
        hh = Math.Max(1, Rd(ah * (1 - e))); y = (ah - hh) >> 1;
        if (p < 0.42)
        {
            Blit(eOld, 0, 0, aw, ah, 0, y, aw, hh, 1, 0);
            Ink(236, 246, 255, 0.92 * e * e); Rect(0, y, aw, hh);
            if (hh < 8) { Ink(236, 246, 255, 0.22); Rect(0, y - 2, aw, hh + 4); }
        }
        else if (p < 0.64)
        {
            q = Ease((p - 0.42) / 0.22); w = Math.Max(2, Rd(aw * (1 - q)));
            Ink(236, 246, 255, 0.28); Rect(mx0 - (w >> 1) - 2, my0 - 1, w + 4, 3); Ink(255, 255, 255, 1); Rect(mx0 - (w >> 1), my0, w, 1);
        }
        else
        {
            q = 1 - (p - 0.64) / 0.36;
            Ink(236, 246, 255, 0.3 * q); Rect(mx0 - 3, my0, 7, 1); Rect(mx0, my0 - 2, 1, 5); Ink(255, 255, 255, q); Rect(mx0 - 1, my0, 2, 1);
        }
    }

    /* ---------- No scene and no weather, but something in the sky (an aurora, birds, fireworks...): curtains of northern light come down over the old look ---------- */

    double[] veilFold = new double[0], veilRay = new double[0], veilHem = new double[0];      /* how far each fold of the curtain hangs down, 0..1; each column's ray; where its hem is this frame */
    void VeilInit()
    {
        int aw = W, x; double s = ERnd() * 50, lo = 9, hi = 0, v;
        veilFold = new double[aw]; veilRay = new double[aw]; veilHem = new double[aw];
        for (x = 0; x < aw; x++) { v = Vn(x / 22.0, 0, s) * 0.7 + Vn(x / 5.0, 5, s) * 0.3; veilFold[x] = v; if (v > hi) hi = v; if (v < lo) lo = v; }
        for (x = 0; x < aw; x++) { veilFold[x] = (veilFold[x] - lo) / (hi - lo); veilRay[x] = 0.6 + 0.4 * Math.Sin(x * 0.9 + veilFold[x] * 9); }      /* the rays only change across, never in time: once */
    }
    void VeilDraw(double p, double dt, double t)
    {
        int aw = W, ah = H, x, y, i, j; double lag = ah * 0.45, tail = ah * 0.5, P = (0.35 * p + 0.65 * Ease(p)) * (ah + lag + tail + 4), d, a; float[] M = eM, G = eG;
        double[] hem = veilHem, ray = veilRay, fold = veilFold;
        if (fold.Length != aw) return;
        for (x = 0; x < aw; x++) hem[x] = P - (1 - fold[x]) * lag + Math.Sin(x * 0.11 + t * 0.004) * 2;      /* the same sum as the page, row by row: hem - y */
        for (y = 0, i = 0; y < ah; y++) for (x = 0; x < aw; x++, i++)
        {
            j = i * 4;
            d = hem[x] - y;                                                         /* how far above the hem this pixel is */
            if (d < 0) { M[i] = 255; if (d > -4) { G[j] = 190; G[j + 1] = 255; G[j + 2] = 220; G[j + 3] = (float)(150 * (1 + d / 4)); } else G[j + 3] = 0; continue; }
            M[i] = d < 6 ? (float)(255 * (1 - d / 6)) : 0;                         /* the old look fades out through the hem */
            if (d < tail) { a = 1 - d / tail; G[j] = (float)(150 - 30 * a); G[j + 1] = (float)(110 + 145 * a); G[j + 2] = (float)(230 - 60 * a); G[j + 3] = (float)(215 * a * a * ray[x]); }   /* green at the hem, violet higher up, in fine rays */
            else G[j + 3] = 0;
        }
        Lay();
    }
}
