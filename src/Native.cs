using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

static class Native
{
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] struct MONITORINFO { public int cbSize; public RECT rcMonitor, rcWork; public uint dwFlags; }
    [StructLayout(LayoutKind.Sequential)] struct LASTINPUTINFO { public uint cbSize, dwTime; }
    // x64 layout: INPUT is 40 bytes because its union also holds MOUSEINPUT.
    [StructLayout(LayoutKind.Sequential)] struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr dwExtraInfo; }
    [StructLayout(LayoutKind.Sequential)] struct INPUT { public uint type; public KEYBDINPUT ki; public long pad; }

    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
    [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint flags);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] static extern IntPtr GetWindowLongPtr(IntPtr h, int i);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] static extern IntPtr SetWindowLongPtr(IntPtr h, int i, IntPtr v);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(POINT p, uint flags);
    [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr m, ref MONITORINFO mi);
    [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr m, int type, out uint x, out uint y);
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUTINFO i);
    [DllImport("user32.dll", SetLastError = true)] static extern uint SendInput(uint n, INPUT[] inputs, int size);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
    [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint vk);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);

    const uint SWP_NOSIZE = 1, SWP_NOMOVE = 2, SWP_NOACTIVATE = 0x10;
    static readonly IntPtr TOPMOST = new IntPtr(-1);

    /// <summary>Makes a WPF window float above everything without ever stealing focus.</summary>
    public static void Float(Window w, bool clickThrough, bool canActivate)
    {
        IntPtr h = new WindowInteropHelper(w).EnsureHandle();
        long ex = GetWindowLongPtr(h, -20).ToInt64() | 0x80;            // WS_EX_TOOLWINDOW
        if (!canActivate) ex |= 0x08000000;                             // WS_EX_NOACTIVATE
        if (clickThrough) ex |= 0x20;                                   // WS_EX_TRANSPARENT
        SetWindowLongPtr(h, -20, new IntPtr(ex));
        if (!canActivate)
            HwndSource.FromHwnd(h).AddHook(delegate(IntPtr hw, int msg, IntPtr wp, IntPtr lp, ref bool handled)
            {
                if (msg == 0x21) { handled = true; return new IntPtr(3); } // WM_MOUSEACTIVATE -> MA_NOACTIVATE
                return IntPtr.Zero;
            });
    }

    public static void Place(Window w, Rect px)
    {
        SetWindowPos(new WindowInteropHelper(w).EnsureHandle(), TOPMOST, (int)Math.Round(px.X), (int)Math.Round(px.Y),
            (int)Math.Ceiling(px.Width), (int)Math.Ceiling(px.Height), SWP_NOACTIVATE);
    }
    public static void Move(Window w, double x, double y)
    {
        SetWindowPos(new WindowInteropHelper(w).EnsureHandle(), TOPMOST, (int)Math.Round(x), (int)Math.Round(y), 0, 0, SWP_NOACTIVATE | SWP_NOSIZE);
    }

    static IntPtr MonitorAt(Point p) { POINT q; q.X = (int)p.X; q.Y = (int)p.Y; return MonitorFromPoint(q, 2); }
    public static Rect WorkArea(Point p)
    {
        MONITORINFO mi = new MONITORINFO(); mi.cbSize = Marshal.SizeOf(typeof(MONITORINFO));
        GetMonitorInfo(MonitorAt(p), ref mi);
        return new Rect(mi.rcWork.Left, mi.rcWork.Top, mi.rcWork.Right - mi.rcWork.Left, mi.rcWork.Bottom - mi.rcWork.Top);
    }
    public static double Dpi(Point p)
    {
        uint x, y;
        return GetDpiForMonitor(MonitorAt(p), 0, out x, out y) == 0 ? x / 96.0 : 1.0;
    }
    public static Point Cursor() { POINT p; GetCursorPos(out p); return new Point(p.X, p.Y); }

    public static int IdleMs()
    {
        LASTINPUTINFO i = new LASTINPUTINFO(); i.cbSize = 8;
        return GetLastInputInfo(ref i) ? unchecked((int)((uint)Environment.TickCount - i.dwTime)) : 0;
    }
    /// <summary>True while a full-screen game, video or presentation is running.</summary>
    public static bool FullScreenBusy()
    {
        int s; return SHQueryUserNotificationState(out s) == 0 && (s == 2 || s == 3 || s == 4);
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
    /// <summary>Older Store apps all sit in a frame that belongs to Windows. This is the app inside it, or 0.</summary>
    public static uint InsideFrame(IntPtr h) { IntPtr c = FindWindowEx(h, IntPtr.Zero, "Windows.UI.Core.CoreWindow", null); return c == IntPtr.Zero ? 0 : PidOf(c); }
    public static uint PidOf(IntPtr h) { uint pid; GetWindowThreadProcessId(h, out pid); return pid; }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    public static string TitleOf(IntPtr h) { StringBuilder b = new StringBuilder(512); GetWindowText(h, b, 512); return b.ToString(); }
    public static string ClassOf(IntPtr h) { StringBuilder b = new StringBuilder(256); GetClassName(h, b, 256); return b.ToString(); }

    // ---- classic Windows edit boxes: no text interface, but a full set of messages that work across processes ----
    [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, IntPtr l, uint flags, uint ms, out IntPtr result);
    [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h, ref POINT p);
    /// <summary>Top left of the inside of a window, on screen.</summary>
    public static Point Origin(IntPtr h) { POINT p = new POINT(); ClientToScreen(h, ref p); return new Point(p.X, p.Y); }
    static bool Ask(IntPtr h, uint m, long w, long l, out int r)
    {
        IntPtr x; bool ok = SendMessageTimeout(h, m, new IntPtr(w), new IntPtr(l), 2, 800, out x) != IntPtr.Zero; r = unchecked((int)x.ToInt64()); return ok;
    }
    public static void EditSelect(IntPtr h, int from, int to) { int r; Ask(h, 0xB1, from, to, out r); }
    public static bool EditSelection(IntPtr h, out int from, out int to)
    {
        int r; bool ok = Ask(h, 0xB0, 0, 0, out r); from = r & 0xFFFF; to = (r >> 16) & 0xFFFF; return ok && r != -1;
    }
    static bool CharAt(IntPtr h, int i, out Point p)
    {
        int r; p = new Point();
        if (!Ask(h, 0xD6, i, 0, out r) || r == -1) return false;
        POINT q; q.X = (short)(r & 0xFFFF); q.Y = (short)(r >> 16); ClientToScreen(h, ref q); p = new Point(q.X, q.Y); return true;
    }
    public static List<Rect> EditRects(IntPtr h, int off, int len, Rect field)
    {
        List<Rect> l = new List<Rect>(); Point a, b; int line, next, prev;
        if (len == 0 || !CharAt(h, off, out a)) return l;
        double tall = 20 * Dpi(a);
        Ask(h, 0xC9, off, 0, out line);                                         // EM_LINEFROMCHAR, then the start of a neighbouring line
        if (Ask(h, 0xBB, line + 1, 0, out next) && next > 0 && CharAt(h, next, out b) && b.Y > a.Y) tall = b.Y - a.Y;
        else if (line > 0 && Ask(h, 0xBB, line - 1, 0, out prev) && prev >= 0 && CharAt(h, prev, out b) && a.Y > b.Y) tall = a.Y - b.Y;
        double x = a.X, y = a.Y, right = a.X;
        for (int i = off + 1; i <= off + len; i++)
        {
            if (!CharAt(h, i, out b)) b = new Point(right + tall * 0.4, y);     // the end of the text has no position of its own
            if (Math.Abs(b.Y - y) > 2) { l.Add(new Rect(x, y, Math.Max(2, right + tall * 0.4 - x), tall)); x = b.X; y = b.Y; }
            right = b.X;
        }
        if (right > x) l.Add(new Rect(x, y, right - x, tall));
        List<Rect> seen = new List<Rect>();
        foreach (Rect r in l) { Rect q = r; q.Intersect(field); if (!q.IsEmpty && q.Height > tall * 0.6 && q.Width > 1) seen.Add(q); }
        return seen;
    }

    static INPUT Key(ushort vk, ushort scan, uint flags)
    {
        INPUT i = new INPUT(); i.type = 1; i.ki.wVk = vk; i.ki.wScan = scan; i.ki.dwFlags = flags; return i;
    }
    static bool Send(List<INPUT> l) { return SendInput((uint)l.Count, l.ToArray(), Marshal.SizeOf(typeof(INPUT))) == l.Count; }

    /// <summary>Types text over the current selection, so the app's own undo still works.</summary>
    public static bool TypeText(string s)
    {
        List<INPUT> l = new List<INPUT>();
        if (s.Length == 0) { l.Add(Key(8, 0, 0)); l.Add(Key(8, 0, 2)); }
        foreach (char c in s) { l.Add(Key(0, c, 4)); l.Add(Key(0, c, 4 | 2)); }
        return Send(l);
    }
    public static bool Chord(ushort mod, ushort vk, bool extended)
    {
        uint e = extended ? 1u : 0u;
        return Send(new List<INPUT> { Key(mod, 0, 0), Key(vk, 0, e), Key(vk, 0, e | 2), Key(mod, 0, 2) });
    }
    [StructLayout(LayoutKind.Sequential)] struct GUITHREADINFO { public int size, flags; public IntPtr active, focus, capture, menuOwner, moveSize, caret; public int l, t, r, b; }
    [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint thread, ref GUITHREADINFO i);
    static bool InMenu(IntPtr h)
    {
        uint pid; GUITHREADINFO i = new GUITHREADINFO(); i.size = Marshal.SizeOf(typeof(GUITHREADINFO));
        return GetGUIThreadInfo(GetWindowThreadProcessId(h, out pid), ref i) && (i.flags & 0x1C) != 0;      // menu, system menu or popup menu
    }
    /// <summary>Alt let go on its own opens the window's menu, and the app never sees the B that Windows took for the hotkey. An unassigned key in between prevents that.</summary>
    public static void MaskAlt() { Send(new List<INPUT> { Key(0xE8, 0, 0), Key(0xE8, 0, 2) }); }
    /// <summary>If the menu opened anyway it would swallow everything typed next.</summary>
    static bool CloseMenu()
    {
        IntPtr h = GetForegroundWindow();
        for (int n = 0; n < 3; n++)
        {
            Thread.Sleep(30); if (!InMenu(h)) return true;
            Send(new List<INPUT> { Key(0x1B, 0, 0), Key(0x1B, 0, 2) });
        }
        Thread.Sleep(30); return !InMenu(h);
    }

    /// <summary>A held Ctrl/Alt would turn typed text into shortcuts, so wait for the hands to come off.</summary>
    public static bool WaitModifiersUp()
    {
        for (int i = 0; i < 100; i++)
        {
            bool down = false;
            foreach (int vk in new[] { 0x10, 0x11, 0x12, 0x5B, 0x5C }) if ((GetAsyncKeyState(vk) & 0x8000) != 0) down = true;
            if (!down) return CloseMenu();
            Thread.Sleep(20);
        }
        return false;
    }
}
