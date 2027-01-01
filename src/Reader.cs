using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using UIA;

enum Sight { Nothing, Watching, LookingAway }

/// <summary>What Typonom sees right now. Immutable once published to the UI thread.</summary>
class View
{
    public Sight Sight = Sight.Nothing;
    public string App = "", Site = "", Text = "", Tone = "neutral", Problem;
    public string Away = "";                 // why it is looking away
    public Rect Field = Rect.Empty;          // physical pixels
    public List<Rect> Lines;                 // where the text is, so the pet can keep off it; null when the app won't say
    public List<Issue> Issues = new List<Issue>();
    public List<string> Felt = new List<string>();      // the paragraphs that set the tone
    public bool Checking, Clean;
}

class Scope { public string Text = ""; public bool IsSelection; public int Start; public string Problem; }

/// <summary>
/// Reads the focused text box through UI Automation, the interface screen readers use. No keyboard hook.
/// Owns every UIA object; they live and die on this one thread.
/// </summary>
class Reader : IDisposable
{
    const int MaxText = 12000;
    const int PtText = 10014, PtValue = 10002, PropPassword = 30019, PropType = 30003, AttrReadOnly = 40015;
    const int CtDocument = 50030, CtEdit = 50004;
    static readonly Regex Secret = new Regex(@"passw|passcode|pass ?phrase|\bpin\b|cvv|cvc|card.?num|security.?code|\bssn\b|social.?security|one.?time|\botp\b|secret|token|api.?key|\biban\b|account.?num|routing.?num|seed.?(phrase|word)|(recovery|backup).?(phrase|word|code|key)|mnemonic|private.?key", RegexOptions.IgnoreCase);
    static readonly HashSet<string> Never = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
        // terminals and remote sessions
        "WindowsTerminal", "cmd", "powershell", "pwsh", "conhost", "OpenConsole", "mintty", "putty", "alacritty", "wezterm-gui", "mstsc", "LogonUI", "CredentialUIBroker", "consent",
        // password managers
        "1Password", "KeePass", "KeePassXC", "Bitwarden", "LastPass", "Dashlane", "ProtonPass", "NordPass", "Enpass", "keeperpasswordmanager" };
    static readonly HashSet<string> Code = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
        "Code", "Code - Insiders", "VSCodium", "Cursor", "Windsurf", "devenv", "idea64", "pycharm64", "webstorm64", "rider64", "clion64", "goland64", "phpstorm64", "studio64", "sublime_text", "notepad++", "Zed", "regedit", "SearchHost", "StartMenuExperienceHost", "explorer" };
    // Editors that host chat boxes (Claude Code, for one). Only those boxes are read there: never the code, the terminal, search or settings.
    static readonly HashSet<string> Chatty = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Code", "Code - Insiders", "VSCodium", "Cursor", "Windsurf" };
    public static bool IsChat(string label, string cls)
    {
        return Regex.IsMatch(label + " " + cls, @"message.?input|chat|composer|\bprompt\b", RegexOptions.IgnoreCase) && !Regex.IsMatch(cls, "monaco|inputarea|native-edit-context|xterm", RegexOptions.IgnoreCase);
    }
    static readonly HashSet<string> Browsers = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
        "chrome", "msedge", "firefox", "brave", "opera", "vivaldi", "arc", "zen", "librewolf", "waterfox", "floorp", "chromium", "comet", "dia",
        "duckduckgo", "browser", "thorium", "whale", "palemoon", "mullvadbrowser" };      // "browser" is Yandex
    public static bool NeverReads(string name) { return Never.Contains(name); }
    /// <summary>The desktop, the taskbar and the Start menu: nowhere anyone writes, just on the way to somewhere else.</summary>
    public static bool IsShell(string name) { return name == "explorer" || name == "SearchHost" || name == "StartMenuExperienceHost"; }
    public static void Call(string name, string label) { labels[name] = label; }
    static readonly ConcurrentDictionary<string, string> labels = new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    /// <summary>What people call an app: "Google Chrome", not "chrome".</summary>
    public static string Label(string name)
    {
        string l; if (labels.TryGetValue(name, out l)) return l;
        bool ran = false;
        try
        {
            foreach (Process p in Process.GetProcessesByName(name)) using (p) if (string.IsNullOrWhiteSpace(l)) { ran = true; l = p.MainModule.FileVersionInfo.FileDescription; }
        }
        catch (Exception) { }       // not running, or not ours to ask
        if (string.IsNullOrWhiteSpace(l)) return ran ? labels[name] = name : name;
        return labels[name] = l.Trim();
    }
    /// <summary>"mail.google.com" for a web address, "" for anything else, such as a local file or the browser's own pages.</summary>
    public static string Host(string url)
    {
        Uri u; if (!Uri.TryCreate(url, UriKind.Absolute, out u) || u.Scheme != "http" && u.Scheme != "https") return "";
        string h = u.Host.ToLowerInvariant().TrimEnd('.'); return h.StartsWith("www.") ? h.Substring(4) : h;
    }
    /// <summary>The sites a text box in a browser belongs to: the page last, and before it any page embedded in that one. False when the page doesn't give its address.</summary>
    static bool Hosts(IUIAutomation uia, IUIAutomationElement f, out List<string> hosts)
    {
        hosts = new List<string>(); string url = "about:";
        IUIAutomationTreeWalker up = uia.CreateTreeWalker(uia.CreatePropertyCondition(PropType, CtDocument));
        IUIAutomationElement d = up.NormalizeElement(f);
        for (int i = 0; d != null && i < 20; i++, d = up.GetParentElement(d))
        {
            if (d.CurrentControlType != CtDocument) break;      // the desktop: there is nothing further out
            IUIAutomationValuePattern v = d.GetCurrentPattern(PtValue) as IUIAutomationValuePattern;
            url = v == null ? "" : v.CurrentValue ?? "";
            string h = Host(url); if (h.Length > 0) hosts.Add(h);
        }
        // A bare window doesn't say who opened it, and a reading view shows a site under another address.
        return url.Length > 0 && !Regex.IsMatch(url, "^(about:blank|about:reader|blob:|read:|view-source:)", RegexOptions.IgnoreCase);
    }
    public static bool IsEditor(string name) { return Code.Contains(name) && !IsShell(name) && name != "regedit"; }
    // Test runs set this so Typonom only ever looks at the test windows.
    static readonly string Only = Environment.GetEnvironmentVariable("TYPONOM_ONLY") ?? "";
    static bool OutOfBounds(IntPtr h) { return Only.Length > 0 && !Native.TitleOf(h).Contains(Only); }
    static readonly uint Own = (uint)Process.GetCurrentProcess().Id;

    readonly Engine engine; readonly Settings settings; readonly Dispatcher ui; readonly Action<View> publish;
    readonly BlockingCollection<Action> jobs = new BlockingCollection<Action>();
    readonly HashSet<string> dismissed = new HashSet<string>();
    volatile bool quit;

    IUIAutomation uia;
    IUIAutomationElement el, judged;             // judged: last element we decided about, watched or not
    readonly Sublime sublime; bool guest; long file;      // guest: the text comes from the Sublime Text add-on, and el is null
    bool On { get { return el != null || guest; } }
    IUIAutomationTextPattern tp; IUIAutomationValuePattern vp;
    IUIAutomationTextRange doc;
    IntPtr hwnd, classic; string app = "", site = "";       // classic: handle of an old-style Windows edit box, which only speaks messages
    string text = ""; int docStart;
    DateTime changed = DateTime.MinValue;
    List<Issue> shown = new List<Issue>();
    Dictionary<Issue, IUIAutomationTextRange> ranges = new Dictionary<Issue, IUIAutomationTextRange>();
    string lastSig = "", away = "", mood = "neutral"; List<string> felt = new List<string>();       // the tone of the text as last read in full, and the paragraphs behind it
    bool stale = true;

    public Reader(Engine e, Settings s, Action<View> publishOnUi)
    {
        engine = e; settings = s; publish = publishOnUi; ui = Dispatcher.CurrentDispatcher;
        sublime = new Sublime(Environment.GetEnvironmentVariable("TYPONOM_PIPE") ?? "Typonom.Sublime." + Environment.GetEnvironmentVariable("USERNAME"), Settings.Dir);
        Thread t = new Thread(Loop) { IsBackground = true, Name = "reader" };
        t.SetApartmentState(ApartmentState.MTA); t.Start();
    }
    public void Dispose() { quit = true; }
    /// <summary>Publish the next view even if nothing changed.</summary>
    public void Refresh() { jobs.Add(delegate { lastSig = ""; }); }
    /// <summary>Decide afresh whether to read what is in front, after an app or site was excluded or let back in.</summary>
    public void Reconsider() { jobs.Add(Drop); }
    void Post(Action a) { ui.BeginInvoke(a); }

    void Loop()
    {
        uia = new CUIAutomation8();
        try { IUIAutomation2 u2 = (IUIAutomation2)uia; u2.ConnectionTimeout = 1500; u2.TransactionTimeout = 1500; u2.AutoSetFocus = 0; } catch (Exception) { }
        while (!quit)
        {
            Action job; bool got = jobs.TryTake(out job, 110);
            // Look less often while nobody is typing, but notice the first key straight away.
            for (int i = 0; i < 3 && !got && Native.IdleMs() > 3000; i++) got = jobs.TryTake(out job, 100);
            if (got) { try { job(); } catch (Exception e) { Log.Write(e); } stale = true; }
            try { Tick(); }
            catch (Exception e)
            {
                // Windows close and elements vanish mid-call all the time; that is not worth a log line.
                if (!(e is System.Runtime.InteropServices.COMException) && !(e is InvalidOperationException) && !(e is TimeoutException) && !(e is UnauthorizedAccessException)) Log.Write(e);
                Drop();
            }
        }
        sublime.Dispose();
    }

    void Drop() { classic = IntPtr.Zero; guest = false; el = null; judged = null; tp = null; vp = null; doc = null; text = ""; mood = "neutral"; felt = new List<string>(); shown = new List<Issue>(); ranges.Clear(); away = ""; site = ""; stale = true; Emit(new View()); }

    void Emit(View v)
    {
        v.App = app; v.Site = site; v.Away = away;
        ClaudeError err = engine.Error; v.Problem = err == null ? null : err.Message;
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        sb.Append(v.Sight).Append(v.App).Append(v.Site).Append(v.Away).Append(v.Field).Append(v.Tone).Append(v.Felt.Count).Append(v.Checking).Append(v.Clean).Append(v.Problem).Append(v.Text.Length).Append('|').Append(v.Text.GetHashCode());
        if (v.Lines != null) sb.Append(v.Lines.Count).Append(v.Lines.LastOrDefault()).Append(v.Lines.FirstOrDefault());
        foreach (Issue i in v.Issues) { sb.Append(i.Off).Append(i.Key); foreach (Rect r in i.Rects) sb.Append(r); }
        string sig = sb.ToString();
        if (sig == lastSig) return;
        lastSig = sig;
        Post(delegate { publish(v); });
    }

    void Tick()
    {
        if (settings.Paused) { if (On || judged != null) Drop(); return; }
        IntPtr fg = Native.GetForegroundWindow();
        uint pid = Native.PidOf(fg);
        if (pid == 0) return;
        // While Typonom's own panel has the keyboard, keep looking at the box the user came from.
        if (pid != Own) Acquire(fg, pid);
        else if (On && !Native.IsWindow(hwnd)) { Drop(); return; }
        if (!On) { Emit(new View { Sight = away.Length > 0 ? Sight.LookingAway : Sight.Nothing }); return; }

        string now = Read();
        if (now != text) { text = now; changed = DateTime.UtcNow; stale = true; }
        double quiet = (DateTime.UtcNow - changed).TotalMilliseconds;

        List<KeyValuePair<int, string>> paras = Ink.Paragraphs(text).Where(delegate(KeyValuePair<int, string> p) { return Ink.IsProse(p.Value); }).ToList();
        List<string> fresh = paras.Where(delegate(KeyValuePair<int, string> p) { return engine.Lookup(p.Value) == null; }).Select(delegate(KeyValuePair<int, string> p) { return p.Value; }).Distinct().ToList();
        if (fresh.Count > 0) engine.Warm();
        if (fresh.Count > 0 && quiet > 650)
        {
            List<string> batch = new List<string>(); int size = 0;
            foreach (string f in fresh) { if (batch.Count > 0 && size + f.Length > 5000) break; batch.Add(f); size += f.Length; }
            engine.Check(batch.ToArray(), delegate { jobs.Add(delegate { }); });
        }

        string tone = "neutral";
        List<Issue> next = Collect(paras, quiet, ref tone);
        // An edited paragraph has no tone until it is read again. Until then the last one stands, so the pet keeps its mood while it reads.
        if (fresh.Count > 0 && engine.Error == null) tone = mood;
        else { mood = tone; felt = paras.Select(delegate(KeyValuePair<int, string> p) { return p.Value; }).Where(delegate(string p) { Verdict j = engine.Lookup(p); return j != null && j.Tone == mood; }).ToList(); }
        if (stale || !Same(next, shown)) { Locate(next); stale = false; }
        View v = new View { Sight = Sight.Watching, Text = text, Tone = tone, Felt = felt, Field = guest ? sublime.Field : Box(el.CurrentBoundingRectangle) }; v.Lines = Lines(v.Field);
        List<List<Rect>> spots = guest ? sublime.Spots(shown) : null;
        for (int k = 0; k < shown.Count; k++)
        {
            Issue i = shown[k]; v.Issues.Add(i);
            if (guest) { i.Rects = new List<Rect>(); foreach (Rect b in spots[k]) Visible(i, b, v.Field); } else Measure(i, v.Field);
        }
        v.Checking = quiet <= 650 ? text.Trim().Length > 0 : fresh.Count > 0 && (engine.Busy || engine.Error == null);     // reads along from the first letter
        v.Clean = paras.Count > 0 && fresh.Count == 0 && shown.Count == 0;
        // Issues are shared with the UI thread, so publish copies.
        v.Issues = v.Issues.Select(delegate(Issue i) { Issue c = i.At(i.Off); c.Rects = i.Rects; return c; }).ToList();
        Emit(v);
    }

    List<Rect> lines; string linesOf; Rect linesIn; DateTime linesAt;
    List<Rect> Lines(Rect field)
    {
        if (text.Trim().Length == 0) return new List<Rect>();
        if (guest) return sublime.Lines;
        if (tp == null) return null;
        if (text == linesOf && field == linesIn && (DateTime.UtcNow - linesAt).TotalMilliseconds < 700) return lines;
        linesOf = text; linesIn = field; linesAt = DateTime.UtcNow; lines = null;
        List<Rect> l = new List<Rect>();
        try
        {
            IUIAutomationTextRangeArray a = tp.GetVisibleRanges();
            for (int i = 0; a != null && i < a.Length && l.Count < 300; i++)
            {
                double[] q = a.GetElement(i).GetBoundingRectangles();
                for (int k = 0; q != null && k + 3 < q.Length; k += 4)
                {
                    if (q[k + 2] < 1 || q[k + 3] < 1) continue;
                    Rect b = new Rect(q[k], q[k + 1], q[k + 2], q[k + 3]); b.Intersect(field); if (!b.IsEmpty) l.Add(b);
                }
            }
        }
        catch (Exception) { return null; }
        return lines = l.Count > 0 ? l : null;
    }

    static Rect Box(tagRECT r) { return r.right > r.left && r.bottom > r.top ? new Rect(r.left, r.top, r.right - r.left, r.bottom - r.top) : Rect.Empty; }
    static bool Same(List<Issue> a, List<Issue> b)
    {
        if (a.Count != b.Count) return false;
        for (int i = 0; i < a.Count; i++) if (a[i].Off != b[i].Off || a[i].Key != b[i].Key) return false;
        return true;
    }

    // ---- choosing what to look at -------------------------------------------------------------

    void Acquire(IntPtr fg, uint pid)
    {
        string name;
        try { using (Process p = Process.GetProcessById((int)pid)) name = p.ProcessName; } catch (ArgumentException) { return; }
        bool off = settings.IsMuted(name);
        if (name == "ApplicationFrameHost" && !off)
        {
            uint inside = Native.InsideFrame(fg);
            if (inside != 0) try { using (Process p = Process.GetProcessById((int)inside)) name = p.ProcessName; } catch (ArgumentException) { return; }
            off = settings.IsMuted(name);
        }
        if (OutOfBounds(fg)) { if (On || judged != null) Drop(); app = ""; return; }
        bool shut = Shut(name, fg);
        if (name == "sublime_text" && !off)
        {
            if (guest && hwnd == fg) return;        // Read notices when another file comes to the front
            if (sublime.Look(fg))
            {
                if (On) Drop();
                app = name; hwnd = fg; judged = null; site = ""; away = Secret.IsMatch(sublime.File) ? "a private file" : "";
                if (away.Length > 0) return;
                engine.Warm(); guest = true; file = sublime.Id; text = ""; changed = DateTime.UtcNow; stale = true; return;
            }
        }
        if (shut || Code.Contains(name) && !Chatty.Contains(name) || off)
        {
            app = name; if (On) Drop();     // in this order: the taskbar must not pass for the last app with its site gone
            judged = null; site = "";
            away = shut || off ? Label(name) : "";
            return;
        }
        IUIAutomationElement f = uia.GetFocusedElement();
        if (f == null) { if (On) Drop(); return; }
        // Same verdict as before, even if a password box gets un-masked. Not in another window: the focus can be a moment ahead of the window it was judged by.
        if (judged != null && hwnd == fg && uia.CompareElements(f, judged) != 0) return;
        if (f.CurrentProcessId == (int)Own) return;
        if (On) Drop();
        Judge(name, fg, f);
    }

    /// <summary>Whether to read this box. Nothing in it is read before every reason not to has been ruled out.</summary>
    void Judge(string name, IntPtr fg, IUIAutomationElement f)
    {
        judged = f; app = name; hwnd = fg; away = ""; site = "";
        if (Browsers.Contains(name))
        {
            List<string> hosts; bool known = Hosts(uia, f, out hosts); site = hosts.LastOrDefault() ?? "";
            away = hosts.Select<string, string>(settings.MutedSite).FirstOrDefault(delegate(string s) { return s != null; }) ?? (known || !settings.AnySites ? "" : "pages that hide their address");
            if (away.Length > 0) return;
        }
        if (Chatty.Contains(name) && !(f.CurrentControlType == CtEdit && IsChat(f.CurrentName ?? "", f.CurrentClassName ?? ""))) return;
        if (IsSecret(f)) { away = "a private field"; return; }
        IUIAutomationTextPattern t = f.GetCurrentPattern(PtText) as IUIAutomationTextPattern;
        IUIAutomationValuePattern v = f.GetCurrentPattern(PtValue) as IUIAutomationValuePattern;
        if (!Editable(f, t, v)) return;
        IntPtr own = f.CurrentNativeWindowHandle;
        classic = t == null && own != IntPtr.Zero && Regex.IsMatch(Native.ClassOf(own), @"(^|\.)edit(\.|$)", RegexOptions.IgnoreCase) ? own : IntPtr.Zero;
        engine.Warm();
        el = f; tp = t; vp = v; text = ""; changed = DateTime.UtcNow; stale = true;
    }

    /// <summary>Terminals and password managers. A console window belongs to whatever runs in it (ssh, wsl, python), so its class decides.</summary>
    static bool Shut(string name, IntPtr h) { return Never.Contains(name) || Native.ClassOf(h) == "ConsoleWindowClass"; }

    static bool IsSecret(IUIAutomationElement f)
    {
        if (f.CurrentIsPassword != 0) return true;
        return Secret.IsMatch((f.CurrentName ?? "") + " \n " + (f.CurrentAutomationId ?? "") + " \n " + (f.CurrentHelpText ?? ""));
    }

    static bool Editable(IUIAutomationElement f, IUIAutomationTextPattern t, IUIAutomationValuePattern v)
    {
        if (f.CurrentIsEnabled == 0 || (f.CurrentClassName ?? "").StartsWith("Omnibox")) return false;
        if (v != null && f.CurrentControlType != CtDocument) return v.CurrentIsReadOnly == 0;
        if (v != null && v.CurrentIsReadOnly != 0) return false;
        if (t == null) return false;
        object ro = t.DocumentRange.GetAttributeValue(AttrReadOnly);
        // Mixed or unsupported comes back as a COM object: only a clear "false" counts, unless the value pattern vouched for it.
        return ro is bool ? !(bool)ro : v != null;
    }

    // ---- reading and locating -----------------------------------------------------------------

    string Read()
    {
        if (guest)
        {
            if (!sublime.Look(hwnd) || sublime.Id != file || Secret.IsMatch(sublime.File)) throw new InvalidOperationException();      // another file, a private name, or Sublime closed: start over
            docStart = sublime.Whole ? 0 : -1; return sublime.Text;
        }
        if (tp == null) { docStart = 0; string s = vp.CurrentValue ?? ""; return s.Length > MaxText ? "" : s; }
        doc = tp.DocumentRange;
        string t = doc.GetText(MaxText + 1) ?? "";
        docStart = 0;
        if (t.Length <= MaxText) return t;
        // Long document: work on the paragraphs on screen.
        docStart = -1;
        IUIAutomationTextRangeArray vis = tp.GetVisibleRanges();
        if (vis == null || vis.Length == 0) return "";
        doc = vis.GetElement(0).Clone();
        doc.MoveEndpointByRange(TextPatternRangeEndpoint.TextPatternRangeEndpoint_End, vis.GetElement(vis.Length - 1), TextPatternRangeEndpoint.TextPatternRangeEndpoint_End);
        IUIAutomationTextRange a = doc.Clone(); a.ExpandToEnclosingUnit(TextUnit.TextUnit_Paragraph);
        doc.MoveEndpointByRange(TextPatternRangeEndpoint.TextPatternRangeEndpoint_Start, a, TextPatternRangeEndpoint.TextPatternRangeEndpoint_Start);
        t = doc.GetText(MaxText + 1) ?? "";
        return t.Length > MaxText ? t.Substring(0, MaxText) : t;
    }

    List<Issue> Collect(List<KeyValuePair<int, string>> paras, double quiet, ref string tone)
    {
        List<Issue> l = new List<Issue>();
        foreach (KeyValuePair<int, string> p in paras)
        {
            Verdict v = engine.Lookup(p.Value);
            if (v != null)
            {
                if (v.Tone.Length > 0 && v.Tone != "neutral") tone = v.Tone;
                foreach (Issue i in v.Issues) l.Add(i.At(p.Key + i.Off));
                continue;
            }
            // Not re-checked yet: keep earlier findings whose words and surroundings are untouched, so underlines don't blink while typing.
            foreach (Issue i in shown)
            {
                int at = Ink.Find(p.Value, i.Before, i.Q);
                if (at < 0 || !p.Value.Substring(0, at).EndsWith(i.Before)) continue;
                // "However" is still there after it became "However,": that one is done, not carried over.
                int lead = i.F.IndexOf(i.Q, StringComparison.Ordinal);
                if (lead >= 0 && at >= lead && string.CompareOrdinal(p.Value, at - lead, i.F, 0, i.F.Length) == 0) continue;
                if (!l.Any(delegate(Issue x) { return x.Off < p.Key + at + i.Q.Length && p.Key + at < x.End; })) l.Add(i.At(p.Key + at));
            }
        }
        // The word being typed right now is not a mistake yet.
        string trimmed = text.TrimEnd('\r', '\n');
        return l.Where(delegate(Issue i)
        {
            if (quiet < 1800 && i.End == trimmed.Length) return false;
            return !dismissed.Contains(i.Key) && !settings.Knows(i.Q);
        }).OrderBy(delegate(Issue i) { return i.Off; }).ToList();
    }

    void Locate(List<Issue> next)
    {
        ranges.Clear();
        shown = next;
        if (tp == null) return;
        foreach (Issue i in shown.Take(60)) { IUIAutomationTextRange r = RangeAt(i.Off, i.Q); if (r != null) ranges[i] = r; }
    }

    void Measure(Issue i, Rect field)
    {
        i.Rects = new List<Rect>();
        if (classic != IntPtr.Zero) { i.Rects = Native.EditRects(classic, i.Off, i.Q.Length, field); return; }
        IUIAutomationTextRange r;
        if (!ranges.TryGetValue(i, out r)) return;
        double[] d = r.GetBoundingRectangles();
        for (int k = 0; d != null && k + 3 < d.Length; k += 4)
        {
            if (d[k + 2] < 1 || d[k + 3] < 1) continue;
            Visible(i, new Rect(d[k], d[k + 1], d[k + 2], d[k + 3]), field);
        }
    }
    static void Visible(Issue i, Rect box, Rect field)
    {
        // Scrolled out of the box: some apps still report where the word would be.
        double mid = box.Y + box.Height * 0.6;
        if (!field.IsEmpty && (mid < field.Top || mid > field.Bottom || box.Right < field.Left || box.X > field.Right)) return;
        if (!field.IsEmpty) box.Intersect(field);
        if (!box.IsEmpty) i.Rects.Add(box);
    }

    const TextPatternRangeEndpoint S = TextPatternRangeEndpoint.TextPatternRangeEndpoint_Start, E = TextPatternRangeEndpoint.TextPatternRangeEndpoint_End;

    /// <summary>The live range for text[off..off+q], or null unless the app agrees on both the words and the position.</summary>
    IUIAutomationTextRange RangeAt(int off, string q)
    {
        IUIAutomationTextRange r = ByMoving(off, q) ?? BySearching(off, q);
        return r;
    }
    bool Exactly(IUIAutomationTextRange r, int off, string q)
    {
        if (r == null || r.GetText(q.Length + 2) != q) return false;
        IUIAutomationTextRange pre = doc.Clone();
        pre.MoveEndpointByRange(E, r, S);
        string head = pre.GetText(-1) ?? "";
        return head.Length == off && text.StartsWith(head, StringComparison.Ordinal);
    }
    IUIAutomationTextRange ByMoving(int off, string q)
    {
        IUIAutomationTextRange r = doc.Clone();
        r.MoveEndpointByRange(E, r, S);
        // Apps count a \r\n pair as one step.
        int steps = off - CountPairs(text, off);
        if (steps > 0 && r.MoveEndpointByUnit(E, TextUnit.TextUnit_Character, steps) != steps) return null;
        r.MoveEndpointByRange(S, r, E);
        r.MoveEndpointByUnit(E, TextUnit.TextUnit_Character, q.Length - CountPairs(q, q.Length));
        return Exactly(r, off, q) ? r : null;
    }
    IUIAutomationTextRange BySearching(int off, string q)
    {
        IUIAutomationTextRange rest = doc.Clone();
        for (int at = text.IndexOf(q, StringComparison.Ordinal), n = 0; at >= 0 && at <= off && n < 40; at = text.IndexOf(q, at + q.Length, StringComparison.Ordinal), n++)
        {
            IUIAutomationTextRange hit;
            try { hit = rest.FindText(q, 0, 0); } catch (Exception) { return null; }
            if (hit == null) return null;
            if (at == off) return Exactly(hit, off, q) ? hit : null;
            rest.MoveEndpointByRange(S, hit, E);
        }
        return null;
    }
    static int CountPairs(string t, int upTo)
    {
        int n = 0;
        for (int i = 1; i < upTo; i++) if (t[i] == '\n' && t[i - 1] == '\r') n++;
        return n;
    }

    // ---- changing the text --------------------------------------------------------------------

    static string Norm(string s) { return (s ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Replace('\v', '\n').Replace('\u00A0', ' '); }

    string Selected()
    {
        try
        {
            if (guest) return sublime.From >= 0 ? text.Substring(sublime.From, sublime.To - sublime.From) : "";
            if (classic != IntPtr.Zero)
            {
                int from, to;
                return Native.EditSelection(classic, out from, out to) && to <= text.Length ? text.Substring(from, to - from) : "";
            }
            if (tp == null) return "";
            IUIAutomationTextRangeArray a = tp.GetSelection();
            return a == null || a.Length == 0 ? "" : a.GetElement(0).GetText(MaxText + 1) ?? "";
        }
        catch (Exception) { return ""; }
    }

    /// <summary>Offset of the caret in the text, or -1 when the app won't say.</summary>
    int Caret()
    {
        try
        {
            if (guest) return sublime.To;
            if (classic != IntPtr.Zero) { int from, to; return Native.EditSelection(classic, out from, out to) ? to : -1; }
            IUIAutomationTextRangeArray a = tp.GetSelection();
            if (a == null || a.Length == 0) return -1;
            IUIAutomationTextRange c = doc.Clone();
            c.MoveEndpointByRange(E, a.GetElement(0), E);
            string head = c.GetText(-1) ?? "";
            return text.StartsWith(head, StringComparison.Ordinal) ? head.Length : -1;
        }
        catch (Exception) { return -1; }
    }

    /// <summary>Puts the caret back where the user left it, counting from the end when it was past the change.</summary>
    void PutCaretBack(int caret, string before, int off, int len)
    {
        if (caret < 0) return;
        try
        {
            text = Read();
            if (!before.Substring(0, Math.Min(off, before.Length)).StartsWith(text.Substring(0, Math.Min(off, text.Length)), StringComparison.Ordinal)) return;
            int to = caret >= off + len ? text.Length - (before.Length - caret) : Math.Min(caret, off);
            if (to < 0 || to > text.Length) return;
            if (classic != IntPtr.Zero) { Native.EditSelect(classic, to, to); return; }
            IUIAutomationTextRange r;
            if (to == text.Length && docStart == 0) { r = doc.Clone(); r.MoveEndpointByRange(S, r, E); } else r = RangeAt(to, "");
            if (r != null) r.Select();
        }
        catch (Exception) { }
    }

    bool ComeForward()
    {
        if (Native.PidOf(Native.GetForegroundWindow()) == Own) { Native.SetForegroundWindow(hwnd); Thread.Sleep(60); }
        if (Native.GetForegroundWindow() != hwnd) return false;
        if (guest) return true;
        for (int i = 0; i < 10; i++)
        {
            IUIAutomationElement f = uia.GetFocusedElement();
            if (f != null && uia.CompareElements(f, el) != 0) return true;
            if (i == 0) el.SetFocus();
            Thread.Sleep(40);
        }
        return false;
    }

    /// <summary>Box in front, no modifier held, and no typing for a moment: only then is it safe to edit under the user's hands.</summary>
    bool Settle()
    {
        if (!Native.WaitModifiersUp() || !ComeForward()) return false;
        string a = Read(); int same = 0;
        for (int i = 0; i < 75; i++)
        {
            Thread.Sleep(40);
            string b = Read();
            same = b == a ? same + 1 : 0; a = b;
            if (same >= 3) { text = b; return true; }
        }
        return false;
    }

    /// <summary>Selects exactly text[off..off+q] in the app, proves it is selected, then types over it. Call Settle first.</summary>
    bool Swap(int off, string q, string f)
    {
        if (guest)
        {
            bool done = sublime.Swap(off, q, f);        // the add-on checks the words, and puts the caret back
            if (done) text = Read();
            changed = DateTime.UtcNow; return done;
        }
        string before = text;
        string want = Norm(before.Substring(0, off) + f + before.Substring(off + q.Length));
        if (tp == null && classic == IntPtr.Zero)
        {
            // Only the whole value can be set here, so make sure nothing was typed since we read it.
            if ((vp.CurrentValue ?? "") != before) return false;
            vp.SetValue(before.Substring(0, off) + f + before.Substring(off + q.Length));
            for (int i = 0; i < 10; i++) { Thread.Sleep(30); if (Norm(Read()) == want) { text = Read(); return true; } }
            return false;
        }
        int caret = Caret();
        if (classic != IntPtr.Zero) Native.EditSelect(classic, off, off + q.Length);
        else
        {
            IUIAutomationTextRange r = off == 0 && q.Length == before.Length && docStart == 0 ? doc : RangeAt(off, q);
            if (r == null) return false;
            r.Select();
        }
        bool ok = false;
        try
        {
            bool held = false;
            for (int i = 0; i < 15 && !held; i++) { held = Norm(Selected()) == Norm(q); if (!held) Thread.Sleep(20); }
            if (!held || Native.GetForegroundWindow() != hwnd) return false;

            bool sent = f.Length > 60 || f.IndexOf('\n') >= 0 ? Clip.Paste(ui, f, delegate { return Norm(Read()) != Norm(before); }) : Native.TypeText(f);
            for (int i = 0; sent && !ok && i < 40; i++)
            {
                Thread.Sleep(25);
                string now = Norm(Read());
                ok = now == want || (docStart < 0 && now != Norm(before)) || now.TrimEnd() == want.TrimEnd();
            }
            return ok;          // if it took only some of the text, never type a second time on a guess
        }
        finally { PutCaretBack(caret, before, off, q.Length); changed = DateTime.UtcNow; }
    }

    /// <summary>Where an issue is in the text as it stands now, or -1.</summary>
    int Relocate(Issue i, out KeyValuePair<int, string> para)
    {
        List<KeyValuePair<int, string>> ps = Ink.Paragraphs(text);
        foreach (KeyValuePair<int, string> p in ps.OrderBy(delegate(KeyValuePair<int, string> x) { return Math.Abs(x.Key - i.Off); }))
        {
            // Unmoved is the common case, and also settles repeats of the same words.
            int rel = i.Off - p.Key;
            if (rel >= 0 && rel + i.Q.Length <= p.Value.Length && p.Value.Substring(rel, i.Q.Length) == i.Q
                && p.Value.Substring(0, rel).EndsWith(i.Before, StringComparison.Ordinal) && (i.Before.Length > 0 || rel == 0)
                && !(char.IsLetterOrDigit(i.Q[i.Q.Length - 1]) && rel + i.Q.Length < p.Value.Length && char.IsLetterOrDigit(p.Value[rel + i.Q.Length]))) { para = p; return i.Off; }
            int at = Ink.Find(p.Value, i.Before, i.Q);
            if (at >= 0 && p.Value.Substring(0, at).EndsWith(i.Before)) { para = p; return p.Key + at; }
        }
        para = new KeyValuePair<int, string>(0, "");
        return -1;
    }

    public void Fix(Issue issue, Action<bool> done)
    {
        jobs.Add(delegate
        {
            bool ok = false;
            try
            {
                if (On && Settle())
                {
                    KeyValuePair<int, string> para;
                    int off = Relocate(issue, out para);
                    if (off >= 0)
                    {
                        Verdict v = engine.Lookup(para.Value);
                        ok = Swap(off, issue.Q, issue.F);
                        if (ok && v != null)
                        {
                            int rel = off - para.Key;
                            string np = para.Value.Substring(0, rel) + issue.F + para.Value.Substring(rel + issue.Q.Length);
                            engine.Remember(np, Ink.After(v, issue.At(rel), np));
                        }
                        stale = true;
                        Tick();
                    }
                }
            }
            catch (Exception e) { Log.Write(e); }
            Post(delegate { done(ok); });
        });
    }

    public void Dismiss(Issue i, bool learn)
    {
        jobs.Add(delegate { if (learn) settings.Learn(i.Q); else dismissed.Add(i.Key); });
    }

    /// <summary>The selection if there is one, otherwise everything in the box.</summary>
    public void GetScope(Action<Scope> done)
    {
        jobs.Add(delegate
        {
            Scope s = new Scope();
            try
            {
                if (!On) s.Problem = "Click into some text first.";
                else
                {
                    text = Read();
                    string sel = Selected();
                    if (guest && sublime.Code && (docStart == 0 || sel.Length > 0)) s.Problem = "There's code or notes in there that I leave alone. Select just the writing.";
                    else if (sel.Trim().Length > 0)
                    {
                        s.Text = sel; s.IsSelection = true;
                        s.Start = Math.Max(0, Caret() - sel.Length);
                        if (s.Start + sel.Length > text.Length || text.Substring(s.Start, sel.Length) != sel) s.Problem = "I lost track of that selection. Select it again.";
                    }
                    else if (docStart != 0) s.Problem = "This document is long. Select a part of it, up to a screen or so.";
                    else s.Text = text;
                    if (s.Problem == null && s.Text.Trim().Length < 3) s.Problem = "There's nothing to rewrite yet.";
                    if (s.Text.Length > MaxText) s.Problem = "That's too long. Select a shorter part.";
                }
            }
            catch (Exception e) { Log.Write(e); s.Problem = "I can't read that box right now."; }
            Post(delegate { done(s); });
        });
    }

    public void Replace(Scope s, string with, Action<bool> done)
    {
        jobs.Add(delegate
        {
            bool ok = false;
            try
            {
                if (On && Settle())
                {
                    if (s.Start + s.Text.Length <= text.Length && text.Substring(s.Start, s.Text.Length) == s.Text)
                    {
                        // Leave trailing line ends where they are; rich editors add their own.
                        string body = s.Text.TrimEnd('\r', '\n', '\v');
                        ok = Swap(s.Start, body, with.TrimEnd('\r', '\n'));
                    }
                }
            }
            catch (Exception e) { Log.Write(e); }
            Post(delegate { done(ok); });
        });
    }

    /// <summary>What was last seen can be another window or tab by now, so decide again before copying anything.</summary>
    bool MayCopy(IntPtr h, string name)
    {
        uint pid = Native.PidOf(h); if (pid == 0 || pid == Own) return false;
        try { Acquire(h, pid); return away.Length == 0 && !(judged == null && settings.AnySites && Browsers.Contains(name)); }
        catch (Exception) { Drop(); return !settings.IsMuted(name) && !(settings.AnySites && Browsers.Contains(name)); }      // an app that answers nothing is what copying is for
    }
    static string NameOf(IntPtr h) { try { using (Process p = Process.GetProcessById((int)Native.PidOf(h))) return p.ProcessName; } catch (ArgumentException) { return ""; } }

    /// <summary>For apps Typonom can't read: copy the selection, hand it over, paste the answer back.</summary>
    public void Grab(Action<string, IntPtr> done)
    {
        jobs.Add(delegate
        {
            string s = null; IntPtr h = Native.GetForegroundWindow();
            string name = NameOf(h);
            bool may = MayCopy(h, name);
            if (away.Length > 0) Emit(new View { Sight = Sight.LookingAway });
            if (may && !OutOfBounds(h) && !Shut(name, h) && Native.WaitModifiersUp() && Native.GetForegroundWindow() == h) s = Clip.CopySelection(ui);
            // Code editors copy the whole line when nothing is selected, which looks just like a selected line.
            // Giving up the line's end tells them apart: it leaves the same words selected, or something else entirely.
            if (s != null && s.Trim().Length > 0 && Code.Contains(name) && s.IndexOf('\n') == s.Length - 1)
            {
                Native.Chord(0x10, 0x25, true); string t = Clip.CopySelection(ui);
                if (t != null && t == s.TrimEnd('\r', '\n')) s = t;
                else { if (t != s) Native.Chord(0x10, 0x27, true); s = null; }      // the same again: at the start of the file, where nothing moved
            }
            Post(delegate { done(s, h); });
        });
    }
    public void PasteInto(IntPtr h, string was, string s, Action<bool> done)
    {
        jobs.Add(delegate
        {
            // The answer took seconds: paste only if the very same text is still selected.
            bool ok = Native.GetForegroundWindow() == h && MayCopy(h, NameOf(h)) && Native.WaitModifiersUp() && Clip.CopySelection(ui) == was
                && Native.GetForegroundWindow() == h && Clip.Paste(ui, s, null);
            Post(delegate { done(ok); });
        });
    }
}

/// <summary>Borrows the clipboard and puts back what was there. Called from the reader thread; clipboard work runs on the UI (STA) thread.</summary>
static class Clip
{
    static DataObject Save()
    {
        DataObject keep = new DataObject();
        try
        {
            IDataObject cur = Clipboard.GetDataObject();
            if (cur != null) foreach (string f in cur.GetFormats(false))
                    try { object o = cur.GetData(f, false); if (o != null) keep.SetData(f, o); } catch (Exception) { }
        }
        catch (Exception) { }
        return keep;
    }
    static bool Put(DataObject d)
    {
        for (int i = 0; i < 5; i++) try { Clipboard.SetDataObject(d, true); return true; } catch (System.Runtime.InteropServices.COMException) { Thread.Sleep(30); }
        return false;
    }
    static void Restore(DataObject keep)
    {
        if (keep.GetFormats().Length > 0) Put(keep); else try { Clipboard.Clear(); } catch (Exception) { }
    }

    /// <summary>landed says when the app has taken the paste. Restoring the clipboard sooner would paste the old contents instead.</summary>
    public static bool Paste(Dispatcher ui, string s, Func<bool> landed)
    {
        DataObject keep = null; bool ok = false;
        ui.Invoke((Action)delegate
        {
            keep = Save();
            DataObject d = new DataObject();
            d.SetText(s.Replace("\r\n", "\n").Replace("\n", "\r\n"));
            d.SetData("ExcludeClipboardContentFromMonitorProcessing", new System.IO.MemoryStream(new byte[4]));   // stay out of Win+V history
            ok = Put(d);
        });
        if (ok) ok = Native.Chord(0x11, 0x56, false);
        if (ok && landed == null) Thread.Sleep(1500);
        else if (ok)
        {
            Thread.Sleep(150);
            for (int i = 0; i < 50; i++) { try { if (landed()) break; } catch (Exception) { } Thread.Sleep(100); }
            Thread.Sleep(100);
        }
        ui.Invoke((Action)delegate { Restore(keep); });
        return ok;
    }

    public static string CopySelection(Dispatcher ui)
    {
        DataObject keep = null; string got = null;
        ui.Invoke((Action)delegate { keep = Save(); try { Clipboard.Clear(); } catch (Exception) { } });
        Native.Chord(0x11, 0x2D, true);         // Ctrl+Insert copies too, and can't interrupt anything the way Ctrl+C can
        for (int i = 0; i < 12 && string.IsNullOrEmpty(got); i++)
        {
            Thread.Sleep(40);
            ui.Invoke((Action)delegate { try { if (Clipboard.ContainsText()) got = Clipboard.GetText(); } catch (Exception) { } });
        }
        ui.Invoke((Action)delegate { Restore(keep); });
        return got;
    }
}

