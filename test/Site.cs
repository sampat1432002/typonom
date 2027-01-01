// Excluding apps and sites, checked with Typonom's own code against a page open in a real browser. The window stays off every screen and never takes the focus.
//   test\site.ps1 builds and runs this.
using System; using System.Collections.Generic; using System.Diagnostics; using System.IO; using System.Linq; using System.Reflection; using System.Runtime.InteropServices; using System.Threading; using System.Windows.Threading; using UIA;
/// <summary>Windows' automation as it is, except that the test says what has the focus.</summary>
class Focus : System.Runtime.Remoting.Proxies.RealProxy {
  readonly IUIAutomation real; public IUIAutomationElement On; public Focus(IUIAutomation r) : base(typeof(IUIAutomation)) { real = r; }
  public override System.Runtime.Remoting.Messaging.IMessage Invoke(System.Runtime.Remoting.Messaging.IMessage m) {
    var c = (System.Runtime.Remoting.Messaging.IMethodCallMessage)m; object o = c.MethodName == "GetFocusedElement" ? On : c.MethodBase.Invoke(real, c.Args);
    return new System.Runtime.Remoting.Messaging.ReturnMessage(o, null, 0, c.LogicalCallContext, c);
  }
}
static class SiteTest {
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string c, string t);
  [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int c);
  [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int w, int t, uint f);
  const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
  static T Get<T>(object o, string f) { return (T)o.GetType().GetField(f, Any).GetValue(o); }
  static int bad; static void Ok(string n, bool ok) { if (!ok) bad++; Console.WriteLine((ok ? "ok    " : "FAIL  ") + n); }
  [STAThread] static int Main(string[] a) {
    string name = a[0], exe = a[1], args = a[2], dir = a[3];
    Environment.SetEnvironmentVariable("TYPONOM_ONLY", "TYPONOM-SITE"); Environment.SetEnvironmentVariable("TYPONOM_PIPE", "Typonom.Site");      // never anyone's own windows
    typeof(Settings).GetField("file", Any).SetValue(null, Path.Combine(dir, "settings-" + name + ".json"));      // never the real settings
    File.Delete(Path.Combine(dir, "settings-" + name + ".json"));
    Process.Start(new ProcessStartInfo(exe, args) { WindowStyle = ProcessWindowStyle.Minimized, UseShellExecute = true });
    Settings s = new Settings(); Engine e = new Engine(Path.Combine(dir, "engine-" + name)); Reader r = new Reader(e, s, delegate { }); r.Dispose(); Thread.Sleep(900);      // its loop is stopped: only this test decides what it looks at
    int rc = 1; Thread t = new Thread(delegate() { try { Run(name, s, r, Path.Combine(dir, "settings-" + name + ".json")); rc = bad; } catch (Exception x) { Console.WriteLine("FAIL  " + x); } }); t.SetApartmentState(ApartmentState.MTA); t.Start(); t.Join(); e.Dispose(); return rc;
  }
  static IUIAutomationElement Named(IUIAutomation u, IUIAutomationElement w, string n) { for (int i = 0; i < 80; i++) { var x = w.FindFirst(TreeScope.TreeScope_Descendants, u.CreatePropertyCondition(30005, n)); if (x != null) return x; Thread.Sleep(250); } throw new Exception("no " + n); }
  static void Run(string name, Settings s, Reader r, string file) {
    IUIAutomation u = new CUIAutomation8(); typeof(Reader).GetField("uia", Any).SetValue(r, u); IUIAutomationElement w = null;
    for (int i = 0; i < 150 && w == null; i++) { Thread.Sleep(200); var k = u.GetRootElement().FindAll(TreeScope.TreeScope_Children, u.CreateTrueCondition()); for (int j = 0; j < k.Length; j++) try { if ((k.GetElement(j).CurrentName ?? "").StartsWith("TYPONOM-SITE-" + name)) w = k.GetElement(j); } catch (COMException) { } }
    if (w == null) throw new Exception("the browser window never appeared"); IntPtr h = w.CurrentNativeWindowHandle; ShowWindow(h, 4); SetWindowPos(h, (IntPtr)1, -4000, -4000, 900, 600, 0x10);
    IUIAutomationElement inner = Named(u, w, "inner box"), outer = Named(u, w, "outer box"), page = Named(u, w, "srcdoc box");
    MethodInfo judge = typeof(Reader).GetMethod("Judge", Any), drop = typeof(Reader).GetMethod("Drop", Any);
    Func<IUIAutomationElement, string> see = delegate(IUIAutomationElement f) { drop.Invoke(r, null); judge.Invoke(r, new object[] { name, h, f }); return Get<string>(r, "site") + "|" + Get<string>(r, "away") + "|" + (Get<object>(r, "el") != null ? "reads" : "-"); };
    Stopwatch c = Stopwatch.StartNew(); string got = see(outer); Ok("reads an ordinary site (" + got + ", " + c.ElapsedMilliseconds + " ms)", got == "localhost||reads");
    got = see(inner); Ok("a framed box belongs to the page around it (" + got + ")", got == "localhost||reads");
    s.ToggleSite("localhost"); got = see(outer); Ok("leaves out an excluded site (" + got + ")", got == "localhost|localhost|-");
    Ok("its framed boxes too", see(inner) == "localhost|localhost|-"); Ok("and boxes written by a script", see(page) == "localhost|localhost|-");
    Settings again = new Settings(); Ok("still excluded after a restart", again.MutedSite("localhost") == "localhost" && again.MutedSites.Length == 1);
    s.ToggleSite("localhost"); Ok("reads it again when let back in", see(outer) == "localhost||reads");
    s.ToggleSite("127.0.0.1"); Ok("an excluded site stays out inside another page", see(inner) == "localhost|127.0.0.1|-"); Ok("without leaving out that page", see(outer) == "localhost||reads"); s.ToggleSite("127.0.0.1");
    var focus = new Focus(u); typeof(Reader).GetField("uia", Any).SetValue(r, focus.GetTransparentProxy()); MethodInfo acquire = typeof(Reader).GetMethod("Acquire", Any); focus.On = outer;
    var other = new System.Windows.Forms.NativeWindow(); other.CreateHandle(new System.Windows.Forms.CreateParams { Caption = "TYPONOM-SITE other app" });
    Action<IntPtr> tick = delegate(IntPtr x) { acquire.Invoke(r, new object[] { x, Native.PidOf(x) }); }; drop.Invoke(r, null); s.ToggleSite("localhost");
    tick(other.Handle); tick(h); Ok("judges again when the focus arrives before its window (" + Get<string>(r, "away") + ")", Get<string>(r, "away") == "localhost" && Get<object>(r, "el") == null);
    s.ToggleSite("localhost"); drop.Invoke(r, null); tick(h); object first = Get<object>(r, "el"); tick(h); Ok("and only once while nothing moves", first != null && ReferenceEquals(first, Get<object>(r, "el")));
    IntPtr bar = System.Diagnostics.Process.GetProcessesByName("explorer")[0].MainWindowHandle; if (bar == IntPtr.Zero) bar = FindWindow("Shell_TrayWnd", null);
    typeof(Reader).GetField("Only", Any).SetValue(null, ""); tick(bar); string held = Get<string>(r, "lastSig"); typeof(Reader).GetField("Only", Any).SetValue(null, "TYPONOM-SITE");
    Ok("the taskbar is not taken for the last app ", held.StartsWith("Nothingexplorer") && Get<object>(r, "el") == null);
    s.ToggleMute(name); tick(h); Ok("leaves out an excluded app (" + Get<string>(r, "away") + ")", Get<object>(r, "el") == null && Get<string>(r, "away") == Reader.Label(name));
    Ok("and remembers what it is called", File.ReadAllText(file).Contains("\"" + Reader.Label(name) + "\"") && new Settings().IsMuted(name)); s.ToggleMute(name); other.DestroyHandle();
    s.ToggleSite("google.com"); Ok("subdomains count, lookalikes don't", s.MutedSite("mail.google.com") == "google.com" && s.MutedSite("notgoogle.com") == null && s.MutedSite("google.com.evil.net") == null);
    Ok("calls the browser by its name (" + Reader.Label(name) + ")", Reader.Label(name) != name && Reader.Label("no-such-app") == "no-such-app");
  }
}
