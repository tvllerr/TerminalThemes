// Terminal Themes entrances. A port of the "entrances" part of assets/picker.html (afterDraw): when the look changes, the new look comes in
// over the old one with a short animation of its own, found by its scene, or by its weather when it has no scene. Waterfall and Aquarium
// (and anything without an entrance) fill up with water instead. Nothing in this file runs unless an entrance is under way.
// The picker draws them on a canvas; here they are drawn into the same art-pixel buffer as the scenes (Fx.cs), after the new look's frame.
using System;
using System.Collections.Generic;

public sealed partial class Fx
{
    delegate void EntDraw(double p, double dt, double t);            /* p runs 0..1, dt in seconds, t in ms */
    sealed class Ent
    {
        public double ms; public Action init; public EntDraw draw;
        public Ent(double ms, Action init, EntDraw draw) { this.ms = ms; this.init = init; this.draw = draw; }
    }
    sealed class Ep { public double x, y, vx, vy, l, v, up, dx, ph; public int n; }      /* a loose particle / object for the entrances */

    Dictionary<string, Ent> byScene, byWeather; Ent entVeil, entPour;
    Ent ent; double eT, eBase; bool eFirst;
    readonly Random erng = new Random();                             /* its own dice, so an entrance never changes what the scenes roll */
    static readonly float[] None = new float[0];
    float[] eOld = None, eNew = None, eM = None, eG = None, eF = None, eF2 = None;
    /* eOld: the old look (the picture that was on screen when the look changed). eNew: a copy of the new look, for the entrances that need one (KeepNew).
       eM: per art pixel, how much of the old look still shows, 0..255. eG: a glow over everything, r g b a, all 0..255. eF, eF2: free sheets, one number per pixel. */
    readonly List<Ep> eParts = new List<Ep>(), eBubs = new List<Ep>();
    readonly List<double[]> eBits = new List<double[]>();

    public string EntError;                                          /* dev: what went wrong in an entrance, if anything ever did (the entrance is dropped, the look stays) */
    public bool Entering { get { return ent != null; } }
    public static string LookKey(Settings s) { return s.weather + "|" + s.scene + "|" + s.sky; }      /* what has to differ for an entrance to play; same as the picker */

    partial void RegA(); partial void RegB();                        /* the other entrances sign in here (EntA.cs, EntB.cs) */
    void EntReg()
    {
        if (byScene != null) return;
        byScene = new Dictionary<string, Ent>(); byWeather = new Dictionary<string, Ent>();
        entPour = new Ent(1700, PourInit, PourDraw);
        byScene["campfire"] = new Ent(1600, BurnInit, BurnDraw);
        byScene["train"] = new Ent(1500, delegate { }, RailDraw);
        byScene["code"] = new Ent(1400, ColsInit, ColsDraw);
        byScene["neon"] = new Ent(1300, NeonInit, NeonDraw);
        byWeather["snow"] = byWeather["blizzard"] = new Ent(1700, FrostInit, FrostDraw);
        byWeather["thunder"] = new Ent(1200, FlashInit, FlashDraw);
        RegA(); RegB();
    }

    /* The look changes to next. The picture on screen now is kept as the old look, and next's entrance starts with the next frame. */
    public void Enter(Settings next)
    {
        EntReg();
        int n = W * H;
        if (eOld.Length != n * 4) { eOld = new float[n * 4]; eM = new float[n]; eG = new float[n * 4]; eF = new float[n]; eF2 = new float[n]; }
        else { Array.Clear(eM, 0, n); Array.Clear(eG, 0, n * 4); }
        Array.Copy(buf, eOld, n * 4);                                /* buf still holds the last frame, with an entrance that was under way drawn in */
        S = next;
        Ent e = null;
        if (S.scene != "none") byScene.TryGetValue(S.scene, out e);
        else if (S.weather == "off" && (S.fog || S.fireflies || S.aurora || S.shoot || S.birds || S.fireworks)) e = entVeil;
        else byWeather.TryGetValue(S.weather, out e);
        ent = e ?? entPour;
        eT = 0; eBase = erng.NextDouble() * 60000; eFirst = true; eParts.Clear(); eBubs.Clear(); eBits.Clear();
        try { ent.init(); } catch (Exception x) { EntFail(x); }
    }

    void EntStop()
    {
        if (ent == null && eOld.Length == 0) return;
        ent = null; eOld = eNew = eM = eG = eF = eF2 = None;         /* give the memory back: an entrance is rare */
        eParts.Clear(); eBubs.Clear(); eBits.Clear();
    }
    void EntFail(Exception x) { EntError = x.GetType().Name + ": " + x.Message; EntStop(); }

    void EntStep(double dt)                                          /* called by Draw when the new look's frame is in buf */
    {
        if (eFirst) { dt = 0; eFirst = false; }
        eT += dt;
        double p = eT * 1000 / ent.ms;
        if (p >= 1 || eOld.Length != buf.Length) { EntStop(); return; }
        tintOn = false;
        try { ent.draw(p, dt, eBase + eT * 1000); } catch (Exception x) { EntFail(x); }      /* a look must never go down with its entrance */
    }

    /* ---------- the tools the entrances draw with. Sizes in art pixels. The canvas calls of the page, on buf:
       buf holds each pixel as it looks over the terminal's background, plus how much the effects cover, so every canvas blend is a straight sum here. ---------- */

    double ERnd() { return erng.NextDouble(); }
    static double EHash(double n) { n = Math.Sin(n * 127.1 + 3.7) * 43758.5453; return n - Math.Floor(n); }
    /* soft noise, 0..1: vn(). The four corner values of the last few squares asked for are kept: a loop over the picture asks for the same square
       many times in a row, and the sines are the dear part. The numbers that come out are exactly the same. */
    readonly double[] vnKey = new double[12], vnVal = new double[16]; int vnNext; bool vnOn;
    double Vn(double x, double y, double s)
    {
        double xi = Math.Floor(x), yi = Math.Floor(y), fx = x - xi, fy = y - yi;
        int k = -1;
        if (vnOn) { for (int q = 0; q < 12; q += 3) if (vnKey[q] == xi && vnKey[q + 1] == yi && vnKey[q + 2] == s) { k = q / 3 * 4; break; } }
        if (k < 0)
        {
            double a = xi * 12.9898 + yi * 78.233 + s;
            int q = vnNext * 3; k = vnNext * 4; vnNext = (vnNext + 1) & 3; vnOn = true;
            vnKey[q] = xi; vnKey[q + 1] = yi; vnKey[q + 2] = s;
            vnVal[k] = EHash(a); vnVal[k + 1] = EHash(a + 12.9898); vnVal[k + 2] = EHash(a + 78.233); vnVal[k + 3] = EHash(a + 91.2228);
        }
        fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
        return (vnVal[k] * (1 - fx) + vnVal[k + 1] * fx) * (1 - fy) + (vnVal[k + 2] * (1 - fx) + vnVal[k + 3] * fx) * fy;
    }
    static double Ease(double v) { v = Clamp(v); return v < 0.5 ? 2 * v * v : 1 - Math.Pow(-2 * v + 2, 2) / 2; }      /* slow, fast, slow */
    static double Sq(double v) { return v * v; }

    void Ink(double r, double g, double b, double a) { fr = (float)r; fg = (float)g; fb = (float)b; fa = (float)Clamp(a); }      /* then Rect(x, y, w, h) = fillRect */
    void Ink(int[] c, double a) { Ink(c[0], c[1], c[2], a); }

    /* the old look back wherever eM says so (a straight crossfade where it is partly see-through), then the glow eG on top: lay() */
    void Lay()
    {
        float[] o = eOld, m = eM, gl = eG; int n = W * H; const float k = 1f / 255;
        for (int i = 0, j = 0; i < n; i++, j += 4)
        {
            float a = m[i] * k;
            if (a >= 1) { buf[j] = o[j]; buf[j + 1] = o[j + 1]; buf[j + 2] = o[j + 2]; buf[j + 3] = o[j + 3]; }
            else if (a > 0) { buf[j] += (o[j] - buf[j]) * a; buf[j + 1] += (o[j + 1] - buf[j + 1]) * a; buf[j + 2] += (o[j + 2] - buf[j + 2]) * a; buf[j + 3] += (o[j + 3] - buf[j + 3]) * a; }
            float ga = gl[j + 3] * k;
            if (ga <= 0) continue;
            if (ga > 1) ga = 1;
            buf[j] += (gl[j] - buf[j]) * ga; buf[j + 1] += (gl[j + 1] - buf[j + 1]) * ga; buf[j + 2] += (gl[j + 2] - buf[j + 2]) * ga; buf[j + 3] += (1 - buf[j + 3]) * ga;
        }
    }

    void CopyBox(float[] src, int x, int y, int w, int h)            /* a box of src, as it is, to the same place in buf */
    {
        int x0 = x < 0 ? 0 : x, y0 = y < 0 ? 0 : y, x1 = x + w > W ? W : x + w, y1 = y + h > H ? H : y + h;
        if (x1 <= x0) return;
        for (int yy = y0; yy < y1; yy++) Array.Copy(src, (yy * W + x0) * 4, buf, (yy * W + x0) * 4, (x1 - x0) * 4);
    }
    void OldAt(int x, int y, int w, int h) { CopyBox(eOld, x, y, w, h); }                     /* the old look back into this box: oldAt() */
    void KeepNew() { if (eNew.Length != buf.Length) eNew = new float[buf.Length]; Array.Copy(buf, eNew, buf.Length); }      /* the new look, kept: the page's "fresh" canvas */
    void NewAt(int x, int y, int w, int h) { CopyBox(eNew, x, y, w, h); }                     /* after KeepNew: the new look back into this box */

    void Clear(int x, int y, int w, int h)                           /* clearRect: nothing drawn here, the terminal's own background */
    {
        int x0 = x < 0 ? 0 : x, y0 = y < 0 ? 0 : y, x1 = x + w > W ? W : x + w, y1 = y + h > H ? H : y + h;
        float r0 = (float)BgR, g0 = (float)BgG, b0 = (float)BgB;
        for (int yy = y0; yy < y1; yy++)
        {
            int i = (yy * W + x0) * 4;
            for (int xx = x0; xx < x1; xx++, i += 4) { buf[i] = r0; buf[i + 1] = g0; buf[i + 2] = b0; buf[i + 3] = 0; }
        }
    }

    /* shade(): darkens (or colours) what is drawn in the box and leaves the see-through parts alone: a fill with 'source-atop' */
    void Shade(double r, double g, double b, double a, int x, int y, int w, int h)
    {
        int x0 = x < 0 ? 0 : x, y0 = y < 0 ? 0 : y, x1 = x + w > W ? W : x + w, y1 = y + h > H ? H : y + h;
        float r0 = (float)BgR, g0 = (float)BgG, b0 = (float)BgB, dr = (float)r - r0, dg = (float)g - g0, db = (float)b - b0, f = (float)Clamp(a);
        if (f <= 0) return;
        for (int yy = y0; yy < y1; yy++)
        {
            int i = (yy * W + x0) * 4;
            for (int xx = x0; xx < x1; xx++, i += 4)
            {
                float cov = buf[i + 3];
                buf[i] += (r0 + dr * cov - buf[i]) * f; buf[i + 1] += (g0 + dg * cov - buf[i + 1]) * f; buf[i + 2] += (b0 + db * cov - buf[i + 2]) * f;
            }
        }
    }
    void Shade(double r, double g, double b, double a) { Shade(r, g, b, a, 0, 0, W, H); }

    /* a fill with 'lighter': the colour is added as light */
    void Glare(double r, double g, double b, double a, int x, int y, int w, int h)
    {
        int x0 = x < 0 ? 0 : x, y0 = y < 0 ? 0 : y, x1 = x + w > W ? W : x + w, y1 = y + h > H ? H : y + h;
        float f = (float)Clamp(a), dr = ((float)r - (float)BgR) * f, dg = ((float)g - (float)BgG) * f, db = ((float)b - (float)BgB) * f;
        if (f <= 0) return;
        for (int yy = y0; yy < y1; yy++)
        {
            int i = (yy * W + x0) * 4;
            for (int xx = x0; xx < x1; xx++, i += 4)
            {
                float v = buf[i] + dr; buf[i] = v < 0 ? 0 : v > 255 ? 255 : v;
                v = buf[i + 1] + dg; buf[i + 1] = v < 0 ? 0 : v > 255 ? 255 : v;
                v = buf[i + 2] + db; buf[i + 2] = v < 0 ? 0 : v > 255 ? 255 : v;
                v = buf[i + 3] + f; buf[i + 3] = v > 1 ? 1 : v;
            }
        }
    }

    /* drawImage: the box (sx, sy, sw, sh) of src (eOld, or eNew after KeepNew) into the box (dx, dy, dw, dh) of buf, stretched to fit, nearest pixel.
       mode 0: in place of what is there (clearRect + drawImage). 1: over it, at this alpha ('source-over' + globalAlpha). 2: added as light ('lighter' + globalAlpha). */
    void Blit(float[] src, double sx, double sy, double sw, double sh, int dx, int dy, int dw, int dh, double alpha, int mode)
    {
        if (dw <= 0 || dh <= 0 || sw <= 0 || sh <= 0 || src.Length != buf.Length) return;
        float al = (float)Clamp(alpha), r0 = (float)BgR, g0 = (float)BgG, b0 = (float)BgB;
        if (al <= 0 && mode != 0) return;
        int x0 = dx < 0 ? 0 : dx, y0 = dy < 0 ? 0 : dy, x1 = dx + dw > W ? W : dx + dw, y1 = dy + dh > H ? H : dy + dh;
        for (int yy = y0; yy < y1; yy++)
        {
            int v = (int)Math.Floor(sy + (yy - dy + 0.5) * sh / dh);
            bool rowIn = v >= 0 && v < H;
            int i = (yy * W + x0) * 4;
            for (int xx = x0; xx < x1; xx++, i += 4)
            {
                int u = (int)Math.Floor(sx + (xx - dx + 0.5) * sw / dw);
                if (!rowIn || u < 0 || u >= W)                       /* outside the source: nothing there */
                {
                    if (mode == 0) { buf[i] = r0; buf[i + 1] = g0; buf[i + 2] = b0; buf[i + 3] = 0; }
                    continue;
                }
                int j = (v * W + u) * 4;
                if (mode == 0) { buf[i] = src[j]; buf[i + 1] = src[j + 1]; buf[i + 2] = src[j + 2]; buf[i + 3] = src[j + 3]; }
                else if (mode == 1)
                {
                    float keep = 1 - al * src[j + 3];
                    buf[i] = r0 + al * (src[j] - r0) + (buf[i] - r0) * keep; buf[i + 1] = g0 + al * (src[j + 1] - g0) + (buf[i + 1] - g0) * keep;
                    buf[i + 2] = b0 + al * (src[j + 2] - b0) + (buf[i + 2] - b0) * keep; buf[i + 3] = al * src[j + 3] + buf[i + 3] * keep;
                }
                else
                {
                    float c = buf[i] + al * (src[j] - r0); buf[i] = c < 0 ? 0 : c > 255 ? 255 : c;
                    c = buf[i + 1] + al * (src[j + 1] - g0); buf[i + 1] = c < 0 ? 0 : c > 255 ? 255 : c;
                    c = buf[i + 2] + al * (src[j + 2] - b0); buf[i + 2] = c < 0 ? 0 : c > 255 ? 255 : c;
                    c = buf[i + 3] + al * src[j + 3]; buf[i + 3] = c > 1 ? 1 : c;
                }
            }
        }
    }

    void Sparks(double dt, double r, double g, double b)             /* glowing specks that drift up and die: sparks() */
    {
        for (int i = eParts.Count - 1; i >= 0; i--)
        {
            Ep o = eParts[i]; o.l -= dt; if (o.l <= 0) { eParts.RemoveAt(i); continue; }
            o.x += (o.vx + Math.Sin(o.l * 19 + i) * 9) * dt; o.y += o.vy * dt;
            Ink(r, g, b, Math.Min(1, o.l * 2.5)); Rect(Rd(o.x), Rd(o.y), 1, 1);
        }
    }

    /* ---------- the water: the new look comes in like water filling a tank. A stream falls, splashes, and the water rises over the old look ---------- */

    const double PHit = 0.13, PCut = 0.6, PFull = 0.9;               /* as parts of the whole: the stream lands, the tap closes, the tank is full */
    int[] pSy = new int[1]; double pSxc, pEnd; bool pHit;
    void PourInit() { pSxc = Rd(W * (0.36 + ERnd() * 0.28)) + 0.5; pEnd = 0; pHit = false; }      /* where the stream comes down */
    void PourDraw(double p, double dt, double t)
    {
        int w = W, h = H, x, y, i, n, ww, x0; double k = h / 150.0, d, v; Ep o;
        if (pSy.Length != w) pSy = new int[w];
        int[] sy = pSy;
        int sw = Math.Max(5, Math.Min(11, Rd(w * 0.032)));                          /* stream width */
        double head = h * Math.Pow(Math.Min(1, p / PHit), 1.7);                     /* the stream falls faster and faster */
        double tail = p < PCut ? 0 : h * Math.Pow((p - PCut) / 0.2, 1.7);           /* the tap closes: the end of the stream falls too */
        double lvl = h - (h + 12) * Ease((p - PHit) / (PFull - PHit));              /* water level */
        double flow = p < PHit ? 0 : pEnd > 0 ? Math.Exp(-(t - pEnd) / 260) : Math.Min(1, (p - PHit) / 0.04);      /* how hard the stream stirs the water */
        int c = Math.Max(0, Math.Min(w - 1, (int)Math.Floor(pSxc)));
        for (x = 0; x < w; x++)
        {
            d = Math.Abs(x + 0.5 - pSxc);
            v = lvl + Math.Sin(d * 0.21 - t * 0.013) * 2.4 * Math.Exp(-d / (w * 0.3)) * flow       /* rings run away from the stream */
                    + Math.Sin(x * 0.043 - t * 0.004) * 1.5 * (1 - p)                                /* a slow slosh */
                    - 3.2 * Math.Exp(-Math.Pow((d - sw * 1.1) / (sw * 0.8), 2)) * flow              /* a rim thrown up around the stream */
                    + 2 * Math.Exp(-Math.Pow(d / (sw * 0.6), 2)) * flow                             /* and a dent under it */
                    - 2 * (Math.Exp(-x / 2.5) + Math.Exp(-(w - 1 - x) / 2.5));                       /* the water climbs the glass a little */
            sy[x] = p < PHit ? h : v < 0 ? 0 : v > h ? h : Rd(v);
        }
        KeepNew();                                                                  /* keep the new look for the stream */
        for (x = 0; x < w; x++) OldAt(x, 0, 1, sy[x]);                              /* above the water: the old look */
        if (p >= PHit)
        {
            double nn = 0.34 * (1 - Ease((p - 0.55) / 0.45)), top = Math.Max(0, Math.Min(lvl, h - 2));      /* the water is tinted, and clears as the tank fills */
            for (y = (int)Math.Floor(top); y < h; y++)
            {
                double u = Clamp((y + 0.5 - top) / (h - top));
                Ink(125 + (36 - 125) * u, 228 + (118 - 228) * u, 216 + (150 - 216) * u, nn * (1 - 0.1 * u));
                for (x = 0; x < w; x++) { if (sy[x] > y) continue; x0 = x; while (x < w && sy[x] <= y) x++; Rect(x0, y, x - x0, 1); }
            }
            Ink(232, 255, 250, 0.85); for (x = 0; x < w; x++) if (sy[x] > 0 && sy[x] < h) Rect(x, sy[x], 1, 1);       /* light on the water line */
            Ink(150, 232, 222, 0.4); for (x = 0; x < w; x++) if (sy[x] > 0 && sy[x] < h) Rect(x, sy[x] + 1, 1, 1);
            Ink(134, 213, 197, 0.17); for (x = 0; x < w; x++) if (sy[x] > 0 && sy[x] < h) Rect(x, sy[x] + 2, 1, 3);
        }
        double end = Math.Min(head, sy[c]);                                         /* the stream: the new look seen through falling water */
        if (tail < end)
        {
            for (y = (int)Math.Floor(tail); y < end; y++)
            {
                ww = sw + Rd(Math.Sin(y * 0.31 - t * 0.021) * 0.7);
                if (p < PHit && head - y < 2) ww = Math.Max(2, ww - 2);             /* round head */
                if (tail > 0 && y - tail < 12) ww = Math.Max(1, Rd(ww * (y - tail + 1) / 12));              /* thin tail */
                x0 = Rd(pSxc - ww / 2.0 + Math.Sin(y * 0.12 - t * 0.011) * 1.1 + Math.Sin(y * 0.047 + t * 0.006) * 0.9);
                NewAt(x0, y, ww, 1);
                Ink(120, 224, 214, 0.34); Rect(x0, y, ww, 1);
                Ink(232, 255, 250, 0.8); Rect(x0, y, 1, 1);
                if (ww > 3)
                {
                    Ink(16, 70, 92, 0.4); Rect(x0 + ww - 1, y, 1, 1);
                    if (((y - t * 0.2) % 17 + 17) % 17 < 5) { Ink(255, 255, 255, 0.4); Rect(x0 + (ww >> 1), y, 1, 1); }      /* glints run down it */
                }
            }
        }
        else if (p >= PCut && pEnd <= 0) pEnd = t;
        if (p >= PHit && flow > 0.05)                                               /* foam where it lands */
        {
            Ink(246, 255, 252, 0.8);
            for (i = Rd(sw * 1.8 * flow); i > 0; i--) { x = Rd(pSxc + (ERnd() - 0.5) * sw * 3.6); if (x >= 0 && x < w) Rect(x, sy[x] - (int)Math.Floor(ERnd() * 3), 1, 1); }
        }
        if (p >= PHit && pEnd <= 0)                                                 /* while it lands: drops fly up, bubbles are pushed under */
        {
            n = pHit ? (int)Math.Floor(dt * 70 + ERnd()) : 26; pHit = true;
            while (n-- > 0) eParts.Add(new Ep { x = pSxc + (ERnd() - 0.5) * sw, y = sy[c] - 1, vx = (ERnd() - 0.5) * 170 * k, vy = -(45 + ERnd() * 125) * k });
            n = (int)Math.Floor(dt * 85 + ERnd());
            while (n-- > 0) eBubs.Add(new Ep { x = pSxc + (ERnd() - 0.5) * sw * 1.4, y = sy[c] + 3, dx = (ERnd() - 0.5) * 30 * k, v = (50 + ERnd() * 100) * k, up = (18 + ERnd() * 26) * k, ph = ERnd() * 6.3 });
        }
        if (p >= PHit && p < PFull && ERnd() < dt * 14) eBubs.Add(new Ep { x = ERnd() * w, y = h - 1, dx = 0, v = 0, up = (22 + ERnd() * 30) * k, ph = ERnd() * 6.3 });   /* and a few rise from the floor */
        Ink(214, 255, 246, 0.85);
        for (i = eParts.Count - 1; i >= 0; i--)
        {
            o = eParts[i]; o.vy += 430 * k * dt; o.x += o.vx * dt; o.y += o.vy * dt; x = Rd(o.x);
            if (x < 0 || x >= w || o.y > sy[x]) { eParts.RemoveAt(i); continue; }
            Rect(x, Rd(o.y), 1, 1);
        }
        Ink(226, 255, 250, 0.55 * (1 - Ease((p - 0.6) / 0.4)));
        for (i = eBubs.Count - 1; i >= 0; i--)
        {
            o = eBubs[i]; o.v = Math.Max(-o.up, o.v - 190 * k * dt); o.y += o.v * dt; o.x += o.dx * dt; o.dx *= 1 - Math.Min(1, dt * 2.5); x = Rd(o.x + Math.Sin(o.ph + t * 0.008) * 1.6);
            if (x < 0 || x >= w || o.y > h || o.y <= sy[x] + 2) { eBubs.RemoveAt(i); continue; }
            Rect(x, Rd(o.y), 1, 1);
        }
    }

    /* ---------- Campfire: the old look burns away like paper, from the fire upwards. A charred rim, a glowing edge, sparks ---------- */

    void BurnInit()
    {
        int aw = W, ah = H, x, y, i; double x0 = aw * (0.34 + ERnd() * 0.32), s = ERnd() * 50, m = 0, v; float[] F = eF;
        for (y = 0, i = 0; y < ah; y++) for (x = 0; x < aw; x++, i++)
        {
            v = Math.Sqrt((x - x0) * (x - x0) + (ah + 3 - y) * (ah + 3 - y) * 0.6) / aw + Vn(x / 9.0, y / 9.0, s) * 0.16 + Vn(x / 3.0, y / 3.0, s + 7) * 0.05;
            F[i] = (float)v; if (v > m) m = v;
        }
        for (i = 0; i < F.Length; i++) F[i] /= (float)m;             /* F: when the fire reaches this pixel, 0..1 */
    }
    void BurnDraw(double p, double dt, double t)
    {
        int aw = W, ah = H, n = aw * ah, i, j; double f = 1.16 * Math.Pow(p, 1.15) - 0.03, d, a; float[] M = eM, G = eG, F = eF;
        for (i = 0, j = 0; i < n; i++, j += 4)
        {
            d = F[i] - f; M[i] = d > 0 ? 255 : 0;
            if (d > 0.07 || d < -0.09) { G[j + 3] = 0; continue; }
            if (d > 0.012) { G[j] = 20; G[j + 1] = 9; G[j + 2] = 5; G[j + 3] = (float)(235 * (1 - (d - 0.012) / 0.058)); }      /* charred, just ahead of the fire */
            else if (d > -0.012)                                                                                            /* the burning edge */
            {
                G[j] = 255; G[j + 1] = 222; G[j + 2] = 120; G[j + 3] = 255;
                if (ERnd() < 0.005) eParts.Add(new Ep { x = i % aw, y = i / aw, vx = (ERnd() - 0.5) * 12, vy = -(0.2 + ERnd() * 0.5) * ah, l = 0.35 + ERnd() * 0.55 });
            }
            else { a = 1 - (-d - 0.012) / 0.078; G[j] = 250; G[j + 1] = (float)(90 + 90 * a); G[j + 2] = 30; G[j + 3] = (float)(210 * a * a * (0.7 + 0.3 * ERnd())); }   /* embers dying down behind it */
        }
        Lay(); Sparks(dt, 255, 196, 84);
    }

    /* ---------- Night train: a train rushes past close by, left to right as in the scene. The old look is ahead of it, the new one behind ---------- */

    void RailDraw(double p, double dt, double t)
    {
        int aw = W, ah = H, L = Rd(aw * 1.2), nose = Rd(p * (aw + L + 16)) - 2, tail = nose - L, car = Math.Max(36, Rd(aw * 0.36));
        int top = Rd(ah * 0.07), wy = Rd(ah * 0.25), wh = Math.Max(4, Rd(ah * 0.24)), un = Rd(ah * 0.8), ww = Math.Max(6, Rd(car * 0.14)), n, a, b, x, y, q;
        OldAt(Math.Max(0, nose), 0, aw - Math.Max(0, nose), ah);
        for (n = 0; n * car < L; n++)
        {
            b = nose - n * car; a = Math.Max(tail, b - car + 3);                      /* one car, and the gap behind it: the new look flashes through */
            if (n == 0) b -= 9;
            if (b <= 0 || a >= aw || b <= a) continue;
            Ink(24, 24, 32, 1); Rect(a, top, b - a, ah - top);
            Ink(46, 44, 54, 1); Rect(a, top, b - a, 2);                               /* roof */
            Ink(10, 10, 16, 1); Rect(a, un, b - a, ah - un);                          /* under the floor */
            Ink(62, 60, 70, 1); Rect(a, un - 1, b - a, 1);
            Ink(204, 36, 29, 1); Rect(a, wy + wh + 3, b - a, 2);                      /* a red band under the windows */
            if (b - a > 30) for (q = 0; q < 2; q++)                                   /* wheels at both ends */
            {
                x = q != 0 ? b - 19 : a + 5; Ink(34, 34, 44, 1); Rect(x, un + 2, 14, ah - un - 4);
                Ink(78, 76, 88, 1); Rect(x + 1, ah - 6, 5, 4); Rect(x + 8, ah - 6, 5, 4);
            }
            for (x = a + 5 + (n == 0 ? 0 : 1); x + ww <= b - (n == 0 ? ww + 6 : 4); x += ww + 4)
            {
                Ink(250, 200, 110, 1); Rect(x, wy, ww, wh); Ink(255, 236, 170, 1); Rect(x, wy, ww, 2); Ink(196, 134, 60, 1); Rect(x, wy + wh - 1, ww, 1);
            }
            if (n == 0)                                                               /* the engine: a sloped front, the driver's window, the lamp and its beam */
            {
                for (y = top + 4, q = 3; y < ah; y += 2, q = Math.Min(9, q + 1)) { if (y >= un) Ink(10, 10, 16, 1); else Ink(24, 24, 32, 1); Rect(b, y, q, 2); }
                Ink(180, 226, 240, 1); Rect(b - ww - 1, wy, ww, wh - 2);
                Ink(255, 244, 200, 1); Rect(b + 7, un - 6, 2, 3);
                Ink(251, 241, 199, 0.2); Rect(b + 9, un - 7, Rd(aw * 0.3), 5); Ink(251, 241, 199, 0.22); Rect(b + 9, un - 6, Rd(aw * 0.2), 3);
            }
        }
        if (tail > 0) for (n = 0; n < 7; n++)                                         /* the air it drags along */
        {
            double h = EHash(n * 3.1 + 2); Ink(251, 241, 199, 0.16); Rect(tail - 5 - Rd(h * 26) - Rd(aw * 0.12), Rd(EHash(n * 7.7) * ah), Rd(aw * 0.12), 1);
        }
    }

    /* ---------- Code rain: the scene's own falling glyphs wipe the old look away, column after column ---------- */

    void ColsInit() { for (int n = 0; n * 3 < W; n++) eBits.Add(new[] { ERnd() * 0.42, 0.4 + ERnd() * 0.15 }); }   /* each column: when it starts, how long it takes */
    void ColsDraw(double p, double dt, double t)
    {
        int aw = W, ah = H, rows = (int)Math.Ceiling(ah / 2.0) + 9, n, x, hd, y, e;
        for (n = 0; n < eBits.Count; n++)
        {
            x = n * 3; hd = (int)Math.Floor((p - eBits[n][0]) / eBits[n][1] * rows);
            if (hd < 0) { OldAt(x, 0, 3, ah); continue; }
            OldAt(x, hd * 2 + 1, 3, ah - hd * 2 - 1);
            for (y = 0; y < 8; y++)
            {
                e = hd - y; if (e < 0 || e * 2 >= ah) continue;
                if (y == 0) Ink(251, 241, 199, 1); else if (y < 3) Ink(184, 187, 38, 1 - y / 9.0); else Ink(152, 151, 26, 1 - y / 9.0);
                Rect(x + (EHash(n * 7 + e) < 0.5 ? 0 : 1), e * 2, EHash(n * 3 + e * 13) < 0.6 ? 2 : 1, 1);
            }
        }
    }

    /* ---------- Neon street: the lights go out, the new sign stutters on, strip by strip, then holds with a buzz ---------- */

    static readonly double[][] NEON = { new[] { 0.07, 0.11, 1 }, new[] { 0.17, 0.19, 1 }, new[] { 0.25, 0.33, 2 }, new[] { 0.37, 0.4, 1 }, new[] { 0.46, 0.62, 2 }, new[] { 0.66, 1, 2 } };   /* lit from..to: 1 = a few strips, 2 = all of it */
    void NeonInit() { for (int i = 0; i < 9; i++) eBits.Add(new[] { ERnd(), 0.08 + ERnd() * 0.2, ERnd() < 0.5 ? -2 : 2 }); }
    void NeonDraw(double p, double dt, double t)
    {
        int aw = W, ah = H, on = 0, k = -1, i, y, hh; double a; double[] b;
        for (i = 0; i < NEON.Length; i++) if (p >= NEON[i][0] && p < NEON[i][1]) { on = (int)NEON[i][2]; k = i; }
        if (on == 2)                                                                    /* all of it, in the tube's own light */
        {
            a = k == 5 ? 0.14 * (1 - (p - 0.66) / 0.34) * (0.65 + 0.35 * Math.Sin(t * 0.08)) : 0.14;
            if (k % 2 != 0) Glare(60, 220, 255, a, 0, 0, aw, ah); else Glare(255, 60, 170, a, 0, 0, aw, ah);
            return;
        }
        if (on == 1) KeepNew();                                                         /* the new look, kept for the strips */
        if (p < 0.25) OldAt(0, 0, aw, ah);                                              /* dark: the old look until the sign has lit once, the new one after that */
        Shade(6, 4, 14, p < 0.07 ? 0.8 * p / 0.07 : 0.8);
        if (on == 1) for (i = 0; i < 3; i++)
        {
            b = eBits[(k * 3 + i) % 9]; hh = Math.Max(2, Rd(b[1] * ah)); y = Rd(b[0] * (ah - hh));
            Blit(eNew, 0, y, aw, hh, (int)b[2], y, aw, hh, 1, 0); Clear(b[2] > 0 ? 0 : aw - 2, y, 2, hh);                   /* a strip of the new look, knocked a little sideways */
            if (i % 2 != 0) Glare(60, 220, 255, 0.16, 0, y, aw, hh); else Glare(255, 60, 170, 0.16, 0, y, aw, hh);
        }
    }

    /* ---------- Snow, Blizzard: frost creeps in from the edges over the old look, then clears from the middle to show the new one ---------- */

    void FrostInit()
    {
        int aw = W, ah = H, x, y, i; double s = ERnd() * 50, m = 0, m2 = 0, half = Math.Min(aw, ah) / 2.0, v; float[] F = eF, F2 = eF2;
        for (y = 0, i = 0; y < ah; y++) for (x = 0; x < aw; x++, i++)
        {
            v = Math.Min(Math.Min(x, aw - 1 - x), Math.Min(y, ah - 1 - y)) / half * 0.62 + Math.Abs(Vn(x / 7.0, y / 7.0, s) - 0.5) * 0.5 + Vn(x / 2.0, y / 2.0, s + 3) * 0.1; F[i] = (float)v; if (v > m) m = v;
            v = Math.Sqrt(Sq((x - aw / 2.0) / aw) + Sq((y - ah / 2.0) / ah)) + Vn(x / 8.0, y / 8.0, s + 9) * 0.2 + Vn(x / 2.5, y / 2.5, s + 5) * 0.05; F2[i] = (float)v; if (v > m2) m2 = v;
        }
        for (i = 0; i < F.Length; i++) { F[i] /= (float)m; F2[i] /= (float)m2; }       /* F: when the frost gets here. F2: when it clears again */
    }
    void FrostDraw(double p, double dt, double t)
    {
        int n = W * H, i, j; double fg0 = p / 0.48, fc = (p - 0.42) / 0.52, tw = Math.Floor(t / 110), c, a; bool sp; float[] M = eM, G = eG, F = eF, F2 = eF2;
        for (i = 0, j = 0; i < n; i++, j += 4)
        {
            c = F2[i] - fc;
            if (c <= 0)                                                                 /* clear: the new look, a wet bright rim where the frost is going */
            {
                M[i] = 0;
                if (c > -0.04) { G[j] = 236; G[j + 1] = 250; G[j + 2] = 255; G[j + 3] = (float)(190 * (1 + c / 0.04)); } else G[j + 3] = 0;
                continue;
            }
            M[i] = 255; a = fg0 - F[i];
            if (a <= 0) { G[j + 3] = 0; continue; }
            sp = EHash(i * 0.731 + tw) < 0.012;                                         /* crystals catch the light */
            G[j] = sp ? 255 : 206; G[j + 1] = sp ? 255 : 232; G[j + 2] = sp ? 255 : 250;
            G[j + 3] = sp ? 255 : a < 0.035 ? 235 : (float)(80 + 95 * Math.Min(1, a / 0.3));      /* the growing tips are the brightest; the old look stays a ghost under the ice */
        }
        Lay();
    }

    /* ---------- Thunderstorm: the sky darkens, a first flash, then the big one. When the eyes recover, the new look is there ---------- */

    double[] Bolt()                                                  /* a lightning bolt as points: x, y, x, y, ... */
    {
        int aw = W, ah = H, y; double x = aw * (0.2 + ERnd() * 0.6), end = ah * (0.62 + ERnd() * 0.33), dx = 0, fork = Math.Floor(end * (0.3 + ERnd() * 0.3)), fx = 0, fd = ERnd() < 0.5 ? -1 : 1;
        var pts = new List<double>();
        for (y = 0; y < end; y++)
        {
            if (y % 3 == 0) dx = (ERnd() - 0.5) * 3.4;
            x += dx; pts.Add(Rd(x)); pts.Add(y);
            if (y == fork) fx = x;
            if (y > fork && y < fork + ah * 0.22) { fx += fd * (0.6 + ERnd() * 1.2); pts.Add(Rd(fx)); pts.Add(y); }
        }
        return pts.ToArray();
    }
    void Strike(double[] pts)
    {
        int i;
        Ink(150, 190, 255, 0.4); for (i = 0; i < pts.Length; i += 2) Rect((int)pts[i] - 1, (int)pts[i + 1], 4, 1);
        Ink(255, 255, 255, 1); for (i = 0; i < pts.Length; i += 2) Rect((int)pts[i], (int)pts[i + 1], 2, 1);
    }
    void FlashInit() { eBits.Add(Bolt()); eBits.Add(Bolt()); }
    void FlashDraw(double p, double dt, double t)
    {
        int aw = W, ah = H;
        double a = (p >= 0.08 ? 0.6 * Math.Exp(-(p - 0.08) / 0.05) : 0) + (p >= 0.34 ? Math.Exp(-(p - 0.34) / 0.1) : 0) + (p >= 0.52 ? 0.4 * Math.Exp(-(p - 0.52) / 0.06) : 0);
        if (p < 0.34) { OldAt(0, 0, aw, ah); Shade(8, 10, 24, 0.4 * Clamp(p / 0.08)); }
        Ink(232, 242, 255, Math.Min(1, a)); Rect(0, 0, aw, ah);
        if (p >= 0.08 && p < 0.15) Strike(eBits[0]);
        if ((p >= 0.34 && p < 0.45) || (p >= 0.52 && p < 0.56)) Strike(eBits[1]);
    }
}
