// Terminal Themes entrances, part A: wave, lights, glow, warp, blobs, beam, ridge, bell, flow, lift. Ported from assets/picker.html (afterDraw). See Ent.cs for the tools.
using System;
using System.Collections.Generic;

public sealed partial class Fx
{
    partial void RegA()
    {
        byScene["ocean"] = new Ent(1500, delegate { }, WaveDraw);
        byScene["city"] = new Ent(1500, LightsInit, LightsDraw);
        byScene["lanterns"] = new Ent(1700, GlowInit, GlowDraw);
        byScene["starfield"] = new Ent(1300, WarpInit, WarpDraw);
        byScene["lava"] = new Ent(1700, BlobsInit, BlobsDraw);
        byScene["lighthouse"] = new Ent(1600, BeamInit, BeamDraw);
        byScene["peaks"] = new Ent(1500, RidgeInit, RidgeDraw);
        byScene["jelly"] = new Ent(1700, BellInit, BellDraw);
        byScene["volcano"] = new Ent(1700, FlowInit, FlowDraw);
        byScene["balloons"] = new Ent(1700, LiftInit, LiftDraw);
    }

    /* ---------- Ocean: a breaker rolls in from the right. The crest runs ahead and throws spray, foam on its face, green water behind it that clears to the new look ---------- */

    void WaveDraw(double p, double dt, double t)
    {
        int aw = W, ah = H, x, y, i, j; double lean = aw * 0.3, X = aw + 5 - (aw + lean + 14) * p * (0.55 + 0.45 * p), band = Math.Max(10, aw * 0.17), xf, d, q, a; float[] M = eM, G = eG;
        for (y = 0, i = 0, j = 0; y < ah; y++)
        {
            q = (double)y / ah; xf = X + lean * q * q + Math.Sin(y * 0.19 - t * 0.011) * 1.6 - 5 * Math.Exp(-y / 5.0);       /* the top is ahead and curls over */
            for (x = 0; x < aw; x++, i++, j += 4)
            {
                d = x - xf; M[i] = d < 0 ? 255 : 0;
                if (d < -7 || d >= band) { G[j + 3] = 0; continue; }
                if (d < 0) { if (ERnd() < 0.11 * (1 + d / 7)) { G[j] = 240; G[j + 1] = 252; G[j + 2] = 255; G[j + 3] = 225; } else G[j + 3] = 0; continue; }   /* spray */
                if (d < 2.5) { G[j] = 244; G[j + 1] = 254; G[j + 2] = 255; G[j + 3] = (float)(205 + 50 * ERnd()); continue; }                                 /* the foam line */
                a = 1 - (d - 2.5) / (band - 2.5);
                if (EHash((y >> 1) * 7.31 + Math.Floor((d + t * 0.03) / 3) * 1.93) < 0.13) { G[j] = 226; G[j + 1] = 250; G[j + 2] = 250; G[j + 3] = (float)(190 * a); }   /* foam torn along the face */
                else { G[j] = (float)(30 + 60 * a); G[j + 1] = (float)(120 + 80 * a); G[j + 2] = (float)(160 + 50 * a); G[j + 3] = (float)(190 * a); }
            }
        }
        Lay();
    }

    /* ---------- City skyline: night falls on the old look, then the windows come on one by one. Each lit window opens onto the new look ---------- */

    void LightsInit()
    {
        int aw = W, ah = H, cw = 6, ch = 5, nc = (int)Math.Ceiling(aw / (double)cw), nr = (int)Math.Ceiling(ah / (double)ch), x, y, i; float[] F = eF, F2 = eF2;
        var T = new double[nc * nr];
        for (i = 0; i < nc * nr; i++) T[i] = 0.1 + 0.74 * (0.72 * ERnd() + 0.28 * (1 - Math.Floor((double)i / nc) / nr));      /* the lower floors a little sooner */
        for (y = 0, i = 0; y < ah; y++) for (x = 0; x < aw; x++, i++)
        {
            F[i] = (float)T[x / cw + y / ch * nc];                                           /* F: when this pixel's window comes on */
            F2[i] = x % cw == cw - 1 || y % ch == ch - 1 ? 0 : y % ch == 0 ? 2 : 1;          /* F2: 0 = the wall between windows, 2 = the top of the pane */
        }
    }
    void LightsDraw(double p, double dt, double t)
    {
        int n = W * H, i, j; double dusk = 130 * Clamp(p / 0.1), d, a; float k; float[] M = eM, G = eG, F = eF, F2 = eF2;
        for (i = 0, j = 0; i < n; i++, j += 4)
        {
            d = p - F[i]; k = F2[i];
            if (d < 0) { M[i] = 255; G[j] = 8; G[j + 1] = 8; G[j + 2] = 22; G[j + 3] = (float)dusk; continue; }
            M[i] = 0;
            if (d > 0.11) { G[j + 3] = 0; continue; }
            a = d < 0.05 ? 1 : 1 - (d - 0.05) / 0.06;                                        /* lit, then the light thins and the new look is behind it */
            if (k == 0) { G[j] = 8; G[j + 1] = 8; G[j + 2] = 22; G[j + 3] = (float)(200 * a); }
            else { G[j] = k == 2 ? 255 : 250; G[j + 1] = k == 2 ? 236 : 200; G[j + 2] = k == 2 ? 170 : 110; G[j + 3] = (float)(255 * a); }
        }
        Lay();
    }

    /* ---------- Lanterns: paper lanterns float up, and their warm light opens the new look in a widening trail behind each one ---------- */

    void GlowInit()                                                  /* eBits: per lantern x, s (when it starts), d (how long it takes), ph */
    {
        int aw = W, ah = H, n = Math.Max(4, Math.Min(8, Rd(aw / 34.0))), k, x, y, i; double s = ERnd() * 50, m = 0, v; double[] b; float[] F = eF;
        for (k = 0; k < n; k++) { double bx = (k + 0.25 + ERnd() * 0.5) * aw / n, bs = ERnd() * 0.24, bd = 0.5 + ERnd() * 0.14, bp = ERnd() * 6.3; eBits.Add(new[] { bx, bs, bd, bp }); }
        double[] rowT = new double[n], rowS = new double[n];         /* per row and lantern: the part of the sum that does not change along the row (same numbers, fewer sums) */
        for (y = 0, i = 0; y < ah; y++)
        {
            for (k = 0; k < n; k++) { b = eBits[k]; rowT[k] = b[1] + b[2] * (ah - y) / ah; rowS[k] = Math.Sin(y * 0.07 + b[3]) * 3; }
            for (x = 0; x < aw; x++, i++)
            {
                v = 9;
                for (k = 0; k < n; k++) v = Math.Min(v, rowT[k] + (Math.Sqrt(Sq(x - eBits[k][0] - rowS[k]) + 144) - 12) / aw * 1.5);
                F[i] = (float)(v + Vn(x / 6.0, y / 6.0, s) * 0.05); if (F[i] > m) m = F[i];
            }
        }
        if (m <= 0) return;
        for (i = 0; i < aw * ah; i++) F[i] /= (float)m;             /* F: when the light gets here */
        for (k = 0; k < n; k++) { eBits[k][1] /= m; eBits[k][2] /= m; }
    }
    void GlowDraw(double p, double dt, double t)
    {
        int aw = W, ah = H, n = aw * ah, i, j, k, x, y; double f = p * 1.04, d, a; double[] b; float[] M = eM, G = eG, F = eF;
        for (i = 0, j = 0; i < n; i++, j += 4)
        {
            d = F[i] - f;
            if (d > 0.1) { M[i] = 255; G[j + 3] = 0; continue; }
            if (d > 0) { M[i] = d > 0.025 ? 255 : (float)(255 * d / 0.025); a = 1 - d / 0.1; G[j] = 255; G[j + 1] = 176; G[j + 2] = 84; G[j + 3] = (float)(150 * a * a); continue; }   /* the old look warms as the light nears */
            M[i] = 0;
            if (d > -0.05) { a = 1 + d / 0.05; G[j] = 255; G[j + 1] = 214; G[j + 2] = 130; G[j + 3] = (float)(150 * a * a); } else G[j + 3] = 0;
        }
        Lay();
        for (k = 0; k < eBits.Count; k++)                            /* the lanterns themselves, each at the tip of its trail */
        {
            b = eBits[k]; y = Rd(ah - (f - b[1]) / b[2] * ah) + 6; if (y > ah + 5 || y < -8) continue;
            x = Rd(b[0] + Math.Sin(y * 0.07 + b[3]) * 3);
            Ink(255, 190, 90, 0.16); Rect(x - 5, y - 6, 11, 13); Ink(255, 190, 90, 0.2); Rect(x - 3, y - 4, 7, 9);
            Ink(120, 52, 30, 1); Rect(x - 1, y - 4, 3, 1); Rect(x - 1, y + 3, 3, 1);
            Ink(255, 150, 60, 1); Rect(x - 2, y - 3, 5, 6); Ink(255, 214, 130, 1); Rect(x - 1, y - 2, 3, 4);
            Ink(255, 246, 206, 1); Rect(x, Math.Sin(t * 0.02 + k * 2) > 0 ? y - 1 : y, 1, 2);
        }
    }

    /* ---------- Starfield: the jump. The stars stretch into streaks out of the middle, and the new look opens along them ---------- */

    void WarpInit()
    {
        const int NB = 140; int aw = W, ah = H, x, y, i, k; double x0 = aw / 2.0, y0 = ah / 2.0, m = Math.Sqrt(x0 * x0 + y0 * y0); float[] F = eF, F2 = eF2;
        var jit = new double[NB]; var bright = new float[NB];
        for (k = 0; k < NB; k++) { jit[k] = ERnd(); bright[k] = (float)EHash(k * 5.7 + 1); }
        for (y = 0, i = 0; y < ah; y++) for (x = 0; x < aw; x++, i++)
        {
            k = (int)Math.Floor((Math.Atan2(y + 0.5 - y0, x + 0.5 - x0) / 6.2832 + 0.5) * NB); k = (k % NB + NB) % NB;
            F[i] = (float)(Math.Sqrt(Sq(x + 0.5 - x0) + Sq(y + 0.5 - y0)) / m * 0.72 + jit[k] * 0.28);    /* F: when the jump reaches this pixel; every ray is a little early or late */
            F2[i] = bright[k];                                                                           /* F2: how bright this ray's streak is */
        }
    }
    void WarpDraw(double p, double dt, double t)
    {
        int n = W * H, i, j; double f = 1.25 * Math.Pow(p, 1.7), d, b, L, a; float[] M = eM, G = eG, F = eF, F2 = eF2;
        for (i = 0, j = 0; i < n; i++, j += 4)
        {
            d = F[i] - f; b = F2[i]; M[i] = d > 0 ? 255 : 0;
            if (d > 0) { if (d < 0.014 && b > 0.45) { G[j] = G[j + 1] = G[j + 2] = 255; G[j + 3] = 255; } else G[j + 3] = 0; continue; }    /* the star at the head of the streak */
            L = 0.03 + 0.17 * b;
            if (d > -L) { a = 1 + d / L; G[j] = b > 0.6 ? 255 : 170; G[j + 1] = b > 0.6 ? 255 : 204; G[j + 2] = 255; G[j + 3] = (float)(255 * a * a * (0.3 + 0.7 * b)); } else G[j + 3] = 0;
        }
        Lay();
    }

    /* ---------- Lava lamp: blobs of wax rise from the floor and sink from the top, run together, and the new look is inside them ---------- */

    readonly double[] blobsX = new double[9], blobsY = new double[9], blobsR = new double[9];      /* this frame's blobs: where, and radius squared */
    void BlobsInit()                                                 /* eBits: per blob x, y0, y1, s, r, ph */
    {
        int aw = W, ah = H, n = 9, k; bool up;
        for (k = 0; k < n; k++)
        {
            up = k % 3 != 2;                                         /* two rise for each one that sinks */
            double bx = (k + 0.2 + ERnd() * 0.6) * aw / n, y0 = up ? ah + 6 : -6, y1 = ah * (up ? 0.3 + ERnd() * 0.4 : 0.15 + ERnd() * 0.3), bs = ERnd() * 0.22, br = aw * (0.2 + ERnd() * 0.1), bp = ERnd() * 6.3;
            eBits.Add(new[] { bx, y0, y1, bs, br, bp });
        }
    }
    void BlobsDraw(double p, double dt, double t)
    {
        int aw = W, ah = H, n = eBits.Count, k, x, y, i, j; double last = 0.3 * Clamp((p - 0.66) / 0.3), outA = Clamp((1 - p) / 0.14), e, v, a, q; double[] b, bx = blobsX, by = blobsY, br = blobsR; float[] M = eM, G = eG;
        for (k = 0; k < n; k++) { b = eBits[k]; e = Ease((p - b[3]) / 0.7); bx[k] = b[0] + Math.Sin(t * 0.004 + b[5]) * 3; by[k] = b[1] + (b[2] - b[1]) * e; br[k] = Sq(b[4] * (0.35 + 1.75 * e)); }
        for (y = 0, i = 0, j = 0; y < ah; y++) for (x = 0; x < aw; x++, i++, j += 4)
        {
            for (v = last, k = 0; k < n; k++) { q = 1 - (Sq(x - bx[k]) + Sq(y - by[k])) / br[k]; if (q > 0) v += q * q; }      /* how much wax is here: 0.25 and up is inside a blob */
            if (v < 0.25)
            {
                M[i] = 255;
                if (v > 0.13) { a = (v - 0.13) / 0.12; G[j] = 255; G[j + 1] = 70; G[j + 2] = 110; G[j + 3] = (float)(235 * a * a * outA); } else G[j + 3] = 0;      /* the old look glows where a blob is about to come through */
            }
            else
            {
                M[i] = 0;
                if (v < 0.5) { a = 1 - (v - 0.25) / 0.25; G[j] = 255; G[j + 1] = (float)(150 + 70 * a); G[j + 2] = 70; G[j + 3] = (float)(250 * a * a * outA); } else G[j + 3] = 0;
            }
        }
        Lay();
    }

    /* ---------- Lighthouse: the beam swings once right round from the lamp. Behind the beam, the new look ---------- */

    int beamX, beamY;
    void BeamInit()
    {
        int aw = W, ah = H, x, y, i; double x0 = Rd(aw * 0.8) + 0.5, y0 = Rd(ah * 0.74) - Math.Max(14, Rd(ah * 0.4)) - 5 + 0.5, a; float[] F = eF;      /* where the scene has its lamp */
        for (y = 0, i = 0; y < ah; y++) for (x = 0; x < aw; x++, i++) { a = Math.Atan2(y0 - y - 0.5, x + 0.5 - x0) / 6.2832; F[i] = (float)(a < 0 ? a + 1 : a); }   /* F: the angle, 0..1, from the right and up over the top */
        beamX = (int)Math.Floor(x0); beamY = (int)Math.Floor(y0);
    }
    void BeamDraw(double p, double dt, double t)
    {
        int n = W * H, i, j; double f = 1.03 * (0.3 * p + 0.7 * Ease(p)), d, a; float[] M = eM, G = eG, F = eF;
        for (i = 0, j = 0; i < n; i++, j += 4)
        {
            d = F[i] - f; M[i] = d > 0 ? 255 : 0;
            if (d > 0.04 || d < -0.02) { G[j + 3] = 0; continue; }
            a = d > 0 ? Math.Pow(1 - d / 0.04, 1.5) * 0.86 : 1 + d / 0.02;                  /* the beam lies on the old look just ahead of the edge */
            G[j] = 251; G[j + 1] = 241; G[j + 2] = 199; G[j + 3] = (float)(255 * a);
        }
        Lay();
        Ink(251, 241, 199, 0.3); Rect(beamX - 3, beamY - 3, 7, 7); Ink(255, 250, 224, 1); Rect(beamX - 1, beamY - 1, 3, 3);   /* the lamp */
    }

    /* ---------- Moonrise peaks: a mountain range pushes up from below, snow on its summits. The new look comes up under it ---------- */

    double[] ridgeSky = new double[0];                               /* the skyline, 0..1, one per column */
    void RidgeInit()
    {
        int aw = W, ah = H, n = Math.Max(4, Rd(aw / 38.0)), x, k; double s = ERnd() * 50, A = ah * 0.42, m = 0, v, q;
        var pk = new double[n][];
        for (k = 0; k < n; k++) { double px = (k + 0.15 + ERnd() * 0.7) * aw / n, ph = 0.5 + ERnd() * 0.5, pst = 0.9 + ERnd() * 0.8; pk[k] = new[] { px, ph, pst }; }      /* a peak: where, how high, how steep */
        if (ridgeSky.Length != aw) ridgeSky = new double[aw];
        for (x = 0; x < aw; x++)
        {
            for (v = 0, k = 0; k < n; k++) { q = pk[k][1] - Math.Abs(x - pk[k][0]) * pk[k][2] / A; if (q > v) v = q; }
            v += Vn(x / 3.0, 0, s) * 0.07; ridgeSky[x] = v; if (v > m) m = v;
        }
        if (m > 0) for (x = 0; x < aw; x++) ridgeSky[x] /= m;
    }
    void RidgeDraw(double p, double dt, double t)
    {
        int aw = W, ah = H, x, y, i, j; double A = ah * 0.42, bs = ah + A + 2 - (ah + A + 8) * (0.4 * p + 0.6 * Ease(p)), band = ah * 0.3, dy, sn, a, h; double[] sky = ridgeSky; float[] M = eM, G = eG;
        if (sky.Length != aw) return;
        for (y = 0, i = 0, j = 0; y < ah; y++) for (x = 0; x < aw; x++, i++, j += 4)
        {
            h = sky[x]; dy = y - (bs - h * A);
            if (dy < 0) { M[i] = 255; if (dy > -1.5) { G[j] = 196; G[j + 1] = 212; G[j + 2] = 255; G[j + 3] = 110; } else G[j + 3] = 0; continue; }      /* moonlight along the skyline */
            M[i] = 0; sn = h > 0.58 ? 1.5 + (h - 0.58) * 13 : 0.8;
            if (dy < sn) { G[j] = h > 0.58 ? 236 : 150; G[j + 1] = h > 0.58 ? 244 : 170; G[j + 2] = h > 0.58 ? 255 : 214; G[j + 3] = 255; }     /* snow on the high ground */
            else if (dy < band) { a = 1 - dy / band; G[j] = 16; G[j + 1] = 20; G[j + 2] = 38; G[j + 3] = (float)(245 * Math.Pow(a, 1.3)); }    /* the dark rock, thinning out below */
            else G[j + 3] = 0;
        }
        Lay();
    }

    /* ---------- Jellyfish: one great bell swims up through the picture, pulsing. Under it, the new look and its trailing arms ---------- */

    double[] bellE = new double[0];                                  /* this frame's bell edge, one per column */
    void BellInit() { eBits.Add(new[] { W * (0.4 + ERnd() * 0.2) }); var r = new double[9]; for (int k = 0; k < 9; k++) r[k] = ERnd(); eBits.Add(r); }   /* the middle, and 9 dice for the arms */
    void BellDraw(double p, double dt, double t)
    {
        int aw = W, ah = H, x, y, i, j, k, n; double x0 = eBits[0][0], u = p + 0.035 * Math.Sin(p * 18.85), hw = aw * (0.36 + 0.22 * p) * (1 + 0.05 * Math.Cos(p * 18.85)), deep = ah * 0.5;      /* three pulses on the way up */
        double far = Math.Max(x0, aw - x0) / (aw * 0.58), top = ah + 4 - u * (ah + 10 + deep * far * far), band = Math.Max(8, ah * 0.1), dy, s, a, tx, ty; double[] dice = eBits[1]; float[] M = eM, G = eG;
        if (bellE.Length != aw) bellE = new double[aw];
        double[] E = bellE;
        for (x = 0; x < aw; x++) E[x] = top + deep * Sq((x - x0) / hw);
        for (y = 0, i = 0, j = 0; y < ah; y++) for (x = 0; x < aw; x++, i++, j += 4)
        {
            dy = y - E[x];
            if (dy < 0) { M[i] = 255; if (dy > -2) { G[j] = 150; G[j + 1] = 240; G[j + 2] = 255; G[j + 3] = 100; } else G[j + 3] = 0; continue; }
            M[i] = 0;
            if (dy < 1.5) { G[j] = 214; G[j + 1] = 255; G[j + 2] = 250; G[j + 3] = 255; }
            else if (dy < band) { s = 0.5 + 0.5 * Math.Cos((x - x0) / hw * 22); a = 1 - dy / band; G[j] = (float)(120 + 135 * s); G[j + 1] = (float)(220 - 80 * s); G[j + 2] = (float)(255 - 40 * s); G[j + 3] = (float)(185 * a); }   /* the bell, see-through, striped like the real ones */
            else G[j + 3] = 0;
        }
        Lay();
        for (k = 0; k < 8; k++)                                      /* the arms */
        {
            tx = x0 + (k - 3.5) / 4 * hw * 0.8; ty = top + deep * Sq((tx - x0) / hw) + band; n = Rd(ah * (0.18 + 0.2 * dice[k]));
            for (i = 0; i < n; i += 2)
            {
                y = Rd(ty + i); if (y < 0 || y >= ah) continue;
                if (k % 2 != 0) Ink(255, 170, 225, 0.6 * (1 - (double)i / n)); else Ink(170, 236, 255, 0.6 * (1 - (double)i / n));
                Rect(Rd(tx + Math.Sin(i * 0.14 - t * 0.007 + k * 1.7) * (1 + i * 0.06)), y, 1, 2);
            }
        }
    }

    /* ---------- Volcano: lava runs down over the old look in tongues, bright at the tips. Behind it the crust cools, cracks and falls away from the new look ---------- */

    double[] flowCol = new double[0]; double flowS;                  /* how far ahead each column's tongue runs, 0..1; the noise seed */
    void FlowInit()
    {
        int aw = W, x; double s = ERnd() * 50;
        if (flowCol.Length != aw) flowCol = new double[aw];
        for (x = 0; x < aw; x++) flowCol[x] = Clamp(Vn(x / 10.0, 0, s) * 0.75 + Vn(x / 3.5, 3, s) * 0.3);
        flowS = s;
    }
    void FlowDraw(double p, double dt, double t)
    {
        int aw = W, ah = H, x, y, i, j; double lag = ah * 0.38, band = ah * 0.34, P = Math.Pow(p, 1.15) * (ah + lag + band + 3), s = flowS, d, q, v; double[] col = flowCol; float[] M = eM, G = eG;
        if (col.Length != aw) return;
        for (y = 0, i = 0, j = 0; y < ah; y++) for (x = 0; x < aw; x++, i++, j += 4)
        {
            d = P - (1 - col[x]) * lag - y;
            if (d < 0)
            {
                M[i] = 255;
                if (d > -3) { G[j] = 255; G[j + 1] = 120; G[j + 2] = 40; G[j + 3] = (float)(150 * (1 + d / 3)); if (d > -1 && ERnd() < 0.004) eParts.Add(new Ep { x = x, y = y, vx = (ERnd() - 0.5) * 14, vy = -(0.1 + ERnd() * 0.3) * ah, l = 0.3 + ERnd() * 0.4 }); }
                else G[j + 3] = 0;
                continue;
            }
            M[i] = 0; q = d / band;
            if (q >= 1) { G[j + 3] = 0; continue; }
            v = Vn(x / 4.0, (y - P * 0.5) / 4, s);                   /* the lava's own grain, sliding down at half the speed */
            if (q > 0.6 && v < (q - 0.6) / 0.4) { G[j + 3] = 0; continue; }                 /* the crust has fallen away here */
            q += (v - 0.5) * 0.25; G[j + 3] = 255;
            if (d < 2 || q < 0.05) { G[j] = 255; G[j + 1] = 238; G[j + 2] = 150; }
            else if (q < 0.3) { G[j] = 255; G[j + 1] = 150; G[j + 2] = 40; }
            else if (q < 0.52) { G[j] = 214; G[j + 1] = 60; G[j + 2] = 24; }
            else { G[j] = 52; G[j + 1] = 20; G[j + 2] = 16; }
        }
        Lay(); Sparks(dt, 255, 196, 84);
    }

    /* ---------- Balloons: hot-air balloons lift off one after another, and each one carries its strip of the old look up and away ---------- */

    static readonly int[][][] EBALL = {
        new[] { new[] { 204, 36, 29 }, new[] { 250, 189, 47 } }, new[] { new[] { 69, 133, 136 }, new[] { 235, 219, 178 } }, new[] { new[] { 177, 98, 134 }, new[] { 251, 241, 199 } },
        new[] { new[] { 104, 157, 106 }, new[] { 250, 189, 47 } }, new[] { new[] { 214, 93, 14 }, new[] { 251, 241, 199 } } };
    void LiftInit()                                                  /* eBits: per balloon s (when it lifts), d (how long it takes), c (its colours), ph */
    {
        int n = Math.Max(4, Math.Min(9, Rd(W / 30.0))), k;
        for (k = 0; k < n; k++) { double bs = ERnd() * 0.3, bd = 0.56 + ERnd() * 0.12, bc = (k * 2 + Math.Floor(ERnd() * 2)) % 5, bp = ERnd() * 6.3; eBits.Add(new[] { bs, bd, bc, bp }); }
    }
    void LiftDraw(double p, double dt, double t)
    {
        int aw = W, ah = H, n = eBits.Count, k, x0, x1, X, Y, i, w, m, hw; double cw = (double)aw / n, q; double[] b; int[][] c;
        int r = Math.Max(4, Math.Min(11, (int)Math.Floor(cw / 2) - 2)), eh = Rd(r * 2.3), tall = eh + 8;
        for (k = 0; k < n; k++)
        {
            b = eBits[k]; q = Clamp((p - b[0]) / b[1]); q = q * (0.45 + 0.55 * q);
            x0 = Rd(k * cw); x1 = Rd((k + 1) * cw); Y = Rd(ah + 3 - q * (ah + tall + 6));      /* Y: the top of the balloon. Under its basket, the new look */
            OldAt(x0, 0, x1 - x0, Math.Min(ah, Y + tall));
            if (Y >= ah || Y + tall < 0) continue;
            X = Rd((x0 + x1) / 2.0 + Math.Sin(t * 0.004 + b[3]) * 1.2); c = EBALL[(int)b[2]];
            for (i = 0; i < eh; i++)                                 /* the envelope: round on top, drawn in to the burner, in two colours, lit from the left */
            {
                w = Math.Max(1, Rd(i < r ? r * Math.Sqrt(1 - Sq((r - i - 0.5) / r)) : r * (1 - (double)(i - r) / (eh - r) * 0.72))); m = Math.Max(1, Rd(w * 0.4)); hw = Math.Max(1, Rd(w * 0.5));
                Ink(c[0], 1); Rect(X - w, Y + i, w * 2 + 1, 1); Ink(c[1], 1); Rect(X - m, Y + i, m * 2 + 1, 1);
                Ink(255, 240, 210, 0.3); Rect(X - w, Y + i, hw, 1); Ink(16, 16, 34, 0.32); Rect(X + w + 1 - hw, Y + i, hw, 1);
            }
            Ink(60, 50, 44, 1); Rect(X - 2, Y + eh, 1, 4); Rect(X + 2, Y + eh, 1, 4);   /* ropes, the flame, the basket */
            if (Math.Sin(t * 0.03 + k * 2.1) > -0.3) { Ink(255, 214, 110, 1); Rect(X, Y + eh, 1, 2); }
            Ink(150, 100, 60, 1); Rect(X - 2, Y + eh + 4, 5, 3); Ink(104, 68, 40, 1); Rect(X - 2, Y + eh + 6, 5, 1);
        }
    }
}
