using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

/// <summary>Where a pet can sit without covering what is being written. Pure geometry in screen pixels; d is the monitor's scale.</summary>
static class Room
{
    public const double Small = 0.62;       // how big a pet is while it sits by a text box

    public static Rect Body(Point feet, double scale, double d) { double s = scale * d; return new Rect(feet.X - 46 * s, feet.Y - 104 * s, 92 * s, 104 * s); }

    /// <summary>What must stay visible. lines: a box per line of text, or null when the app won't say, and then it could be anywhere in the field.</summary>
    public static List<Rect> Taken(Rect field, List<Rect> lines, double d)
    {
        if (field.IsEmpty) return new List<Rect>();
        if (lines == null) { Rect q = field; if (q.Width > 12 * d && q.Height > 12 * d) q.Inflate(-5 * d, -5 * d); return new List<Rect> { q }; }
        return lines.Select(delegate(Rect l) { return new Rect(l.X - 4 * d, l.Y, l.Width + 40 * d, l.Height); }).ToList();      // the next words go to the right
    }
    public static bool Hits(List<Rect> taken, Rect body) { return taken != null && taken.Any(delegate(Rect r) { return r.IntersectsWith(body); }); }

    static bool Tall(Rect f, double d) { return f.Height > 170 * d; }
    /// <summary>Best place first. A tall box has room inside its corner; next to the box covers the least of anything else.</summary>
    public static List<Point> Spots(Rect f, Rect work, double d)
    {
        double floor = Math.Min(f.Bottom, work.Bottom); List<Point> l = new List<Point>();
        if (Tall(f, d)) l.Add(new Point(f.Right - 58 * d, Math.Min(f.Bottom - 12 * d, work.Bottom)));
        l.Add(new Point(f.Right + 36 * d, floor)); l.Add(new Point(f.Left - 36 * d, floor)); l.Add(new Point(f.Right - 44 * d, f.Top + 3 * d)); l.Add(new Point(f.Right - 44 * d, f.Bottom + 68 * d));
        return l;
    }
    /// <summary>Stays with spot "now" while it is free, else the next free one, else -1.</summary>
    public static int Pick(List<Point> spots, List<Rect> taken, Rect work, double d, int now)
    {
        for (int i = 0; i < spots.Count; i++)
        {
            int k = (Math.Max(0, now) + i) % spots.Count; Rect b = Body(spots[k], Small, d);
            if (b.Left >= work.Left && b.Right <= work.Right && b.Top >= work.Top && b.Bottom <= work.Bottom + 1 && !Hits(taken, b)) return k;
        }
        return -1;
    }
    /// <summary>With nowhere free: the corner of a tall box, the top edge of a short one. The pet turns see-through there.</summary>
    public static int Last(Rect f, double d) { return Tall(f, d) ? 0 : 2; }

    public static bool SelfTest()
    {
        Rect work = new Rect(0, 0, 1920, 1040), box = new Rect(400, 300, 800, 400), wide = new Rect(0, 100, 1920, 940), chat = new Rect(500, 900, 700, 40);
        Func<Rect, List<Rect>, int, int> pick = delegate(Rect f, List<Rect> l, int now) { return Pick(Spots(f, work, 1), Taken(f, l, 1), work, 1, now); };
        List<Rect> none = new List<Rect>(), top = new List<Rect> { new Rect(410, 310, 700, 25) }, low = new List<Rect> { new Rect(410, 310, 780, 25), new Rect(410, 640, 700, 25) }, near = new List<Rect> { new Rect(410, 640, 680, 25) }, left = new List<Rect> { new Rect(410, 640, 200, 25) };
        List<Rect> full = Enumerable.Range(0, 37).Select(delegate(int i) { return new Rect(5, 102 + i * 25, 1900, 25); }).ToList();
        return pick(box, none, 0) == 0 && pick(new Rect(-8, -8, 1936, 1066), none, 0) == 0 && pick(box, top, 0) == 0 && pick(box, left, 0) == 0      // the corner is free
            && pick(box, low, 0) == 1 && pick(box, near, 0) == 1                                    // text reached it, or is about to
            && pick(box, left, 1) == 1                                                              // no hopping back and forth
            && pick(box, null, 0) == 1 && pick(chat, none, 0) == 0 && Spots(chat, work, 1)[0].X > chat.Right
            && pick(wide, full, 0) != 0 && pick(new Rect(0, 0, 1920, 1040), full, 0) == -1;       // nowhere left
    }
}
