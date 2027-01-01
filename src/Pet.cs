using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

enum Mood { Idle, Thinking, Found, Happy, Asleep, EyesCovered, Held, Eating }

/// <summary>Springs, moods, face and particles shared by every pet, plus Blot itself: a ring of springs drawn as one ink drop. Other bodies are in Pets.cs.</summary>
partial class PetBody : FrameworkElement
{
    public const double Size = 240, GroundY = 196, R = 38;
    const int N = 44;
    class Bit { public double X, Y, VX, VY, Life, Max, S; public int Kind; public string Text; }   // 0 ink, 1 heart, 2 letter, 3 z, 4 steam, 5 star, 6 tear, 7 click ring

    readonly double[] off = new double[N], vel = new double[N];
    readonly List<Bit> bits = new List<Bit>();
    readonly Random rnd = new Random();
    double squash, squashV, tip, tipV, t, blink, nextBlink = 2, chew, puff, flush;
    public double Scale = 1, Walk, Air;          // Air: how far off the ground, for the shadow
    public Mood Mood = Mood.Idle;
    public string Tone = "neutral";
    public int Count; public double Tick;           // Tick: seconds left to show the all-clear badge
    public double Mouth;                            // 0 closed .. 1 wide open
    public Vector Look;
    public bool Outline = true;
    double sorry; string words = "";                // seconds left to apologise, and what it says
    static readonly string[] Manners = { "Oops, sorry!", "Sorry, my bad!", "After you!", "Excuse me!" };
    public bool Apologising { get { return sorry > 0; } }
    public void Sorry() { words = Manners[rnd.Next(Manners.Length)]; sorry = 2.4; tipV += 5; Bump(3); }

    public PetBody() { Width = Height = Size; }

    static SolidColorBrush B(byte a, uint rgb)
    {
        SolidColorBrush b = new SolidColorBrush(Color.FromArgb(a, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb)); b.Freeze(); return b;
    }
    static Pen P(Brush b, double w) { Pen p = new Pen(b, w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }; p.Freeze(); return p; }
    static Color Mix(uint a, uint b, double k)
    {
        Func<int, byte> ch = delegate(int s) { return (byte)(((a >> s) & 255) * (1 - k) + ((b >> s) & 255) * k); };
        return Color.FromRgb(ch(16), ch(8), ch(0));
    }
    static readonly Brush White = B(255, 0xFFFFFF), Night = B(255, 0x0B1130), Cheek = B(120, 0xFF7C9C), Red = B(255, 0xE2304A), Teal = B(255, 0x0C9A83),
        Heart = B(255, 0xFF5C86), Steam = B(200, 0xD5DAE8), Star = B(255, 0xFFC23D), Tear = B(230, 0x7FD0FF), Shade = B(46, 0x0B1130), Zed = B(255, 0x7C8FD9), Tongue = B(255, 0xFF6F8B), Hand = B(255, 0x6C8BFF);
    static readonly Typeface Bold = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
    static readonly Typeface Serif = new Typeface(new FontFamily("Sitka Text, Georgia"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

    // ---- things that happen to it ----

    public void Bump(double force) { squashV += force; for (int i = 0; i < N; i++) vel[i] += (rnd.NextDouble() - 0.5) * force * 14; }
    public void Splash(int n)
    {
        if (Breed == "cursor") Ring(0, -4);
        for (int i = 0; i < n; i++) bits.Add(new Bit { X = (rnd.NextDouble() - 0.5) * 50, Y = -4, VX = (rnd.NextDouble() - 0.5) * 230, VY = -90 - rnd.NextDouble() * 170, Life = 0.7, Max = 0.7, S = 2 + rnd.NextDouble() * 3.5 });
    }
    void Ring(double x, double y) { foreach (double l in new[] { 0.42, 0.6 }) bits.Add(new Bit { Kind = 7, X = x, Y = y, Life = l, Max = l, S = 34 }); }
    public void Hearts() { for (int i = 0; i < 4; i++) bits.Add(new Bit { Kind = 1, X = (rnd.NextDouble() - 0.5) * 60, Y = -70, VX = (rnd.NextDouble() - 0.5) * 30, VY = -40 - rnd.NextDouble() * 30, Life = 1.2, Max = 1.2, S = 5 + rnd.NextDouble() * 4 }); }
    public void Stars() { for (int i = 0; i < 6; i++) bits.Add(new Bit { Kind = 5, X = (rnd.NextDouble() - 0.5) * 70, Y = -60, VX = (rnd.NextDouble() - 0.5) * 120, VY = -70 - rnd.NextDouble() * 60, Life = 0.9, Max = 0.9, S = 5 + rnd.NextDouble() * 3 }); }
    /// <summary>Letters of the eaten word, starting at fromX (left of Typonom) and drawn into the mouth.</summary>
    public void Letters(string word, double fromX, double width)
    {
        int n = Math.Min(word.Length, 14);
        for (int i = 0; i < n; i++)
            bits.Add(new Bit { Kind = 2, Text = word[i].ToString(), X = Math.Max(-108, fromX + width * (i + 0.5) / n), Y = -14, Life = 0.20 + 0.16 * (n - i) / n, Max = 0.20 + 0.16 * (n - i) / n, S = 15 });
    }
    public void Chew() { chew = 0.55; Bump(3.2); if (Breed == "cursor") Ring(mouthX, mouthY); }

    public void Step(double dt, Vector accel)
    {
        dt = Math.Min(dt, 0.13); t += dt;
        double rest = Mood == Mood.Asleep ? 0.24 + Math.Sin(t * 1.7) * 0.035 : Mood == Mood.Held ? -0.20 : Math.Sin(t * 2.6) * 0.022;
        int sub = (int)Math.Ceiling(dt / 0.012); double h = dt / sub;     // the ring springs blow up on longer steps
        for (int s = 0; s < sub; s++)
        {
            squashV += ((rest - squash) * 260 - squashV * 11) * h; squash += squashV * h;
            tipV += (-tip * 130 - tipV * 6 - accel.X * 0.018) * h; tip += tipV * h;
            for (int i = 0; i < N; i++)
            {
                double a = 2 * Math.PI * i / N;
                double l = off[(i + N - 1) % N], r = off[(i + 1) % N];
                double f = -190 * off[i] - 7 * vel[i] + 420 * (l + r - 2 * off[i]) - (Math.Cos(a) * accel.X + Math.Sin(a) * accel.Y) * 0.05;
                vel[i] += f * h;
            }
            for (int i = 0; i < N; i++) off[i] = Math.Max(-12, Math.Min(12, off[i] + vel[i] * h));
        }
        squash = Math.Max(-0.42, Math.Min(0.5, squash)); tip = Math.Max(-1.1, Math.Min(1.1, tip));
        nextBlink -= dt; if (nextBlink < 0) { blink = 0.15; nextBlink = 1.8 + rnd.NextDouble() * 4; }
        blink = Math.Max(0, blink - dt); chew = Math.Max(0, chew - dt); if (sorry > 1.4 && sorry - dt <= 1.4) tipV -= 5; sorry = Math.Max(0, sorry - dt); Tick = Math.Max(0, Tick - dt);
        StepBreed(dt);
        flush += ((Tone == "angry" && Awake ? 1 : 0) - flush) * Math.Min(1, dt * 3);

        puff -= dt;
        if (puff < 0 && Awake || puff < 0 && Mood == Mood.Asleep)
        {
            puff = 0.9;
            if (Mood == Mood.Asleep) { puff = 1.5; bits.Add(new Bit { Kind = 3, X = 20, Y = -62, VX = 10, VY = -20, Life = 2.2, Max = 2.2, S = 11 }); }
            else if (Tone == "angry") { bits.Add(new Bit { Kind = 4, X = -34, Y = -56, VX = -46, VY = -34, Life = 0.8, Max = 0.8, S = 6 }); bits.Add(new Bit { Kind = 4, X = 34, Y = -56, VX = 46, VY = -34, Life = 0.8, Max = 0.8, S = 6 }); puff = 0.7; }
            else if (Tone == "sad") { bits.Add(new Bit { Kind = 6, X = -17, Y = -32, VY = 26, Life = 0.9, Max = 0.9, S = 3.4 }); puff = 1.4; }
            else if (Tone == "excited") bits.Add(new Bit { Kind = 5, X = (rnd.NextDouble() - 0.5) * 96, Y = -50 - rnd.NextDouble() * 40, VY = -14, Life = 0.8, Max = 0.8, S = 5 });
        }
        for (int i = bits.Count - 1; i >= 0; i--)
        {
            Bit b = bits[i]; b.Life -= dt;
            if (b.Life <= 0 || (b.Kind == 0 && b.Y > 6 && b.VY > 0)) { bits.RemoveAt(i); continue; }
            if (b.Kind == 0) b.VY += 640 * dt;
            b.X += b.VX * dt; b.Y += b.VY * dt;
        }
        InvalidateVisual();
    }
    /// <summary>Nothing left to animate but breathing.</summary>
    public bool Still { get { return bits.Count == 0 && sorry <= 0 && blink <= 0 && chew <= 0 && Tick <= 0 && Math.Abs(squashV) < 0.3 && Math.Abs(tipV) < 0.3; } }
    bool Awake { get { return Mood == Mood.Idle || Mood == Mood.Thinking || Mood == Mood.Found || Mood == Mood.Happy; } }

    // ---- drawing ----

    StreamGeometry Outer(double cy, double sx, double sy)
    {
        Point[] p = new Point[N];
        for (int i = 0; i < N; i++)
        {
            double a = 2 * Math.PI * i / N, d = Math.Abs(Math.IEEERemainder(a - 1.5 * Math.PI, 2 * Math.PI));
            double r = R * (1 + 0.60 * Math.Exp(-d * d / 0.075) + 0.08 * Math.Exp(-d * d / 0.6)) + off[i];
            double x = Math.Cos(a) * r, y = Math.Sin(a) * r;
            if (y > 0) { x *= 1 + 0.10 * y / R; y *= 0.84; }
            double up = Math.Max(0, -y / R - 0.75);
            x += (tip + 0.30) * up * up * 34;                 // the curl at the top trails behind
            y += Math.Abs(tip) * up * up * 6;
            p[i] = new Point(x * sx, cy + y * sy);
        }
        StreamGeometry g = new StreamGeometry();
        using (StreamGeometryContext c = g.Open())
        {
            c.BeginFigure(p[0], true, true);
            for (int i = 0; i < N; i++)
            {
                Point a = p[(i + N - 1) % N], b = p[i], e = p[(i + 1) % N], f = p[(i + 2) % N];
                c.BezierTo(b + (e - a) / 6, e - (f - b) / 6, e, true, true);
            }
        }
        g.Freeze(); return g;
    }
    static Geometry Arc(Point a, Point ctl, Point b)
    {
        StreamGeometry g = new StreamGeometry();
        using (StreamGeometryContext c = g.Open()) { c.BeginFigure(a, false, false); c.QuadraticBezierTo(ctl, b, true, true); }
        g.Freeze(); return g;
    }
    static Geometry HeartShape(double x, double y, double s)
    {
        StreamGeometry g = new StreamGeometry();
        using (StreamGeometryContext c = g.Open())
        {
            c.BeginFigure(new Point(x, y + s), true, true);
            c.BezierTo(new Point(x - s * 1.9, y - s * 0.3), new Point(x - s * 0.8, y - s * 1.5), new Point(x, y - s * 0.4), true, true);
            c.BezierTo(new Point(x + s * 0.8, y - s * 1.5), new Point(x + s * 1.9, y - s * 0.3), new Point(x, y + s), true, true);
        }
        g.Freeze(); return g;
    }
    static Geometry StarShape(double x, double y, double s)
    {
        StreamGeometry g = new StreamGeometry();
        using (StreamGeometryContext c = g.Open())
        {
            c.BeginFigure(new Point(x, y - s), true, true);
            Point o = new Point(x, y);
            foreach (Point q in new[] { new Point(x + s, y), new Point(x, y + s), new Point(x - s, y), new Point(x, y - s) }) c.QuadraticBezierTo(o, q, true, true);
        }
        g.Freeze(); return g;
    }
    static FormattedText Text(string s, Typeface f, double size, Brush b) { return new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, f, size, b, 1.0); }

    protected override void OnRender(DrawingContext dc)
    {
        dc.PushTransform(new TranslateTransform(Size / 2, GroundY));
        dc.PushTransform(new ScaleTransform(Scale, Scale));
        double sy = 1 - squash, sx = 1 / Math.Max(0.5, Math.Sqrt(sy < 0.2 ? 0.2 : sy));
        double sh = Math.Max(0, 1 - Air / 160);
        if (sh > 0 && Mood != Mood.Held) dc.DrawEllipse(Shade, null, new Point(0, 1), 33 * sx * (0.6 + 0.4 * sh), 4.5 * sh);
        foreach (Bit b in bits) if (b.Kind == 0 || b.Kind == 7) Draw(dc, b);      // splashes stay behind the face
        if (Breed == "drop") InkDrop(dc, sx, sy);
        else
        {
            // The rest lie down in their own way, so only the drop melts when asleep.
            double q = squash - lie * 0.24; sy = 1 - q; sx = 1 / Math.Sqrt(Math.Max(0.3, sy));
            dc.PushTransform(new ScaleTransform(sx, sy));
            if (Breed == "cursor") Pointer(dc); else if (Breed == "paper") Paper(dc); else Cat(dc);
            dc.Pop(); mouthY *= sy; badgeY *= sy;
        }
        foreach (Bit b in bits) if (b.Kind != 0 && b.Kind != 7) Draw(dc, b);
        Badge(dc); if (sorry > 0) Bubble(dc);
        dc.Pop(); dc.Pop();
    }

    void InkDrop(DrawingContext dc, double sx, double sy)
    {
        double cy = -R * 0.84 * sy - 5;
        double bob = Walk != 0 ? Math.Abs(Math.Sin(t * 13)) * 3 : 0; cy -= bob;
        mouthX = 0; mouthY = cy + 14; badgeX = 32; badgeY = cy - 34 * sy;
        // feet
        double step = Walk != 0 ? Math.Sin(t * 13) * 7 : 0, dangle = Mood == Mood.Held ? 9 + Math.Sin(t * 9) * 2 : 0;
        Brush foot = new SolidColorBrush(Mix(0x17237A, 0x8C1530, flush));
        if (Mood != Mood.Asleep)
        {
            foreach (int k in new[] { -1, 1 })
            {
                Point fp = new Point(k * 14 * sx + step * k * Math.Sign(Walk == 0 ? 1 : Walk), -3 + dangle - Math.Max(0, step * k) * 0.6);
                if (Outline) dc.DrawEllipse(White, null, fp, 10.5, 7);
                dc.DrawEllipse(foot, null, fp, 8.5, 5);
            }
        }

        Geometry g = Outer(cy, sx, sy);
        if (Outline) dc.DrawGeometry(null, P(B(235, 0xFFFFFF), 5), g);
        RadialGradientBrush ink = new RadialGradientBrush { GradientOrigin = new Point(0.36, 0.42), Center = new Point(0.45, 0.55), RadiusX = 0.68, RadiusY = 0.62 };
        ink.GradientStops.Add(new GradientStop(Mix(0x5B7BFF, 0xFF6A6A, flush), 0));
        ink.GradientStops.Add(new GradientStop(Mix(0x2F4BD0, 0xD42F48, flush), 0.45));
        ink.GradientStops.Add(new GradientStop(Mix(0x151F72, 0x7C1230, flush), 1));
        dc.DrawGeometry(ink, null, g);
        // wet gloss
        dc.PushTransform(new RotateTransform(-32, -17 * sx, cy - 20 * sy));
        dc.DrawEllipse(B(120, 0xFFFFFF), null, new Point(-17 * sx, cy - 20 * sy), 8, 4);
        dc.Pop();
        dc.DrawEllipse(B(150, 0xFFFFFF), null, new Point(-26 * sx, cy - 7 * sy), 2.2, 2.6);

        dc.PushTransform(new ScaleTransform(1, Math.Max(0.8, Math.Min(1.1, sy)), 0, cy)); Face(dc, 0, cy - 1, 1, 13.5 * sx, 0); dc.Pop();
    }

    /// <summary>x, y: between the eyes. ex: half the distance between them. style: 0 round white eyes, 1 ink dots for pale bodies, 2 cat.</summary>
    void Face(DrawingContext dc, double x, double y, double s, double ex, int style)
    {
        dc.PushTransform(new TranslateTransform(x, y)); dc.PushTransform(new ScaleTransform(s, s)); ex /= s;
        Brush ink = style == 1 ? Night : White;
        Pen line = P(ink, 2.8);
        bool closed = blink > 0 || chew > 0 && Mood == Mood.Eating;
        Vector lk = Look; if (lk.Length > 1) lk.Normalize();

        if (Tone == "friendly" || Mood == Mood.Happy || sorry > 0) foreach (int k in new[] { -1, 1 }) dc.DrawEllipse(Cheek, null, new Point(k * (ex + 10.5), 11), 6, 3.6);

        foreach (int k in new[] { -1, 1 })
        {
            Point c = new Point(k * ex, 0);
            if (Mood == Mood.EyesCovered) continue;
            if (Mood == Mood.Asleep) { dc.DrawGeometry(null, line, Arc(new Point(c.X - 7, 0), new Point(c.X, 7), new Point(c.X + 7, 0))); continue; }
            if (Mood == Mood.Happy) { dc.DrawGeometry(null, line, Arc(new Point(c.X - 7, 3), new Point(c.X, -10), new Point(c.X + 7, 3))); continue; }
            if (closed) { dc.DrawLine(line, new Point(c.X - 7, 0), new Point(c.X + 7, 0)); continue; }
            bool wide = Mood == Mood.Held || Mood == Mood.Eating; double big = wide ? 1.15 : 1;
            if (style == 1)
            {
                Point e = c + new Vector(lk.X * 3, lk.Y * 3.4);
                dc.DrawEllipse(Night, null, e, 5.6 * big, 8 * big); dc.DrawEllipse(White, null, e + new Vector(-1.6, -3), 2, 2.5);
            }
            else if (style == 2)
            {
                dc.DrawEllipse(Amber, null, c, 9.8 * big, 10.6 * big);
                // Pupils narrow to slits when bored and go round when there is prey.
                double pw = wide || Mood == Mood.Thinking || Count > 0 ? 6.4 : 3.1;
                Point e = c + new Vector(lk.X * (9 - pw) * 0.7, lk.Y * 2.4); dc.DrawEllipse(Night, null, e, pw, 8.4); dc.DrawEllipse(White, null, e + new Vector(-1.4, -3.4), 1.9, 2.1);
            }
            else
            {
                dc.DrawEllipse(White, null, c, 9.6 * big, 11.6 * big);
                Point pu = c + new Vector(lk.X * 4.2, lk.Y * 5); double pr = Mood == Mood.Held ? 4 : 5.8;
                dc.DrawEllipse(Night, null, pu, pr, pr * 1.08); dc.DrawEllipse(White, null, pu + new Vector(-1.8, -2.2), 1.9, 1.9);
            }
            Brush brow = style == 2 ? Cream : Night;
            if (Tone == "angry") dc.DrawLine(P(brow, 4), new Point(c.X - k * 9, -7), new Point(c.X + k * 9, -14));
            else if (Tone == "worried" || Tone == "sad" || sorry > 0) dc.DrawLine(P(brow, 3), new Point(c.X - k * 7, -16), new Point(c.X + k * 8, -12));
            else if (Tone == "confident") dc.DrawLine(P(brow, 3.4), new Point(c.X - 8, k > 0 ? -17 : -11), new Point(c.X + 8, k > 0 ? -15 : -11));
        }

        double my = 15;
        if (style == 2 && Mouth < 0.02) dc.DrawEllipse(EarPink, null, new Point(0, 9), 3.4, 2.4);
        if (Mouth > 0.02)
        {
            double w = 6 + 13 * Mouth, h = 2 + 15 * Mouth;
            dc.DrawEllipse(Night, P(White, 1.6), new Point(0, my + 1), w, h);
            dc.PushClip(new EllipseGeometry(new Point(0, my + 1), w - 1, h - 1));
            dc.DrawEllipse(Tongue, null, new Point(0, my + h * 0.95), w * 0.75, h * 0.6);
            dc.Pop();
        }
        else if (chew > 0) dc.DrawEllipse(style == 2 ? White : Night, null, new Point(Math.Sin(t * 34) * 3, my), 6, 2 + Math.Abs(Math.Sin(t * 34)) * 3);
        else if (Mood == Mood.Asleep) dc.DrawEllipse(style == 2 ? White : Night, null, new Point(0, my), 3, 2.4 + Math.Sin(t * 1.7));
        else if (Mood == Mood.Held) dc.DrawEllipse(Night, style == 2 ? P(White, 1.4) : null, new Point(0, my + 1), 4.5, 6);
        else if (Mood == Mood.EyesCovered) dc.DrawLine(line, new Point(-4, my + 3), new Point(4, my + 3));
        else if (Tone == "angry" || Tone == "sad" || Tone == "worried") dc.DrawGeometry(null, line, Arc(new Point(-6, my + 4), new Point(0, my - 4), new Point(6, my + 4)));
        else if (Tone == "confident") dc.DrawGeometry(null, line, Arc(new Point(-5, my + 1), new Point(4, my + 6), new Point(9, my - 3)));
        else if (style == 2) { Pen w = P(White, 2.2); foreach (int k in new[] { -1, 1 }) dc.DrawGeometry(null, w, Arc(new Point(0, my - 3), new Point(k * 3.5, my + 4.5), new Point(k * 7.5, my - 1))); }
        else { double w = Mood == Mood.Happy || Tone == "excited" ? 9 : 6; dc.DrawGeometry(null, line, Arc(new Point(-w, my - 1), new Point(0, my + w), new Point(w, my - 1))); }

        if (Tone == "worried" && Awake) dc.DrawEllipse(Tear, null, new Point(ex + 17, -14 + Math.Sin(t * 4) * 2), 3, 4.6);
        if (Tone == "formal" && Awake)
        {
            double by = my + 12;
            dc.DrawGeometry(Red, P(Red, 2), Shape(true, -11, by - 6, 11, by + 6, 11, by - 6, -11, by + 6)); dc.DrawEllipse(Red, P(White, 1), new Point(0, by), 3.2, 3.2);
        }
        if (Mood == Mood.EyesCovered)
        {
            // Arms come up from the sides and both palms press flat over the eyes.
            Brush hand = style == 0 ? Hand : style == 1 ? Snow : Cream, edge = style == 1 ? Night : White; double span = Math.Min(ex, 13);
            foreach (int k in new[] { -1, 1 })
            {
                Point palm = new Point(k * span * 0.92, -1), elbow = new Point(k * (span + 32), 15), side = new Point(k * (span + 16), 25);
                Geometry arm = Arc(side, elbow, palm);
                dc.DrawGeometry(null, P(edge, 14), arm); dc.DrawEllipse(edge, null, palm, 13.4, 14.4);
                dc.DrawGeometry(null, P(style == 2 ? (Brush)B(255, 0x23273D) : hand, 10), arm); dc.DrawEllipse(hand, null, palm, 11.2, 12.2);
                foreach (int n in new[] { -1, 1 }) dc.DrawLine(P(B(150, 0x1B2A8C), 1.8), new Point(palm.X + n * 3.6, palm.Y - 10), new Point(palm.X + n * 3.2, palm.Y - 2));
            }
        }
        if (Mood == Mood.Thinking && style == 0)
        {
            Point m = new Point(ex + Math.Sin(t * 2.4) * 5 - 3, Math.Cos(t * 2.4) * 3);
            dc.DrawLine(P(White, 8), m + new Vector(12, 12), m + new Vector(25, 25));
            dc.DrawLine(P(B(255, 0xE8A21C), 5), m + new Vector(12, 12), m + new Vector(25, 25));
            dc.DrawEllipse(B(255, 0xF4F8FF), P(White, 8), m, 16, 16);
            dc.DrawEllipse(B(255, 0xF4F8FF), P(B(255, 0xE8A21C), 4), m, 16, 16);
            dc.DrawEllipse(Night, null, m + new Vector(lk.X * 4, lk.Y * 4), 9.5, 10);
            dc.DrawEllipse(White, null, m + new Vector(lk.X * 4 - 3.4, lk.Y * 4 - 4), 3.2, 3.2);
        }
        dc.Pop(); dc.Pop();
    }

    void Bubble(DrawingContext dc)
    {
        double z = Math.Min(1, (2.4 - sorry) * 7) / Scale;
        FormattedText f = Text(words, Serif, 13, Night); double w = f.Width + 20, h = 25;
        dc.PushOpacity(Math.Min(1, sorry * 3)); dc.PushTransform(new TranslateTransform(0, -106)); dc.PushTransform(new ScaleTransform(z, z));
        Geometry b = Geometry.Combine(new RectangleGeometry(new Rect(-w / 2, -h - 7, w, h), 12, 12), Shape(true, -5, -9, 5, -9, 0, 0), GeometryCombineMode.Union, null);
        dc.DrawGeometry(White, P(B(255, 0xC9D2F2), 1.4), b); dc.DrawText(f, new Point(-f.Width / 2, -h - 7 + (h - f.Height) / 2));
        dc.Pop(); dc.Pop(); dc.Pop();
    }
    void Badge(DrawingContext dc)
    {
        Point c = new Point(badgeX, badgeY);
        if (Mood == Mood.Asleep || Mood == Mood.EyesCovered || Mood == Mood.Held || Mood == Mood.Eating) return;
        if (Count > 0)
        {
            FormattedText f = Text(Count > 99 ? "99+" : Count.ToString(), Bold, 15, White);
            double w = Math.Max(22, f.Width + 12);
            dc.DrawRoundedRectangle(Red, P(White, 2.4), new Rect(c.X - w / 2, c.Y - 11, w, 22), 11, 11);
            dc.DrawText(f, new Point(c.X - f.Width / 2, c.Y - f.Height / 2));
        }
        else if (Tick > 0)
        {
            dc.PushOpacity(Math.Min(1, Tick * 2));
            dc.DrawEllipse(Teal, P(White, 2.4), c, 11, 11);
            dc.DrawLine(P(White, 2.8), new Point(c.X - 5, c.Y), new Point(c.X - 1.5, c.Y + 4)); dc.DrawLine(P(White, 2.8), new Point(c.X - 1.5, c.Y + 4), new Point(c.X + 5, c.Y - 4));
            dc.Pop();
        }
    }

    void Draw(DrawingContext dc, Bit b)
    {
        double k = b.Life / b.Max;
        if (b.Kind == 2)
        {
            double q = (1 - k) * (1 - k), x = b.X + (mouthX - b.X) * q, y = b.Y + (mouthY - b.Y) * q - Math.Sin((1 - k) * Math.PI) * 18;
            if (Breed == "cursor")
            {
                // A selected word being dragged: upright, white on blue.
                FormattedText h = Text(b.Text, Serif, b.S, White); double z = 0.4 + 0.6 * k;
                dc.PushTransform(new TranslateTransform(x, y)); dc.PushTransform(new ScaleTransform(z, z)); dc.DrawRectangle(Sel, null, new Rect(-h.Width / 2 - 1.5, -h.Height / 2, h.Width + 3, h.Height)); dc.DrawText(h, new Point(-h.Width / 2, -h.Height / 2)); dc.Pop(); dc.Pop();
                return;
            }
            dc.PushTransform(new TranslateTransform(x, y)); dc.PushTransform(new RotateTransform((1 - k) * 200)); dc.PushTransform(new ScaleTransform(0.35 + 0.65 * k, 0.35 + 0.65 * k));
            FormattedText f = Text(b.Text, Serif, b.S, Red); dc.DrawText(f, new Point(-f.Width / 2, -f.Height / 2));
            dc.Pop(); dc.Pop(); dc.Pop(); return;
        }
        dc.PushOpacity(Math.Min(1, k * 2));
        if (b.Kind == 0)
        {
            if (Breed == "drop") dc.DrawEllipse(B(255, 0x2F4BD0), null, new Point(b.X, b.Y), b.S, b.S * 1.15);
            else if (Breed == "cat") dc.DrawEllipse(Dust, null, new Point(b.X, b.Y * 0.4), b.S * (2.2 - k), b.S * (2.2 - k));
            else
            {
                dc.PushTransform(new RotateTransform(Breed == "paper" ? k * 400 + b.S * 90 : 0, b.X, b.Y));
                dc.DrawRectangle(Breed == "paper" ? Snow : Blue, Breed == "paper" ? P(Edge, 1.2) : null, new Rect(b.X - b.S, b.Y - b.S, b.S * 2, b.S * (Breed == "paper" ? 1.3 : 2))); dc.Pop();
            }
        }
        else if (b.Kind == 7) dc.DrawEllipse(null, P(Blue, 1 + 3 * k), new Point(b.X, b.Y), b.S * (1 - k * k) * (1.5 - b.Max), b.S * (1 - k * k) * (b.Y > -10 ? 0.34 : 1) * (1.5 - b.Max));
        else if (b.Kind == 1) dc.DrawGeometry(Heart, P(White, 1.6), HeartShape(b.X, b.Y, b.S));
        else if (b.Kind == 3) { FormattedText f = Text("z", Bold, b.S + (1 - k) * 9, Zed); dc.DrawText(f, new Point(b.X + Math.Sin(k * 7) * 4, b.Y - 10)); }
        else if (b.Kind == 4) dc.DrawEllipse(Steam, null, new Point(b.X, b.Y), b.S * (1.6 - k), b.S * (1.6 - k));
        else if (b.Kind == 5) dc.DrawGeometry(Star, P(White, 1), StarShape(b.X, b.Y, b.S));
        else if (b.Kind == 6) dc.DrawEllipse(Tear, null, new Point(b.X, b.Y), b.S, b.S * 1.3);
        dc.Pop();
    }
}

/// <summary>Petting cheers up an angry, sad or worried pet. It has made its peace with those paragraphs; only new ones, or a good bit added to them, upset it again.</summary>
class Comfort
{
    readonly HashSet<string> known = new HashSet<string>(); string app; Rect field;
    static bool Upset(View v) { return v.Sight == Sight.Watching && (v.Tone == "angry" || v.Tone == "sad" || v.Tone == "worried"); }
    static bool Alike(string p, string q)
    {
        string[] a = p.Split(' '), b = q.Split(' ');
        return p.Length <= q.Length + 20 && a.Count(delegate(string w) { return b.Contains(w); }) * 2 >= a.Length;
    }
    public void Pet(View v)
    {
        if (!Upset(v)) return;
        if (known.Count > 200) known.Clear();
        known.UnionWith(v.Felt); app = v.App; field = v.Field;
        known.UnionWith(Ink.Paragraphs(v.Text).Select(delegate(KeyValuePair<int, string> p) { return p.Value; }));      // also what it hasn't finished reading
    }
    public string Feel(View v)
    {
        if (v.Sight != Sight.Watching) return "neutral";
        if (v.Text.Trim().Length < 6 && v.App == app && v.Field.IntersectsWith(field)) known.Clear();        // that box was emptied, or typed over: a fresh start
        // An edited paragraph replaces one it knew. One that sits beside those is new.
        if (!Upset(v) || !v.Felt.All(delegate(string p) { return known.Any(delegate(string q) { return p == q || !v.Felt.Contains(q) && Alike(p, q); }); })) return v.Tone;
        app = v.App; field = v.Field; return "neutral";
    }
    public static bool SelfTest()
    {
        const string cross = "This is unacceptable. I want my money back!";
        Rect body = new Rect(0, 100, 500, 300), subject = new Rect(0, 50, 500, 30);
        Func<string, Rect, string[], View> see = delegate(string tone, Rect f, string[] felt) { return new View { Sight = Sight.Watching, App = "mail", Tone = tone, Field = f, Felt = felt.ToList(), Text = string.Join("\n", felt) }; };
        Func<string[], View> angry = delegate(string[] felt) { return see("angry", body, felt); };
        Comfort c = new Comfort(); View first = angry(new[] { cross, "You never answer my emails." });
        bool ok = c.Feel(first) == "angry"; c.Pet(first);
        ok &= c.Feel(first) == "neutral" && c.Feel(angry(new[] { cross })) == "neutral";                                                    // the same words, or fewer
        ok &= c.Feel(angry(new[] { "This is unacceptable. I want all my money back!" })) == "neutral";                                      // a small fix
        ok &= c.Feel(see("neutral", subject, new string[0])) == "neutral" && c.Feel(new View()) == "neutral" && c.Feel(first) == "neutral"; // a look at another box or window
        ok &= c.Feel(angry(new[] { cross, "Your staff were rude and useless." })) == "angry" && c.Feel(angry(new[] { cross + " Your staff were rude and useless." })) == "angry";      // more of it
        ok &= c.Feel(angry(new[] { cross, "This is unacceptable." })) == "angry";                                                           // new, though it sounds the same
        View late = angry(new[] { cross }); late.Text += " Your staff were rude and useless."; Comfort e = new Comfort(); e.Pet(late); ok &= e.Feel(angry(new[] { late.Text })) == "neutral";      // petted before it had read it all
        View over = see("neutral", body, new string[0]); over.Text = "Y"; e.Feel(over); ok &= e.Feel(late) == "angry";                      // typed over
        c.Feel(see("neutral", body, new string[0])); ok &= c.Feel(first) == "angry";                                                        // the box was emptied in between
        View kind = see("friendly", body, new[] { "Thank you so much!" }); c.Pet(kind); return ok && c.Feel(kind) == "friendly";             // good moods survive petting
    }
}

/// <summary>Moves the body around the desktop. All positions are physical pixels of the point under its feet.</summary>
class PetWindow : Window
{
    public readonly PetBody Body = new PetBody();
    enum Way { Stand, Hop, Walk, Fall, Drag }
    Way way = Way.Stand;
    readonly DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Render);
    readonly Stopwatch clock = Stopwatch.StartNew();
    readonly Random rnd = new Random();
    double last, dpi = 1;
    Point at, from, to; Vector v, lastV; double hopT, hopFor, hopArc, crouch;
    Point? perch; string restIn;
    List<Rect> taken; int spot; string spotApp = ""; Rect spotFor; double manners;        // where the text is, which place by the box it has, and when it last apologised
    double stay, wander = 9, happy, petted; readonly Comfort comfort = new Comfort();
    Point grab, pressAt; bool pressed; Point lastCursor;
    Action onLand;
    View view = new View();
    public Point? Interest;             // something on screen worth looking at
    public bool Follow = true, Thinking;
    public event Action Clicked; public event Action<Point> MenuWanted;
    /// <summary>The part of the screen it lives in. Its feet and outline reach up to 9 below the line it stands on, so that line sits a little above the taskbar.</summary>
    static Rect Ground(Point p) { Rect w = Native.WorkArea(p); w.Height -= 10 * Native.Dpi(p); return w; }
    static bool Calm { get { return !SystemParameters.ClientAreaAnimation; } }

    public PetWindow()
    {
        Title = "Typonom"; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = null; ShowInTaskbar = false; ShowActivated = false; Topmost = true;
        ResizeMode = ResizeMode.NoResize; Width = Height = PetBody.Size; Content = Body; UseLayoutRounding = false; Cursor = Cursors.Hand;
        Native.Float(this, false, false);
        Rect w = Ground(new Point(10, 10));
        at = new Point(w.Right - 150, w.Top + w.Height * 0.35); way = Way.Fall;     // drops in
        MouseLeftButtonDown += delegate { pressed = true; pressAt = Native.Cursor(); grab = new Point(at.X - pressAt.X, at.Y - pressAt.Y); CaptureMouse(); };
        MouseLeftButtonUp += delegate { Release(true); };
        LostMouseCapture += delegate { Release(false); };
        MouseRightButtonUp += delegate { if (MenuWanted != null) MenuWanted(Native.Cursor()); };
        MouseMove += delegate(object s, MouseEventArgs e)
        {
            Point c = Native.Cursor();
            if (!pressed) { petted += (c - lastCursor).Length / dpi; if (petted > 420) { petted = 0; comfort.Pet(view); Body.Tone = comfort.Feel(view); Cheer(); Body.Hearts(); } }
        };
        MouseLeave += delegate { petted = 0; };
        timer.Tick += delegate { Frame(); }; timer.Interval = TimeSpan.FromMilliseconds(16); timer.Start();
        Place();
    }

    void Release(bool click)
    {
        if (!pressed) return;
        pressed = false; ReleaseMouseCapture();
        if (way == Way.Drag) { way = Way.Fall; v = lastV; if (v.Length > 3800) v *= 3800 / v.Length; perch = null; restIn = view.App; Body.Bump(2); }
        else if (click && Clicked != null) Clicked();
    }

    public Point Feet { get { return at; } }
    /// <summary>Where cards and speech should point to.</summary>
    public Rect Bounds { get { double s = Body.Scale * dpi; return new Rect(at.X - 42 * s, at.Y - 98 * s, 84 * s, 98 * s); } }
    /// <summary>Swaps the character: the new one drops in from above.</summary>
    public void Become(string breed)
    {
        if (Body.Breed == breed) return;
        Body.Breed = breed; onLand = null; perch = null; stay = 0; restIn = null;
        if (!Calm) { at = new Point(at.X, at.Y - 170 * dpi); v = new Vector(); way = Way.Fall; }
        Cheer(); Body.Stars();
    }
    public void Cheer() { happy = 1.4; if (way == Way.Stand && !Calm) Body.Bump(-4.5); }

    public void React(View nv)
    {
        bool wasDirty = view.Issues.Count > 0;
        if (nv.App != view.App) restIn = null;
        if (nv.Clean && !view.Clean && nv.Sight == Sight.Watching) { Body.Tick = 2.2; if (wasDirty) Cheer(); }
        view = nv;
        Body.Count = nv.Issues.Count; Body.Tone = comfort.Feel(nv);
        perch = null; taken = null;
        if (nv.Sight != Sight.Watching || nv.Field.IsEmpty) return;
        Rect f = nv.Field; Point mid = new Point(f.X + f.Width / 2, f.Y + f.Height / 2); double d = Native.Dpi(mid); Rect w = Ground(mid);
        taken = Room.Taken(f, nv.Lines, d);
        if (!Follow || restIn == nv.App) return;
        bool other = spotApp != nv.App || Math.Abs(f.X - spotFor.X) + Math.Abs(f.Y - spotFor.Y) + Math.Abs(f.Width - spotFor.Width) > 60 * d;
        if (other || nv.Text.Trim().Length == 0) spot = 0;
        spotApp = nv.App; spotFor = f;
        List<Point> spots = Room.Spots(f, w, d); int pick = Room.Pick(spots, taken, w, d, spot); bool full = pick < 0;
        if (full) pick = Room.Last(f, d);
        // It was sitting where the words are going: get out of the way, politely.
        if (!other && !full && pick != spot && way == Way.Stand && (at - spots[Math.Min(spot, spots.Count - 1)]).Length < 20 * d) Sorry();
        spot = pick; Point p = spots[pick];
        perch = new Point(Math.Max(w.Left + 40 * d, Math.Min(w.Right - 32 * d, p.X)), Math.Max(w.Top + 68 * d, Math.Min(w.Bottom, p.Y)));
    }
    void Sorry() { double now = clock.Elapsed.TotalSeconds; if (now < manners) return; manners = now + 30; Body.Sorry(); }

    /// <summary>Hop next to a word, eat it, and call back at the bite.</summary>
    public void Eat(Rect word, string letters, Action bite)
    {
        double d = Native.Dpi(word.TopLeft), s = 0.62;
        Point spot = new Point(word.Right + 30 * s * d + 6 * d, word.Bottom + 5 * d);
        Action chomp = delegate
        {
            Body.Mood = Mood.Eating; stay = 0.9;
            Body.Letters(letters, -(word.Width / d + 36 * s) / s, word.Width / d / s);
            DispatcherTimer open = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(16) };
            double t0 = clock.Elapsed.TotalSeconds; bool bitten = false;
            open.Tick += delegate
            {
                double e = clock.Elapsed.TotalSeconds - t0;
                Body.Mouth = e < 0.10 ? e / 0.10 : e < 0.30 ? 1 : Math.Max(0, 1 - (e - 0.30) / 0.07);
                if (e > 0.33 && !bitten) { bitten = true; Body.Chew(); bite(); }
                if (e > 0.40) { open.Stop(); Body.Mouth = 0; }
            };
            open.Start();
        };
        Body.Scale = s;
        if (Calm || (at - spot).Length < 6) { at = spot; Place(); chomp(); } else Hop(spot, chomp, true);
        stay = 3;       // don't wander off mid-meal; chomp shortens this
    }

    void Hop(Point p, Action land, bool quick)
    {
        if (Calm) { at = p; way = Way.Stand; Place(); if (land != null) land(); return; }
        double dist = (p - at).Length;
        from = at; to = p; hopT = 0; onLand = land; crouch = quick ? 0.03 : 0.10; way = Way.Hop;
        hopFor = Math.Max(0.20, Math.Min(quick ? 0.36 : 0.62, dist / (1500 * dpi))); hopArc = Math.Max(24 * dpi, Math.Min(190 * dpi, dist * 0.28));
        Body.Bump(quick ? 3 : 5.5);
    }

    void Frame()
    {
        double now = clock.Elapsed.TotalSeconds, dt = Math.Min(0.13, now - last); last = now;
        if (dt <= 0) return;
        Point cur = Native.Cursor(); Vector before = v;
        int idleMs = Native.IdleMs();
        stay -= dt; happy -= dt; petted = Math.Max(0, petted - dt * 120);

        if (pressed && onLand == null && way != Way.Drag && (cur - pressAt).Length > 5 * dpi) { way = Way.Drag; onLand = null; Body.Mouth = 0; }
        Rect wa = Ground(new Point(at.X, at.Y - 10)); dpi = Native.Dpi(at);
        Point prev = at;

        if (way == Way.Drag) { at = new Point(cur.X + grab.X, cur.Y + grab.Y); v = (at - prev) / dt; lastV = lastV * 0.6 + v * 0.4; }
        else if (way == Way.Hop)
        {
            if (crouch > 0) crouch -= dt;
            else
            {
                hopT = Math.Min(1, hopT + dt / hopFor);
                double e = hopT * hopT * (3 - 2 * hopT);
                at = new Point(from.X + (to.X - from.X) * e, from.Y + (to.Y - from.Y) * e - Math.Sin(hopT * Math.PI) * hopArc);
                Body.Air = Math.Sin(hopT * Math.PI) * hopArc / dpi;
                v = (at - prev) / dt;
                if (hopT >= 1) { way = Way.Stand; Body.Air = 0; Body.Bump(5.5); Body.Splash(5); Action l = onLand; onLand = null; if (l != null) l(); }
            }
        }
        else if (way == Way.Fall)
        {
            v.Y += 3000 * dpi * dt; at += v * dt;
            double lo = wa.Left + 36 * dpi, hi = wa.Right - 36 * dpi;
            // Bounce off the outer edge only; an adjacent monitor is open air.
            if (at.X < lo && Ground(new Point(wa.Left - 20, at.Y - 10)) == wa) { at.X = lo; v.X = Math.Abs(v.X) * 0.55; Body.Bump(3); }
            if (at.X > hi && Ground(new Point(wa.Right + 20, at.Y - 10)) == wa) { at.X = hi; v.X = -Math.Abs(v.X) * 0.55; Body.Bump(3); }
            Body.Air = Math.Max(0, (wa.Bottom - at.Y) / dpi);
            if (at.Y >= wa.Bottom)
            {
                at.Y = wa.Bottom; double hit = v.Y; Body.Bump(Math.Min(11, hit / 260 / dpi)); if (hit > 500 * dpi) Body.Splash(9);
                v = new Vector(v.X * 0.55, hit > 700 * dpi ? -hit * 0.34 : 0);
                if (v.Y == 0) { way = Way.Stand; v = new Vector(); }
                Body.Air = 0;
            }
        }
        else if (way == Way.Walk)
        {
            double dir = Math.Sign(to.X - at.X); at.X += dir * 62 * dpi * dt; Body.Walk = dir; v = new Vector();
            if (Math.Abs(to.X - at.X) < 3 * dpi || perch != null) { way = Way.Stand; Body.Walk = 0; }
        }
        else v = new Vector();

        if (way == Way.Stand && stay <= 0)
        {
            if (perch != null)
            {
                Vector gap = perch.Value - at;
                if (gap.Length > 46 * dpi) Hop(perch.Value, null, false); else if (gap.Length > 0.7) at += gap * Math.Min(1, dt * 14);
            }
            else if (at.Y < wa.Bottom - 2) { way = Way.Fall; v = new Vector(); }     // nothing to sit on any more
            else if (at.Y > wa.Bottom + 2) at.Y = wa.Bottom;
            else if (Room.Hits(taken, Room.Body(at, Body.Scale, dpi)))
            {
                // On the ground in front of the text: step to one side, if there is one.
                foreach (double x in new[] { Beside(1), Beside(-1) })
                {
                    Point g = new Point(x, at.Y); Rect b = Room.Body(g, 1, dpi);
                    if (b.Left < wa.Left || b.Right > wa.Right || Room.Hits(taken, b)) continue;
                    Sorry(); Hop(g, null, false); break;
                }
            }
            else if (!Calm && idleMs > 3000 && idleMs < 60000 && (wander -= dt) < 0)       // only strolls while the user pauses
            {
                wander = 14 + rnd.NextDouble() * 22;
                double x = Math.Max(wa.Left + 60 * dpi, Math.Min(wa.Right - 60 * dpi, at.X + (rnd.NextDouble() - 0.5) * 520 * dpi));
                to = new Point(x, at.Y); Rect path = Room.Body(at, 1, dpi); path.Union(Room.Body(to, 1, dpi)); if (!Room.Hits(taken, path)) way = Way.Walk;
            }
        }
        if (way != Way.Walk) Body.Walk = 0;
        double want = perch != null || stay > 0 && Body.Scale < 0.8 ? Room.Small : 1;
        Body.Scale += (want - Body.Scale) * Math.Min(1, dt * 9);

        if (way == Way.Drag) Body.Mood = Mood.Held;
        else if (Body.Mood == Mood.Eating && stay > 0) { }
        else if (view.Sight == Sight.LookingAway || Covered) Body.Mood = Mood.EyesCovered;
        else if (happy > 0) Body.Mood = Mood.Happy;
        else if (view.Checking || Thinking) Body.Mood = Mood.Thinking;
        else if (idleMs > 75000) Body.Mood = Mood.Asleep;
        else Body.Mood = view.Issues.Count > 0 ? Mood.Found : Mood.Idle;

        Point face = new Point(at.X, at.Y - 40 * dpi * Body.Scale), target = Interest ?? cur;
        Vector look = (target - face) / (130 * dpi); if (look.Length > 1) look.Normalize();
        Body.Look += (look - Body.Look) * Math.Min(1, dt * 10);
        lastCursor = cur;

        Vector acc = way == Way.Stand || way == Way.Walk ? new Vector() : (v - before) / dt / dpi;
        if (acc.Length > 9000) acc *= 9000 / acc.Length;
        Body.Vel = v / dpi;
        Body.Step(dt, acc);
        if (at != prev || placed != at) Place();
        // A pet is on screen all day, so it only gets the frames it needs: it costs about 3 ms each.
        // Nowhere to go: turn see-through while the user types.
        double seen = idleMs < 2500 && way != Way.Drag && way != Way.Hop && stay <= 0 && Room.Hits(taken, Room.Body(at, Body.Scale, dpi)) ? 0.18 : 1;
        if (Math.Abs(seen - Opacity) > 0.01) Opacity += (seen - Opacity) * Math.Min(1, dt * 12); else if (Opacity != seen) Opacity = seen;
        bool fast = way == Way.Hop || way == Way.Fall || way == Way.Drag || happy > 0 || stay > 0;
        bool some = way == Way.Walk || Body.Mood == Mood.Thinking || !Body.Still || Opacity != seen || (look - Body.Look).Length > 0.08 || perch != null && (perch.Value - at).Length > 1;
        timer.Interval = TimeSpan.FromMilliseconds(fast ? 15 : Body.Mood == Mood.Asleep ? 120 : some ? 33 : 90);
    }
    double Beside(int side) { Rect f = view.Field; return side > 0 ? f.Right + 60 * dpi : f.Left - 60 * dpi; }
    public bool Covered;        // paused: hands over the eyes
    Point placed;
    void Place() { placed = at; Native.Move(this, at.X - PetBody.Size / 2 * dpi, at.Y - PetBody.GroundY * dpi); }
}
