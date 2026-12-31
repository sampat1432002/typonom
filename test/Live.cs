// Live end-to-end check against real controls. Waits until the PC is idle, and never sends a key unless its own window is in front.
//   Live.exe <edit|rich|wpf|password|web|webrich|notepad> <out-prefix> <text> [expect-contains]
using System; using System.Diagnostics; using System.Drawing; using System.IO; using System.Runtime.InteropServices; using System.Text; using System.Threading; using System.Windows.Automation; using System.Windows.Forms;
static class Live {
  [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint p);
  [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
  [DllImport("user32.dll")] static extern bool AttachThreadInput(uint a, uint b, bool on);
  [DllImport("user32.dll")] static extern bool BringWindowToTop(IntPtr h);
  [DllImport("user32.dll")] static extern bool MoveWindow(IntPtr h, int x, int y, int w, int hh, bool r);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
  [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);
  [DllImport("user32.dll")] static extern void keybd_event(byte k, byte s, uint f, IntPtr e);
  [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
  [StructLayout(LayoutKind.Sequential)] struct LII { public uint size, time; }
  [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LII i);
  static int Idle() { LII i = new LII(); i.size = 8; GetLastInputInfo(ref i); return unchecked((int)((uint)Environment.TickCount - i.time)); }
  delegate bool EnumProc(IntPtr h, IntPtr l);
  [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc p, IntPtr l);

  static Form f; static Func<string> get; static string pre, kind; static IntPtr win; static readonly Rectangle Area = new Rectangle(460, 200, 980, 560);
  static bool Front() { return GetForegroundWindow() == win; }
  static void Say(string s) { File.WriteAllText(pre + ".txt", s); }
  static string Title(IntPtr h) { StringBuilder b = new StringBuilder(2000); GetWindowText(h, b, 2000); return b.ToString(); }
  static IntPtr Find(string part) { IntPtr r = IntPtr.Zero; EnumWindows(delegate(IntPtr h, IntPtr l) { if (Title(h).Contains(part)) { r = h; return false; } return true; }, IntPtr.Zero); return r; }
  static void Snap(string n) { if (!Front()) return; using (Bitmap b = new Bitmap(Area.Width, Area.Height)) { using (Graphics g = Graphics.FromImage(b)) g.CopyFromScreen(Area.Location, Point.Empty, Area.Size); b.Save(pre + "-" + n + ".png"); } }
  static void Keys(params byte[] ks) { foreach (byte k in ks) keybd_event(k, 0, 0, IntPtr.Zero); Array.Reverse(ks); foreach (byte k in ks) keybd_event(k, 0, 2, IntPtr.Zero); }
  static void Raise() { uint p, me = GetCurrentThreadId(), fg = GetWindowThreadProcessId(GetForegroundWindow(), out p); AttachThreadInput(me, fg, true); BringWindowToTop(win); SetForegroundWindow(win); AttachThreadInput(me, fg, false); }

  /// <summary>Claude's first answer can take a while, so wait until Typonom has drawn something red below the title bar.</summary>
  static bool Underlined() {
    using (Bitmap b = new Bitmap(Area.Width, Area.Height)) {
      using (Graphics g = Graphics.FromImage(b)) g.CopyFromScreen(Area.Location, Point.Empty, Area.Size);
      int n = 0; for (int y = 60; y < b.Height; y++) for (int x = 0; x < b.Width; x += 2) { Color c = b.GetPixel(x, y); if (c.R > 200 && c.G < 80 && c.B < 110) n++; } return n > 150;
    }
  }
  static int Drive(string expect) {
    Thread.Sleep(700); if (!Front()) { Say("SKIPPED: could not come to the front"); return 2; }
    Stopwatch since = Stopwatch.StartNew(); int ready = 0;
    for (int i = 0; i < (kind == "password" ? 20 : 180) && ready < 8; i++) { Thread.Sleep(100); if (kind != "password" && (ready > 0 || Underlined())) ready++; if (!Front()) { uint pid; GetWindowThreadProcessId(GetForegroundWindow(), out pid); Say("SKIPPED: lost the front to " + Process.GetProcessById((int)pid).ProcessName); return 2; } }
    Snap("1"); string first = get(); if (!Front()) return 2;
    if (Idle() < since.ElapsedMilliseconds) { Say("SKIPPED: someone used the mouse or keyboard during the test"); return 2; }
    // People hold a shortcut for a moment. The plain box gets it instantly instead, which is what leaves the window's menu open.
    byte[] hot = { 0x11, 0x12, 0x42 }; foreach (byte k in hot) keybd_event(k, 0, 0, IntPtr.Zero); if (kind != "edit") Thread.Sleep(70); Array.Reverse(hot); foreach (byte k in hot) keybd_event(k, 0, 2, IntPtr.Zero);
    Stopwatch w = Stopwatch.StartNew(); string last = first; long still = 0; int n = 0;
    while (w.ElapsedMilliseconds < 14000 && w.ElapsedMilliseconds - still < (last == first ? 3000 : 1500)) { Thread.Sleep(120); if (n < 9) Snap("eat" + n++); string t = get(); if (t != last) { last = t; still = w.ElapsedMilliseconds; } }
    Snap("2"); bool ok = last.Replace("\r\n", "\n").Replace('\r', '\n').Contains(expect.Replace("\\n", "\n"));
    if (Front()) { Keys(0x11, 0x5A); Thread.Sleep(400); }
    Say((ok ? "PASS " : "FAIL ") + kind + "  settled after " + still + " ms  undo works: " + (last != first && get() != last) + "\r\n" + last); return ok ? 0 : 1;
  }

  [STAThread] static int Main(string[] a) {
    SetProcessDPIAware(); kind = a[0]; pre = a[1]; string text = a[2].Replace("\\n", "\r\n"), expect = a.Length > 3 ? a[3] : ""; int rc = 1;
    int most = 5 * 60 * (int)(Environment.GetEnvironmentVariable("TYPONOM_WAIT_MIN") == null ? 8 : int.Parse(Environment.GetEnvironmentVariable("TYPONOM_WAIT_MIN")));
    for (int i = 0; Idle() < 5000 || Process.GetProcessesByName("LogonUI").Length > 0; i++) { if (i > most) { Say("SKIPPED: the PC is in use or locked"); return 2; } Thread.Sleep(200); }
    if (kind.StartsWith("web") || kind == "notepad") {
      string tag = "TYPONOM-LIVE" + Process.GetCurrentProcess().Id; Process p;
      if (kind == "notepad") {
        string file = Path.Combine(Path.GetTempPath(), tag + ".txt"); File.WriteAllText(file, text); p = Process.Start("notepad.exe", "\"" + file + "\"");
      } else {
        string html = pre + ".html", box = kind == "web" ? "<textarea id=t spellcheck=false></textarea>" : "<div id=t contenteditable spellcheck=false></div>";
        File.WriteAllText(html, "<!doctype html><meta charset=utf-8><title>" + tag + "</title><style>body{font:20px/1.6 Segoe UI;margin:120px 40px 0}#t{font:inherit;width:100%;box-sizing:border-box;height:240px;border:1px solid #bbb;border-radius:8px;padding:14px}</style>" + box +
          "<script>const t=document.getElementById('t'),v=" + new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(text.Replace("\r\n", "\n")) + ";const g=()=>t.value??t.innerText;const s=()=>document.title='" + tag + "|'+g();" +
          (kind == "web" ? "t.value=v;t.focus();t.selectionStart=v.length;" : "t.innerHTML=v.split('\\n').map(x=>'<p>'+x.replace('buyed','<b>buyed</b>')+'</p>').join('');t.focus();getSelection().selectAllChildren(t);getSelection().collapseToEnd();") + "t.oninput=s;s()</script>");
        string prof = pre + "-profile";
        p = Process.Start(@"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe", "--user-data-dir=\"" + prof + "\" --no-first-run --no-default-browser-check --window-position=460,200 --window-size=980,560 --app=\"file:///" + html.Replace('\\', '/') + "\"");
      }
      for (int i = 0; i < 80 && win == IntPtr.Zero; i++) { Thread.Sleep(150); win = Find(tag); }
      if (win == IntPtr.Zero) { Say("FAIL " + kind + ": window never appeared"); return 1; }
      MoveWindow(win, Area.X, Area.Y, Area.Width, Area.Height, true); if (!Front()) Raise(); Thread.Sleep(500);
      if (kind == "notepad") {
        AutomationElement doc = AutomationElement.FromHandle(win).FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Document));
        TextPattern tp = (TextPattern)doc.GetCurrentPattern(TextPattern.Pattern); get = () => tp.DocumentRange.GetText(-1);
      } else get = () => { string t = Title(win); int k = t.IndexOf('|'); return k < 0 ? t : t.Substring(k + 1); };
      try { rc = Drive(expect); } finally {
        if (kind != "notepad") PostMessage(win, 0x10, IntPtr.Zero, IntPtr.Zero);
        else if (Front()) { Keys(0x11, 0x53); Thread.Sleep(500); if (Front()) Keys(0x11, 0x57); }    // save, then close only this tab
      }
      return rc;
    }
    f = new Form { Text = "TYPONOM-LIVE test", StartPosition = FormStartPosition.Manual, Bounds = Area, BackColor = Color.White, Padding = new Padding(24, 150, 24, 24) };
    f.Controls.Add(new Label { Text = "Typonom is testing itself. Please don't touch the mouse or keyboard; this closes by itself.", AutoSize = true, Location = new Point(24, 18), Font = new Font("Segoe UI", 12), ForeColor = Color.DimGray });
    if (kind == "wpf") {
      var t = new System.Windows.Controls.TextBox { Text = text, FontSize = 20, AcceptsReturn = true, TextWrapping = System.Windows.TextWrapping.Wrap };
      f.Controls.Add(new System.Windows.Forms.Integration.ElementHost { Dock = DockStyle.Fill, Child = t }); get = () => (string)f.Invoke((Func<string>)(() => t.Text)); f.Shown += (s, e) => { t.Focus(); t.CaretIndex = t.Text.Length; };
    } else {
      TextBoxBase t = kind == "rich" ? (TextBoxBase)new RichTextBox() : new TextBox { UseSystemPasswordChar = kind == "password" };
      t.Multiline = kind != "password"; t.Dock = DockStyle.Fill; t.Font = new Font("Segoe UI", 15); f.Controls.Add(t); t.Text = text; get = () => (string)f.Invoke((Func<string>)(() => t.Text)); f.Shown += (s, e) => { t.Focus(); t.SelectionStart = t.TextLength; };
    }
    f.Shown += (s, e) => { win = f.Handle; Raise(); };
    Thread th = new Thread(() => { try { while (win == IntPtr.Zero) Thread.Sleep(50); rc = Drive(expect); } catch (Exception x) { Say("FAIL " + x); } finally { f.Invoke((Action)f.Close); } }); th.Start();
    Application.Run(f); return rc;
  }
}
