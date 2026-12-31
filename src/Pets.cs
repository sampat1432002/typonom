using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;

/// <summary>The four bodies. Origin is the ground under the feet, up is negative; Pet.cs owns the springs, moods and movement.</summary>
partial class PetBody
{
    /// <summary>key, name, one line for the picker</summary>
    public static readonly string[][] Breeds = {
        new[] { "drop", "Blot", "A drop of ink that eats typos" },
        new[] { "cursor", "Click", "Drags mistakes away and clicks" },
        new[] { "paper", "Folio", "Folds into a plane to get there" },
        new[] { "cat", "Comma", "Thinks with its tail" } };
    public string Breed = "drop";
    public Vector Vel;                                  // px/s at 96 dpi, zero when standing
    double spin, lie, fold, mouthX, mouthY = -20, badgeX = 32, badgeY = -70;
    double[] tail = TailComma.ToArray();

    static readonly Brush Snow = B(255, 0xF3F6FF), Blue = B(255, 0x2F7BF6), Sel = B(255, 0x2F6FE4), Rule = B(255, 0xBFD0F5), Edge = B(255, 0x8FA2D0), Margin2 = B(255, 0xF2A0AE),
        Pencil = B(255, 0xF5B82E), Wood = B(255, 0xF4D9B0), Cream = B(255, 0xFBF3E6), EarPink = B(255, 0xF59AAE), Amber = B(255, 0xFFC845), Whisker = B(150, 0xFFFFFF), Dust = B(190, 0xC9CEDC);

    static double Ease(double v, double to, double k) { return v + (to - v) * Math.Min(1, k); }

    void StepBreed(double dt)
    {
        bool fly = Air > 10 && Vel.Length > 120;
        double want = 0;
        if (Breed == "cursor")
        {
            if (Mood == Mood.Held) want = Math.Max(-50, Math.Min(50, Vel.X * 0.03));
            else if (fly) want = Math.IEEERemainder(Math.Atan2(Vel.Y, Vel.X) * 180 / Math.PI + 118, 360);      // tip leads the way
        }
        else if (Mood == Mood.Held) want = Math.Max(-35, Math.Min(35, Vel.X * 0.02));
        spin = Ease(spin, want, dt * 16);
        lie = Ease(lie, Mood == Mood.Asleep ? 1 : 0, dt * 7);
        fold = Ease(fold, Breed == "paper" && fly ? 1 : 0, dt * 17);
        double[] pose = Mood == Mood.Thinking ? TailAsk : Count > 0 && Mood != Mood.Asleep || Tone == "angry" ? TailBang : TailComma;
        for (int i = 0; i < tail.Length; i++) tail[i] = Ease(tail[i], pose[i], dt * 8);
    }

    static StreamGeometry Shape(bool closed, params double[] p)
    {
        StreamGeometry g = new StreamGeometry();
        using (StreamGeometryContext c = g.Open()) { c.BeginFigure(new Point(p[0], p[1]), closed, closed); for (int i = 2; i < p.Length; i += 2) c.LineTo(new Point(p[i], p[i + 1]), true, true); }
        g.Freeze(); return g;
    }
    static StreamGeometry Smooth(double[] p)
    {
        int n = p.Length / 2; Func<int, Point> at = delegate(int i) { i = Math.Max(0, Math.Min(n - 1, i)); return new Point(p[i * 2], p[i * 2 + 1]); };
        StreamGeometry g = new StreamGeometry();
        using (StreamGeometryContext c = g.Open())
        {
            c.BeginFigure(at(0), false, false);
            for (int i = 0; i < n - 1; i++) c.BezierTo(at(i) + (at(i + 1) - at(i - 1)) / 6, at(i + 1) - (at(i + 2) - at(i)) / 6, at(i + 1), true, true);
        }
        g.Freeze(); return g;
    }
    static Brush Fade(Color a, Color b) { LinearGradientBrush g = new LinearGradientBrush(a, b, 70); g.Freeze(); return g; }

    /// <summary>Little boots that walk, dangle when held, and hide when asleep.</summary>
    void Boots(DrawingContext dc, double left, double right, Brush fill, double legTop)
    {
        double step = Walk != 0 ? Math.Sin(t * 13) * 7 : 0, dangle = Mood == Mood.Held ? 8 + Math.Sin(t * 9) * 2 : 0;
        foreach (int k in new[] { -1, 1 })
        {
            double x = k < 0 ? left : right; Point f = new Point(x + step * k * Math.Sign(Walk == 0 ? 1 : Walk), -4 + dangle - Math.Max(0, step * k) * 0.6);
            dc.DrawLine(P(White, 7.5), new Point(x, legTop), f); dc.DrawEllipse(White, null, f, 10, 6.6);
            dc.DrawLine(P(Night, 3.4), new Point(x, legTop), f); dc.DrawEllipse(fill, null, f, 8, 4.6);
        }
    }

    // ---- Click, the cursor ----------------------------------------------------------------------

    void Pointer(DrawingContext dc)
    {
        double hop = Walk != 0 ? Math.Abs(Math.Sin(t * 13)) * 3 : 0;
        dc.PushTransform(new TranslateTransform(40 * lie, 15 * lie - hop));
        dc.PushTransform(new RotateTransform(-90 * lie, -24, -18));
        dc.PushTransform(new RotateTransform(spin, -2, -52));
        dc.PushTransform(new SkewTransform(-tip * 10, 0, 0, -20));
        Geometry head = Shape(true, -24, -100, -24, -19, -7, -35, 34, -38);
        double kick = (Walk != 0 ? Math.Sin(t * 13) * 8 : 0) + (Mood == Mood.Held ? Math.Sin(t * 8) * 7 : 0) + tip * 10;
        Point hip = new Point(3, -38), toe = new Point(13 + kick, -6), heel = new Point(-20 - kick * 0.6, -5);
        if (lie < 0.5)
        {
            dc.DrawLine(P(White, 10), new Point(-20, -24), heel); dc.DrawLine(P(Night, 4.5), new Point(-20, -24), heel);
            dc.DrawEllipse(Blue, P(White, 2), heel + new Vector(-1, 0), 9, 5.6);
        }
        dc.DrawLine(P(White, 25), hip, toe); dc.DrawGeometry(null, P(White, 15), head);
        dc.DrawLine(P(Night, 18.5), hip, toe); dc.DrawGeometry(Night, P(Night, 9), head);
        Brush skin = Fade(Mix(0xFFFFFF, 0xFFD3D8, flush), Mix(0xD9E3FA, 0xF08A98, flush));
        dc.DrawLine(P(skin, 10.5), hip, toe); dc.DrawGeometry(skin, P(skin, 2), head);
        if (lie < 0.5) dc.DrawEllipse(Blue, P(White, 2), toe + new Vector(1, 1), 9, 5.6);
        Face(dc, -5, -56, 0.80, 11, 1);
        dc.Pop(); dc.Pop(); dc.Pop(); dc.Pop();
        if (Mood == Mood.Thinking)
        {
            // the busy ring
            Point c = new Point(40, -84); dc.DrawEllipse(White, null, c, 17, 17); dc.DrawEllipse(null, P(B(255, 0xCFE0FF), 5), c, 11, 11);
            double a = t * 5.5, w = 1.9 + Math.Sin(t * 3) * 0.7; StreamGeometry g = new StreamGeometry();
            using (StreamGeometryContext s = g.Open()) { s.BeginFigure(c + new Vector(Math.Cos(a), Math.Sin(a)) * 11, false, false); s.ArcTo(c + new Vector(Math.Cos(a + w), Math.Sin(a + w)) * 11, new Size(11, 11), 0, false, SweepDirection.Clockwise, true, true); }
            dc.DrawGeometry(null, P(Blue, 5), g);
        }
        mouthX = -5; mouthY = -44; badgeX = 34; badgeY = -80;
    }

    // ---- Folio, the sheet of paper --------------------------------------------------------------

    void Paper(DrawingContext dc)
    {
        mouthX = 0; mouthY = -40; badgeX = 34; badgeY = -84;
        if (fold > 0.5) { Plane(dc, fold * 2 - 1); return; }
        if (lie > 0.5) { Ball(dc); return; }
        double b = tip * 13 + Math.Sin(t * 1.6) * 1.1, w = Math.Max(0.06, (1 - fold * 2) * (1 - lie * 1.2)), hop = Walk != 0 ? Math.Abs(Math.Sin(t * 13)) * 3 : 0;
        dc.PushTransform(new RotateTransform(spin + (Walk != 0 ? Math.Sin(t * 13) * 3 : 0), 0, -60)); dc.PushTransform(new ScaleTransform(w, 1 - lie * 0.5));
        Boots(dc, -13, 13, B(255, 0xE2304A), -14);
        dc.PushTransform(new TranslateTransform(0, -hop));
        StreamGeometry g = new StreamGeometry();
        using (StreamGeometryContext c = g.Open())
        {
            c.BeginFigure(new Point(-29, -12), true, true);
            c.QuadraticBezierTo(new Point(-32 - b * 0.6, -50), new Point(-30 + b, -92), true, true);
            c.QuadraticBezierTo(new Point(-6 + b, -95 + Math.Sin(t * 2) * 1.5), new Point(14 + b, -92), true, true);
            c.LineTo(new Point(31 + b, -75), true, true);
            c.QuadraticBezierTo(new Point(28 - b * 0.6, -46), new Point(29, -12), true, true);
            c.QuadraticBezierTo(new Point(4, -8 + Math.Sin(t * 2.2) * 1.5), new Point(-29, -12), true, true);
        }
        g.Freeze();
        dc.DrawGeometry(null, P(White, 9), g);
        dc.DrawGeometry(Fade(Mix(0xFFFFFF, 0xFFE3E6, flush), Mix(0xE9EFFE, 0xFFA3AF, flush)), P(Edge, 2.4), g);
        dc.PushClip(g);
        dc.DrawLine(P(Margin2, 1.6), new Point(-21 + b, -96), new Point(-21, -8));
        foreach (double y in new[] { -80.0, -30, -22 }) dc.DrawLine(P(Rule, 1.6), new Point(-15 + (y < -60 ? b : 0), y), new Point(y < -60 ? 9 + b : 23, y));
        // the corrected word, written neatly on its own page
        if (chew > 0) dc.DrawGeometry(null, P(Teal, 3), Smooth(new double[] { -14, -30, -9, -34, -4, -28, 1, -34, 6, -28, 11, -34, 11 + 9 * (1 - chew), -30 }));
        dc.Pop();
        dc.DrawGeometry(B(255, 0xD3DEF8), P(Edge, 2), Shape(true, 14 + b, -92, 15 + b * 0.9, -76, 31 + b, -75));
        Face(dc, b * 0.4, -57, 0.86, 13, 1);
        if (Mood == Mood.Thinking)
        {
            // running a pencil under its own lines
            double k = t * 0.8 % 1, x = -16 + 34 * k; double[] wave = new double[2 * (2 + (int)(k * 11))];
            for (int i = 0; i < wave.Length / 2; i++) { wave[i * 2] = -16 + (x + 16) * i / Math.Max(1, wave.Length / 2 - 1); wave[i * 2 + 1] = -25 + (i % 2 == 0 ? 1.6 : -1.6); }
            dc.DrawGeometry(null, P(Red, 2.2), Smooth(wave));
            dc.PushTransform(new TranslateTransform(x, -25)); dc.PushTransform(new RotateTransform(38 + Math.Sin(t * 20) * 3));
            Geometry body = Shape(true, -4.5, -10, 4.5, -10, 4.5, -38, -4.5, -38);
            dc.DrawGeometry(White, P(White, 6), body); dc.DrawGeometry(Wood, P(White, 2), Shape(true, 0, 0, 4.5, -10, -4.5, -10)); dc.DrawGeometry(Pencil, null, body);
            dc.DrawRectangle(B(255, 0xFF8FA3), null, new Rect(-4.5, -44, 9, 6)); dc.DrawGeometry(Night, null, Shape(true, 0, 0, 1.8, -4, -1.8, -4));
            dc.Pop(); dc.Pop();
        }
        dc.Pop(); dc.Pop(); dc.Pop();
    }
    void Plane(DrawingContext dc, double k)
    {
        double a = Math.Atan2(Vel.Y, Vel.X) * 180 / Math.PI; bool left = Vel.X < 0;
        dc.PushTransform(new TranslateTransform(0, -44)); dc.PushTransform(new RotateTransform(left ? a - 180 : a)); dc.PushTransform(new ScaleTransform((left ? -1 : 1) * (0.5 + 0.5 * k), 0.25 + 0.75 * k));
        Geometry far = Shape(true, 50, 0, -40, -8, -26, 6), near = Shape(true, 50, 0, -44, -30, -22, 5), keel = Shape(true, 50, 0, -22, 5, -30, 22);
        foreach (Geometry q in new[] { far, near, keel }) dc.DrawGeometry(null, P(White, 8), q);
        dc.DrawGeometry(B(255, 0xC5D3F5), P(Edge, 2), far); dc.DrawGeometry(B(255, 0xD9E4FC), P(Edge, 2), keel); dc.DrawGeometry(Snow, P(Edge, 2), near);
        foreach (double x in new[] { 1.0, 13 }) { dc.DrawEllipse(Night, null, new Point(x, -7 + x * 0.12), 3.2, 4.2); dc.DrawEllipse(White, null, new Point(x + 1, -8.6 + x * 0.12), 1.1, 1.3); }
        dc.Pop(); dc.Pop(); dc.Pop();
    }
    static readonly double[] Creases = { 27, 24, 28, 25, 29, 24, 27, 26, 23, 28, 25 };
    void Ball(DrawingContext dc)
    {
        double[] p = new double[Creases.Length * 2];
        for (int i = 0; i < Creases.Length; i++) { double a = 2 * Math.PI * i / Creases.Length, r = Creases[i] + Math.Sin(t * 1.7) * 0.8; p[i * 2] = Math.Cos(a) * r * 1.1; p[i * 2 + 1] = -25 + Math.Sin(a) * r * 0.94; }
        Geometry g = Shape(true, p); dc.DrawGeometry(null, P(White, 8), g); dc.DrawGeometry(Fade(Color.FromRgb(255, 255, 255), Color.FromRgb(205, 217, 246)), P(Edge, 2.4), g);
        Pen c = P(Rule, 1.6); foreach (int i in new[] { 0, 3, 5, 8 }) { Point e = new Point(p[i * 2], p[i * 2 + 1]); dc.DrawLine(c, e, new Point(e.X * 0.45, -25 + (e.Y + 25) * 0.5)); }
        dc.DrawGeometry(null, c, Shape(false, -10, -44, 4, -38, 12, -45)); dc.DrawGeometry(null, c, Shape(false, 14, -10, 7, -8, -6, -12));
        Face(dc, 0, -27, 0.8, 11, 1);
    }

    // ---- Comma, the cat -------------------------------------------------------------------------

    static readonly double[] TailComma = { 16, -9, 30, -5, 41, -9, 48, -19, 50, -30, 46, -40, 38, -43, 34, -37 };
    static readonly double[] TailAsk = { 16, -9, 32, -5, 44, -9, 47, -27, 56, -42, 58, -58, 47, -69, 35, -61 };
    static readonly double[] TailBang = { 16, -9, 32, -5, 45, -9, 49, -26, 49, -38, 49, -50, 49, -62, 49, -74 };

    void Cat(DrawingContext dc)
    {
        mouthX = 0; mouthY = -46; badgeX = -32; badgeY = -92;
        Brush fur = Fade(Mix(0x4A5070, 0x9A3A50, flush), Mix(0x1B1E31, 0x5C1428, flush)), dark = new SolidColorBrush(Mix(0x23273D, 0x6B1A30, flush));
        if (lie > 0.5)
        {
            // loaf
            double br = Math.Sin(t * 1.7) * 1.2; Geometry loaf = new EllipseGeometry(new Point(4, -18 - br / 2), 38, 18 + br), hd = new EllipseGeometry(new Point(-16, -25), 24, 19);
            Geometry e1 = Shape(true, -37, -31, -37, -53, -21, -42), e2 = Shape(true, 5, -31, 5, -53, -11, -42); Geometry wrap = Smooth(new double[] { 38, -14, 40, -5, 22, -2, 4, -4, -4, -8 });
            foreach (Geometry g in new[] { loaf, hd, e1, e2 }) dc.DrawGeometry(null, P(White, 9), g); dc.DrawGeometry(null, P(White, 15), wrap);
            dc.DrawGeometry(fur, null, loaf); foreach (Geometry g in new[] { e1, e2 }) dc.DrawGeometry(dark, P(dark, 4), g);
            dc.DrawGeometry(null, P(White, 12.5), wrap); dc.DrawGeometry(null, P(dark, 9.5), wrap); dc.DrawGeometry(fur, null, hd); Whiskers(dc, -16, -20); Face(dc, -16, -26, 0.72, 13, 2);
            return;
        }
        bool leap = Air > 10; double step = Walk != 0 ? Math.Sin(t * 13) * 6 : 0, hop = Walk != 0 ? Math.Abs(Math.Sin(t * 13)) * 2.5 : 0, s = tip * 12;
        dc.PushTransform(new RotateTransform(spin, 0, -70)); dc.PushTransform(new TranslateTransform(0, -hop)); dc.PushTransform(new SkewTransform(-tip * 8, 0));

        double[] q = tail.ToArray(); for (int i = 1; i < q.Length / 2; i++) { q[i * 2] += Math.Sin(t * 2.3 + i * 0.35) * i * 0.55 - tip * i * 2; }
        double fat = Tone == "angry" ? 13 : 9.5; Geometry tg = Smooth(q); Point end = new Point(q[14], q[15]);
        bool curl = Mood != Mood.Thinking && !(Count > 0) && Tone != "angry";
        dc.DrawGeometry(null, P(White, fat + 5.5), tg); if (curl) dc.DrawEllipse(White, null, end, 10.5, 10.5);
        dc.DrawGeometry(null, P(dark, fat), tg); if (curl) dc.DrawEllipse(dark, null, end, 7.8, 7.8);

        double flat = Tone == "angry" ? 6 : 0, tw = blink > 0.08 ? 3 : 0;
        Geometry body = new EllipseGeometry(new Point(0, -25), 25, 24), head = new EllipseGeometry(new Point(s * 0.3, -57), 31, 25);
        Geometry l = Shape(true, -29, -62, -28 - flat, -94 + flat * 1.3 + tw, -7, -79), r = Shape(true, 29, -62, 28 + flat, -94 + flat * 1.3, 7, -79);
        foreach (Geometry g in new[] { body, head }) dc.DrawGeometry(null, P(White, 5.5), g); foreach (Geometry g in new[] { l, r }) dc.DrawGeometry(null, P(White, 10), g);
        dc.DrawGeometry(fur, null, body); dc.DrawEllipse(Cream, null, new Point(0, -21), 13, 15);
        foreach (int k in new[] { -1, 1 })
        {
            Point paw = leap ? new Point(k * 25, -22 - k * 4) : new Point(k * 11 + step * k, -5 - Math.Max(0, step * k) * 0.7);
            if (Mood == Mood.Held) paw = new Point(k * 13, 3 + Math.Sin(t * 8 + k) * 3);
            if (k < 0 && Mood == Mood.Eating) paw = new Point(-30 - 12 * Mouth, -16 - 12 * Math.Sin(t * 22));      // batting the letters in
            if (Mood == Mood.EyesCovered) continue;
            if (leap || Mood == Mood.Held || k < 0 && Mood == Mood.Eating) { dc.DrawLine(P(White, 16), new Point(k * 12, -22), paw); dc.DrawLine(P(dark, 11), new Point(k * 12, -22), paw); }
            dc.DrawEllipse(Cream, P(White, 2), paw, 8.4, 5.8);
        }
        foreach (Geometry g in new[] { l, r }) dc.DrawGeometry(dark, P(dark, 5), g);
        dc.DrawGeometry(EarPink, null, Shape(true, -24, -68, -25 - flat, -86 + flat * 1.3 + tw, -13, -77)); dc.DrawGeometry(EarPink, null, Shape(true, 24, -68, 25 + flat, -86 + flat * 1.3, 13, -77));
        dc.DrawGeometry(fur, null, head); Whiskers(dc, 0, -50); Face(dc, s * 0.3, -59, 0.88, 14.5, 2);
        dc.Pop(); dc.Pop(); dc.Pop();
    }
    static void Whiskers(DrawingContext dc, double x, double y)
    {
        Pen p = P(Whisker, 1.5);
        foreach (int k in new[] { -1, 1 }) foreach (int n in new[] { 0, 1 }) dc.DrawLine(p, new Point(x + k * 16, y + n * 4), new Point(x + k * 37, y - 3 + n * 9));
    }
}
