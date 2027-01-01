using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;

/// <summary>Colours, type and control styles. Follows the Windows light/dark setting.</summary>
static class Look
{
    public static bool Dark;
    static Color C(uint v) { return Color.FromRgb((byte)(v >> 16), (byte)(v >> 8), (byte)v); }
    static SolidColorBrush B(uint v) { SolidColorBrush b = new SolidColorBrush(C(v)); b.Freeze(); return b; }
    public static readonly FontFamily Ui = new FontFamily("Segoe UI Variable Text, Segoe UI"), Serif = new FontFamily("Sitka Text, Georgia"), Head = new FontFamily("Sitka Heading, Georgia"), Pen = new FontFamily("Segoe Print, Ink Free");

    public static string Label(string kind)
    {
        switch (kind) { case "spelling": return "Spelling"; case "grammar": return "Grammar"; case "punctuation": return "Punctuation"; case "clarity": return "Clarity"; case "tone": return "Tone"; default: return "Suggestion"; }
    }
    public static Color Mark(string kind) { return kind == "clarity" ? C(0x1D7FE0) : kind == "tone" ? C(0x9A4DE0) : C(0xE2304A); }

    public static void Load(ResourceDictionary r) { Load(r, null); }
    public static void Load(ResourceDictionary r, bool? force)
    {
        if (force != null) Dark = force.Value; else try { Dark = Convert.ToInt32(Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1)) == 0; } catch (Exception) { }
        r["Paper"] = B(Dark ? 0x1A2036u : 0xFFFFFFu); r["Text"] = B(Dark ? 0xEEF1FBu : 0x131A3Au); r["Muted"] = B(Dark ? 0xA3ADCBu : 0x5A6382u);
        r["Line"] = B(Dark ? 0x323B5Cu : 0xDCE2F0u); r["Wash"] = B(Dark ? 0x262E4Bu : 0xEEF2FBu); r["Hover"] = B(Dark ? 0x303A5Eu : 0xE0E7F8u);
        r["Ink"] = B(Dark ? 0x5673F5u : 0x2F4BD0u); r["InkHover"] = B(Dark ? 0x6A84FAu : 0x243CB0u); r["Good"] = B(Dark ? 0x5FD9BFu : 0x087A67u); r["Bad"] = B(Dark ? 0xFF8798u : 0xC21F39u);
    }

    public const string Styles = @"<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
<Style x:Key='Ring'><Setter Property='Control.Template'><Setter.Value><ControlTemplate><Rectangle Margin='-2' RadiusX='11' RadiusY='11' StrokeThickness='2' Stroke='{DynamicResource Ink}'/></ControlTemplate></Setter.Value></Setter></Style>
<Style x:Key='Quiet' TargetType='Button'>
 <Setter Property='Background' Value='{DynamicResource Wash}'/><Setter Property='Foreground' Value='{DynamicResource Text}'/><Setter Property='Padding' Value='12,6'/>
 <Setter Property='FontSize' Value='13'/><Setter Property='Cursor' Value='Hand'/><Setter Property='FocusVisualStyle' Value='{StaticResource Ring}'/><Setter Property='Tag' Value='{DynamicResource Hover}'/>
 <Setter Property='HorizontalContentAlignment' Value='Center'/>
 <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'>
  <Border x:Name='b' CornerRadius='9' Background='{TemplateBinding Background}' Padding='{TemplateBinding Padding}'><ContentPresenter HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' VerticalAlignment='Center'/></Border>
  <ControlTemplate.Triggers>
   <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Background' Value='{Binding Tag, RelativeSource={RelativeSource TemplatedParent}}'/></Trigger>
   <Trigger Property='IsPressed' Value='True'><Setter TargetName='b' Property='Opacity' Value='0.75'/></Trigger>
   <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.45'/></Trigger>
  </ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
</Style>
<Style x:Key='Main' TargetType='Button' BasedOn='{StaticResource Quiet}'>
 <Setter Property='Background' Value='{DynamicResource Ink}'/><Setter Property='Foreground' Value='White'/><Setter Property='Tag' Value='{DynamicResource InkHover}'/><Setter Property='FontWeight' Value='SemiBold'/>
</Style>
<Style x:Key='Row' TargetType='Button' BasedOn='{StaticResource Quiet}'><Setter Property='Background' Value='Transparent'/><Setter Property='Tag' Value='{DynamicResource Wash}'/><Setter Property='HorizontalContentAlignment' Value='Left'/><Setter Property='Padding' Value='10,7'/></Style>
<Style TargetType='TextBox'>
 <Setter Property='Foreground' Value='{DynamicResource Text}'/><Setter Property='CaretBrush' Value='{DynamicResource Text}'/><Setter Property='FontSize' Value='13'/>
 <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='TextBox'><Border x:Name='b' CornerRadius='9' BorderThickness='1.5' BorderBrush='{DynamicResource Line}' Background='{DynamicResource Paper}' Padding='9,6'><ScrollViewer x:Name='PART_ContentHost'/></Border>
  <ControlTemplate.Triggers><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='{DynamicResource Ink}'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
</Style>
<Style TargetType='ScrollBar'><Setter Property='Width' Value='8'/><Setter Property='MinWidth' Value='8'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'><Track x:Name='PART_Track' IsDirectionReversed='True'><Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'><Border CornerRadius='3' Margin='2,0,0,0' Background='{DynamicResource Line}'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb></Track></ControlTemplate></Setter.Value></Setter></Style>
</ResourceDictionary>";

    // ---- small builders ----
    public static TextBlock T(string s, double size, string brush)
    {
        TextBlock t = new TextBlock { Text = s, FontSize = size, TextWrapping = TextWrapping.Wrap }; t.SetResourceReference(TextBlock.ForegroundProperty, brush); return t;
    }
    public static Button Btn(object content, string style, Action click)
    {
        Button b = new Button { Content = content }; b.SetResourceReference(FrameworkElement.StyleProperty, style); b.Click += delegate { click(); }; return b;
    }
    /// <summary>The correction as a proofreader would mark it: struck through in pencil, the right word beside it.</summary>
    public static TextBlock Correction(Issue i, double size, int clip)
    {
        Func<string, string> cut = delegate(string s) { return s.Length > clip ? s.Substring(0, clip - 1) + "\u2026" : s; };
        TextBlock t = T("", size, "Text"); t.FontFamily = Serif;
        System.Windows.Documents.Run a = new System.Windows.Documents.Run(cut(i.Q));
        a.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty, "Muted");
        a.TextDecorations.Add(new TextDecoration(TextDecorationLocation.Strikethrough, new Pen(new SolidColorBrush(Mark(i.Kind)), 1.8), 0, TextDecorationUnit.FontRecommended, TextDecorationUnit.Pixel));
        t.Inlines.Add(a); t.Inlines.Add(new System.Windows.Documents.Run("  "));
        System.Windows.Documents.Run b = new System.Windows.Documents.Run(i.F.Trim().Length == 0 ? "remove" : cut(i.F)) { FontWeight = FontWeights.SemiBold };
        if (i.F.Trim().Length == 0) b.FontStyle = FontStyles.Italic;
        t.Inlines.Add(b); return t;
    }
}

/// <summary>A floating slip of paper: rounded, shadowed, never takes focus unless allowed to.</summary>
class Slip : Window
{
    protected readonly Border Paper = new Border { CornerRadius = new CornerRadius(14), Margin = new Thickness(14), BorderThickness = new Thickness(1) };
    public Slip(bool canActivate)
    {
        WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = null; ShowInTaskbar = false; ShowActivated = false; Topmost = true; ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.WidthAndHeight; FontFamily = Look.Ui; FontSize = 13; UseLayoutRounding = true; Left = Top = -20000;
        Paper.SetResourceReference(Border.BackgroundProperty, "Paper"); Paper.SetResourceReference(Border.BorderBrushProperty, "Line");
        Paper.Effect = new DropShadowEffect { BlurRadius = 18, ShadowDepth = 3, Direction = 270, Opacity = 0.28, Color = Color.FromRgb(11, 17, 48) };
        Content = Paper;
        Native.Float(this, false, canActivate);
    }
    /// <summary>Shows beside a spot on screen (physical pixels), flipping to whichever side has room.</summary>
    public void ShowNear(Rect anchor, bool above)
    {
        if (!IsVisible) Show();
        UpdateLayout();
        Point c = new Point(anchor.X + anchor.Width / 2, anchor.Y + anchor.Height / 2);
        double d = Native.Dpi(c), w = ActualWidth * d, h = ActualHeight * d, pad = 10 * d;
        Rect wa = Native.WorkArea(c);
        double y = above ? anchor.Top - h + pad : anchor.Bottom - pad;
        if (y < wa.Top) y = anchor.Bottom - pad;
        if (y + h > wa.Bottom + pad) y = Math.Max(wa.Top, anchor.Top - h + pad);
        double x = above ? c.X - w / 2 : anchor.Left - 24 * d;
        Native.Move(this, Math.Max(wa.Left, Math.Min(wa.Right - w, x)), y);
    }
    public Rect Bounds { get { if (!IsVisible) return Rect.Empty; Point a = PointToScreen(new Point(0, 0)), b = PointToScreen(new Point(ActualWidth, ActualHeight)); return new Rect(a, b); } }
}

/// <summary>Click-through layer that draws the ink underlines over the app being typed in.</summary>
class Underlines : Window
{
    class Layer : FrameworkElement
    {
        public List<Issue> Issues = new List<Issue>(); public Point Origin; public double Dpi = 1; public string Hot;
        protected override void OnRender(DrawingContext dc)
        {
            foreach (Issue i in Issues) foreach (Rect r in i.Rects)
                {
                    Color c = Look.Mark(i.Kind); double x = (r.X - Origin.X) / Dpi, y = (r.Bottom - Origin.Y) / Dpi, w = r.Width / Dpi;
                    if (i.Key + i.Off == Hot) dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(46, c.R, c.G, c.B)), null, new Rect(x - 2, (r.Y - Origin.Y) / Dpi, w + 4, r.Height / Dpi), 4, 4);
                    // One loose pen stroke: a slow wave, a little heavier in the middle.
                    StreamGeometry g = new StreamGeometry();
                    using (StreamGeometryContext s = g.Open())
                    {
                        s.BeginFigure(new Point(x, y), true, true);
                        for (double k = 6; k <= w + 5.9; k += 6) { double q = Math.Min(k, w); s.LineTo(new Point(x + q, y - 0.7 + Math.Sin((x + q) * 0.16) * 0.8), true, true); }
                        for (double k = w; k >= 0; k -= 6) s.LineTo(new Point(x + k, y + 1.3 + Math.Sin((x + k) * 0.16) * 0.8 + Math.Sin(Math.PI * k / Math.Max(1, w)) * 0.7), true, true);
                    }
                    g.Freeze(); dc.DrawGeometry(new SolidColorBrush(c), null, g);
                }
        }
    }
    readonly Layer layer = new Layer(); Rect placed;
    public Underlines()
    {
        WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = null; ShowInTaskbar = false; ShowActivated = false; Topmost = true; ResizeMode = ResizeMode.NoResize; IsHitTestVisible = false; Left = Top = -20000; Width = Height = 10;
        Content = layer; Native.Float(this, true, false);
    }
    public void Draw(List<Issue> issues, string hot)
    {
        Rect u = Rect.Empty; foreach (Issue i in issues) foreach (Rect r in i.Rects) u.Union(r);
        if (u.IsEmpty) { if (IsVisible) Hide(); return; }
        u.Inflate(8, 8);
        layer.Issues = issues; layer.Origin = u.TopLeft; layer.Dpi = Native.Dpi(new Point(u.X + u.Width / 2, u.Y + u.Height / 2)); layer.Hot = hot; layer.InvalidateVisual();
        if (!IsVisible) { Show(); placed = Rect.Empty; }
        if (placed != u) { Native.Place(this, u); placed = u; }
    }
}

class IssueCard : Slip
{
    public Issue Shown; public event Action<Issue> Fix; public event Action<Issue, bool> Dismiss;
    public IssueCard() : base(false) { Paper.Padding = new Thickness(16, 13, 16, 14); Paper.MaxWidth = 340; Paper.MinWidth = 230; }
    public void Present(Issue i, Rect word)
    {
        Shown = i;
        StackPanel s = new StackPanel(), kind = new StackPanel { Orientation = Orientation.Horizontal };
        kind.Children.Add(new Border { Width = 8, Height = 8, CornerRadius = new CornerRadius(4, 4, 4, 0), Background = new SolidColorBrush(Look.Mark(i.Kind)), Margin = new Thickness(0, 1, 7, 0), VerticalAlignment = VerticalAlignment.Center });
        TextBlock k = Look.T(Look.Label(i.Kind), 12, "Muted"); k.FontWeight = FontWeights.SemiBold; kind.Children.Add(k); s.Children.Add(kind);
        TextBlock c = Look.Correction(i, 19, 160); c.Margin = new Thickness(0, 7, 0, 5); s.Children.Add(c);
        if (i.Why.Length > 0) s.Children.Add(Look.T(i.Why, 13, "Muted"));
        StackPanel b = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 0) };
        b.Children.Add(Look.Btn("Fix", "Main", delegate { if (Fix != null) Fix(i); }));
        Button ig = Look.Btn("Ignore", "Quiet", delegate { if (Dismiss != null) Dismiss(i, false); }); ig.Margin = new Thickness(7, 0, 0, 0); b.Children.Add(ig);
        if (i.Kind == "spelling" && i.Q.IndexOf(' ') < 0) { Button l = Look.Btn("Add to dictionary", "Quiet", delegate { if (Dismiss != null) Dismiss(i, true); }); l.Margin = new Thickness(7, 0, 0, 0); b.Children.Add(l); }
        s.Children.Add(b); Paper.Child = s;
        ShowNear(word, false);
    }
    public void Away() { Shown = null; if (IsVisible) Hide(); }
}

/// <summary>What Typonom says, in its own handwriting. Buttons only when there is something to decide.</summary>
class Speech : Slip
{
    readonly DispatcherTimer gone = new DispatcherTimer(); public bool Sticky;
    public Speech() : base(false) { Paper.Padding = new Thickness(16, 10, 16, 11); Paper.MaxWidth = 330; gone.Tick += delegate { gone.Stop(); Hide(); }; }
    public void Say(string text, Rect pet, double seconds)
    {
        if (Sticky && IsVisible) return;
        TextBlock t = Look.T(text, 14, "Text"); t.FontFamily = Look.Pen; t.LineHeight = 23; Paper.Child = t;
        ShowNear(pet, true); gone.Stop(); gone.Interval = TimeSpan.FromSeconds(seconds); gone.Start();
    }
    public void Welcome(Rect pet, Action yes, Action no)
    {
        Sticky = true;
        StackPanel s = new StackPanel();
        TextBlock h = Look.T("I\u2019m Typonom. I eat typos.", 19, "Text"); h.FontFamily = Look.Pen; s.Children.Add(h);
        TextBlock b = Look.T("When you click into a text box, I read what\u2019s in it, including text that was already there, and send it to Claude through your own subscription. I look away from password fields, password managers and terminals, and I never save what you write.", 13, "Muted");
        b.Margin = new Thickness(0, 6, 0, 12); b.LineHeight = 19; s.Children.Add(b);
        StackPanel r = new StackPanel { Orientation = Orientation.Horizontal };
        r.Children.Add(Look.Btn("Start watching", "Main", delegate { Sticky = false; Hide(); yes(); }));
        Button n = Look.Btn("Not now", "Quiet", delegate { Sticky = false; Hide(); no(); }); n.Margin = new Thickness(8, 0, 0, 0); r.Children.Add(n);
        s.Children.Add(r); Paper.Child = s; ShowNear(pet, true);
    }
}

/// <summary>Opens when Typonom is clicked: every suggestion, and rewriting.</summary>
class PanelWindow : Slip
{
    readonly StackPanel body = new StackPanel(), list = new StackPanel(), rewrite = new StackPanel(); readonly WrapPanel places = new WrapPanel { Margin = new Thickness(-8, 4, 0, -4) };
    readonly TextBlock title = Look.T("", 20, "Text"), sub = Look.T("", 13, "Muted"), foot = Look.T("", 12, "Muted"), scopeLabel = Look.T("Rewrite", 13, "Text");
    readonly ScrollViewer scroll; readonly Button all, pause; readonly TextBox ask = new TextBox();
    readonly Settings settings; Scope scope; string sig = "", here = ""; int token; Rect anchor;
    public event Action<Issue> Fix; public event Action<Issue, bool> Dismiss; public event Action FixAll, PauseToggled, PetsWanted; public event Action<Point> MenuWanted;
    public Action<Action<Scope>> GetScope; public Action<string, string, Action<string, string>> Rewrite; public Action<Scope, string, Action<bool>> Replace; public Action<bool> Busy; public Func<List<KeyValuePair<string, Action>>> Places;
    static readonly string[,] Chips = {
        { "Improve", "Improve the writing: clearer, smoother, correct. Keep the length and tone close to the original." },
        { "Shorten", "Make it noticeably shorter while keeping every important point." },
        { "Friendlier", "Make it warmer and friendlier, still natural." },
        { "More formal", "Make it more formal and professional, not stiff." } };

    public PanelWindow(Settings s) : base(true)
    {
        settings = s; Title = "Typonom"; Paper.Width = 350; Paper.Padding = new Thickness(16, 14, 16, 12);
        title.FontFamily = Look.Head; title.FontWeight = FontWeights.SemiBold;
        Button x = Look.Btn("\u2715", "Row", Shut); x.Padding = new Thickness(9, 5, 9, 5); AutomationProperties.SetName(x, "Close");
        DockPanel head = new DockPanel(); DockPanel.SetDock(x, Dock.Right); head.Children.Add(x); StackPanel ht = new StackPanel(); ht.Children.Add(title); ht.Children.Add(sub); head.Children.Add(ht);
        body.Children.Add(head); body.Children.Add(places);
        scroll = new ScrollViewer { MaxHeight = 236, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = list, Margin = new Thickness(-10, 8, -8, 0), Focusable = false };
        body.Children.Add(scroll);
        all = Look.Btn("", "Main", delegate { if (FixAll != null) FixAll(); }); all.Margin = new Thickness(0, 10, 0, 0); all.Padding = new Thickness(12, 8, 12, 8); body.Children.Add(all);
        Border rule = new Border { Height = 1, Margin = new Thickness(0, 14, 0, 11) }; rule.SetResourceReference(Border.BackgroundProperty, "Line"); body.Children.Add(rule);
        body.Children.Add(rewrite); Idle();
        DockPanel f = new DockPanel { Margin = new Thickness(0, 12, 0, 0) };
        StackPanel fb = new StackPanel { Orientation = Orientation.Horizontal }; DockPanel.SetDock(fb, Dock.Right);
        Button pets = Look.Btn("Pets", "Row", delegate { if (PetsWanted != null) PetsWanted(); }); pets.Padding = new Thickness(8, 4, 8, 4); fb.Children.Add(pets);
        pause = Look.Btn("Pause", "Row", delegate { if (PauseToggled != null) PauseToggled(); }); pause.Padding = new Thickness(8, 4, 8, 4); fb.Children.Add(pause);
        Button more = Look.Btn("\u22EF", "Row", delegate { if (MenuWanted != null) MenuWanted(Native.Cursor()); }); more.Padding = new Thickness(8, 4, 8, 4); AutomationProperties.SetName(more, "More options"); fb.Children.Add(more);
        f.Children.Add(fb); foot.VerticalAlignment = VerticalAlignment.Center; f.Children.Add(foot); body.Children.Add(f);
        Paper.Child = body;
        PreviewKeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == Key.Escape) Shut(); };
        SizeChanged += delegate { if (IsVisible && !anchor.IsEmpty) ShowNear(anchor, true); };
    }
    protected override void OnClosing(System.ComponentModel.CancelEventArgs e) { e.Cancel = true; Shut(); }     // Alt+F4 puts it away; a closed WPF window can't come back
    public void Shut() { token++; Busy(false); Hide(); }
    public void Open(Rect pet)
    {
        anchor = pet; scope = null; Idle(); ShowNear(pet, true);
        GetScope(delegate(Scope s) { scope = s; scopeLabel.Text = s.IsSelection ? "Rewrite the selected text" : "Rewrite this text"; });
    }

    void Idle()
    {
        rewrite.Children.Clear(); scopeLabel.FontWeight = FontWeights.SemiBold; rewrite.Children.Add(scopeLabel);
        WrapPanel w = new WrapPanel { Margin = new Thickness(0, 7, 0, 3) };
        for (int i = 0; i < Chips.GetLength(0); i++) { string how = Chips[i, 1]; Button b = Look.Btn(Chips[i, 0], "Quiet", delegate { Go(how); }); b.Margin = new Thickness(0, 0, 6, 6); b.Padding = new Thickness(10, 6, 10, 6); w.Children.Add(b); }
        rewrite.Children.Add(w);
        TextBlock hint = Look.T("Or tell Typonom how: \u201Ctranslate to Spanish\u201D", 13, "Muted"); hint.IsHitTestVisible = false; hint.Margin = new Thickness(12, 0, 0, 0); hint.VerticalAlignment = VerticalAlignment.Center;
        if (ask.Parent != null) ((Panel)ask.Parent).Children.Remove(ask);
        ask.Text = ""; AutomationProperties.SetName(ask, "Tell Typonom how to rewrite");
        ask.TextChanged += delegate { hint.Visibility = ask.Text.Length > 0 ? Visibility.Collapsed : Visibility.Visible; };
        ask.KeyDown -= AskKey; ask.KeyDown += AskKey;
        Grid g = new Grid(); g.Children.Add(ask); g.Children.Add(hint); rewrite.Children.Add(g);
    }
    void AskKey(object o, KeyEventArgs e) { if (e.Key == Key.Enter && ask.Text.Trim().Length > 0) Go(ask.Text.Trim()); }

    void Go(string how)
    {
        // Ask again now: the text may have been fixed or edited since the panel opened.
        int mine = ++token;
        GetScope(delegate(Scope s)
        {
            if (mine != token) return;
            scope = s; scopeLabel.Text = s.IsSelection ? "Rewrite the selected text" : "Rewrite this text";
            if (s.Problem != null) { Note(s.Problem, null); return; }
            Work(s, how, mine);
        });
    }
    void Work(Scope s, string how, int mine)
    {
        Busy(true);
        rewrite.Children.Clear(); rewrite.Children.Add(Look.T("Rewriting\u2026", 13, "Muted"));
        Rewrite(s.Text, how, delegate(string result, string error)
        {
            if (mine != token) return;
            Busy(false);
            if (error != null) { Note(error, null); return; }
            rewrite.Children.Clear();
            TextBox t = new TextBox { Text = result, TextWrapping = TextWrapping.Wrap, AcceptsReturn = true, MaxHeight = 210, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, FontFamily = Look.Serif, FontSize = 14 };
            AutomationProperties.SetName(t, "Rewritten text"); rewrite.Children.Add(t);
            StackPanel b = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 9, 0, 0) };
            b.Children.Add(Look.Btn("Replace", "Main", delegate
            {
                string now = t.Text;
                Replace(s, now, delegate(bool ok) { if (ok) Shut(); else Note("That text changed or won\u2019t let me edit it. Copy the rewrite and paste it yourself.", now); });
            }));
            Button c = Look.Btn("Copy", "Quiet", delegate { Copy(t.Text); }); c.Margin = new Thickness(7, 0, 0, 0); b.Children.Add(c);
            Button k = Look.Btn("Back", "Quiet", Idle); k.Margin = new Thickness(7, 0, 0, 0); b.Children.Add(k);
            rewrite.Children.Add(b);
        });
    }
    static void Copy(string s) { try { Clipboard.SetDataObject(s, true); } catch (System.Runtime.InteropServices.COMException) { } }
    void Note(string s, string copy)
    {
        rewrite.Children.Clear(); rewrite.Children.Add(Look.T(s, 13, "Text"));
        StackPanel b = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 9, 0, 0) };
        if (copy != null) { Button c = Look.Btn("Copy", "Main", delegate { Copy(copy); }); c.Margin = new Thickness(0, 0, 7, 0); b.Children.Add(c); }
        b.Children.Add(Look.Btn("Back", "Quiet", delegate { Idle(); GetScope(delegate(Scope n) { scope = n; }); })); rewrite.Children.Add(b);
    }

    public void Show(View v)
    {
        pause.Content = settings.Paused ? "Resume" : "Pause";
        foot.Text = settings.Eaten + (settings.Eaten == 1 ? " typo eaten" : " typos eaten") + (ClaudeProc.LimitUsed >= 0 ? " \u00B7 " + Math.Round(ClaudeProc.LimitUsed * 100) + "% of your 5-hour limit used" : "");
        List<KeyValuePair<string, Action>> where = Places();
        string spot = v.App + "|" + v.Site + "|" + string.Join("|", where.Select(delegate(KeyValuePair<string, Action> p) { return p.Key; }));
        if (spot != here)
        {
            here = spot; places.Children.Clear();
            foreach (KeyValuePair<string, Action> p in where)
            {
                string t = p.Key; Button b = Look.Btn(new TextBlock { Text = t, FontSize = 12, MaxWidth = 290, TextTrimming = TextTrimming.CharacterEllipsis }, "Row", p.Value);
                b.Padding = new Thickness(8, 4, 8, 4); b.ToolTip = t; AutomationProperties.SetName(b, t); places.Children.Add(b);
            }
        }
        int n = v.Issues.Count;
        title.Text = settings.Paused ? "Paused" : v.Problem != null ? "Can\u2019t check right now" : v.Sight == Sight.LookingAway ? "Looking away" : v.Sight == Sight.Nothing ? "Click into some text"
            : n > 0 ? n + (n == 1 ? " suggestion" : " suggestions") : v.Checking ? "Reading\u2026" : v.Clean ? "Looks clean" : "Keep typing";
        sub.Text = settings.Paused ? "I\u2019m not reading anything." : v.Problem != null ? v.Problem : v.Sight == Sight.LookingAway ? "I don\u2019t read " + v.Away + "." : v.Sight == Sight.Nothing ? Reader.IsEditor(v.App) ? "I don\u2019t read code. Select some text and press Ctrl+Alt+B to fix it." : "I\u2019ll check it as you write." : "Reads as " + v.Tone + ".";
        all.Visibility = scroll.Visibility = n > 0 ? Visibility.Visible : Visibility.Collapsed; all.Content = n == 1 ? "Fix it" : "Fix all " + n;
        string now = string.Join("|", v.Issues.Select(delegate(Issue i) { return i.Key + i.Off; }));
        if (now == sig) return; sig = now;
        list.Children.Clear();
        foreach (Issue it in v.Issues)
        {
            Issue i = it; DockPanel row = new DockPanel();
            Button no = Look.Btn("Ignore", "Row", delegate { if (Dismiss != null) Dismiss(i, false); }); no.FontSize = 12; no.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(no, Dock.Right); row.Children.Add(no);
            Button b = Look.Btn(Look.Correction(i, 15, 60), "Row", delegate { if (Fix != null) Fix(i); }); b.ToolTip = i.Why; AutomationProperties.SetName(b, "Fix " + i.Q + " to " + i.F); row.Children.Add(b);
            list.Children.Add(row);
        }
    }
}

/// <summary>Four live pets to choose from. The one under the mouse shows off.</summary>
class PetPicker : Slip
{
    readonly List<PetBody> pets = new List<PetBody>(); readonly List<Button> cards = new List<Button>();
    readonly DispatcherTimer play = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) }; readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew(); double last;
    public event Action<string> Chosen; public event Action GuideWanted;
    public PetPicker() : base(true)
    {
        Title = "Choose a pet"; Paper.Padding = new Thickness(16, 14, 16, 16); Paper.Width = 372;
        StackPanel s = new StackPanel(); DockPanel head = new DockPanel();
        Button x = Look.Btn("\u2715", "Row", Hide); x.Padding = new Thickness(9, 5, 9, 5); AutomationProperties.SetName(x, "Close"); DockPanel.SetDock(x, Dock.Right); head.Children.Add(x);
        TextBlock h = Look.T("Choose a pet", 20, "Text"); h.FontFamily = Look.Head; h.FontWeight = FontWeights.SemiBold; head.Children.Add(h); s.Children.Add(head);
        System.Windows.Controls.Primitives.UniformGrid g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, Margin = new Thickness(-4, 8, -4, -4) };
        foreach (string[] b in PetBody.Breeds)
        {
            string key = b[0]; PetBody body = new PetBody { Breed = key, IsHitTestVisible = false }; pets.Add(body);
            Canvas stage = new Canvas { Width = 130, Height = 112, ClipToBounds = true, HorizontalAlignment = HorizontalAlignment.Center }; Canvas.SetLeft(body, 65 - PetBody.Size / 2); Canvas.SetTop(body, 106 - PetBody.GroundY); stage.Children.Add(body);
            StackPanel c = new StackPanel(); c.Children.Add(stage);
            TextBlock n = Look.T(b[1], 14, "Text"); n.FontWeight = FontWeights.SemiBold; n.TextAlignment = TextAlignment.Center; c.Children.Add(n);
            TextBlock d = Look.T(b[2], 12, "Muted"); d.TextAlignment = TextAlignment.Center; c.Children.Add(d);
            Button k = Look.Btn(c, "Quiet", delegate { Hide(); if (Chosen != null) Chosen(key); }); k.Margin = new Thickness(4); k.Padding = new Thickness(8, 8, 8, 12); AutomationProperties.SetName(k, b[1] + ". " + b[2]);
            k.MouseEnter += delegate { body.Bump(5); body.Splash(5); }; cards.Add(k); g.Children.Add(k);
        }
        s.Children.Add(g); Button learn = Look.Btn("What makes them angry, shy or sleepy?", "Row", delegate { if (GuideWanted != null) GuideWanted(); }); learn.HorizontalAlignment = HorizontalAlignment.Center; learn.Margin = new Thickness(0, 10, 0, -8); s.Children.Add(learn); Paper.Child = s;
        play.Tick += delegate
        {
            double now = clock.Elapsed.TotalSeconds, dt = Math.Min(0.05, now - last); last = now;
            for (int i = 0; i < pets.Count; i++)
            {
                bool on = cards[i].IsMouseOver || cards[i].IsKeyboardFocused; double u = now % 4.5; PetBody p = pets[i];
                p.Mood = !on ? Mood.Idle : u < 1.8 ? Mood.Thinking : u < 3 ? Mood.Found : Mood.Happy; p.Count = on && u >= 1.8 && u < 3 ? 2 : 0;
                Point m = Mouse.GetPosition(p); p.Look = new Vector((m.X - PetBody.Size / 2) / 110, (m.Y - PetBody.GroundY + 50) / 110); p.Step(dt, new Vector());
            }
        };
        IsVisibleChanged += delegate { if (IsVisible) { last = clock.Elapsed.TotalSeconds; play.Start(); } else play.Stop(); };
        PreviewKeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == Key.Escape) Hide(); };
        Deactivated += delegate { Hide(); };
    }
    protected override void OnClosing(System.ComponentModel.CancelEventArgs e) { e.Cancel = true; Hide(); }
    public void Open(Rect pet, string current)
    {
        for (int i = 0; i < cards.Count; i++) { cards[i].SetResourceReference(Control.BackgroundProperty, PetBody.Breeds[i][0] == current ? "Hover" : "Wash"); }
        ShowNear(pet, true); Activate();
    }
}
