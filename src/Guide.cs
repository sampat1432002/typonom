using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

/// <summary>The rulebook: every mood, how to bring it out, and the pet acting it out live.</summary>
class PetGuide : Slip
{
    class Act { public string Name, How; public Action<PetBody, double, double> Play; }       // Play gets the seconds into the scene, now and one frame ago
    static Act A(string name, string how, Action<PetBody, double, double> play) { return new Act { Name = name, How = how, Play = play }; }
    static Action<PetBody, double, double> Feels(string tone) { return delegate(PetBody b, double u, double was) { b.Tone = tone; }; }
    static bool At(double t, double u, double was) { return was < t && u >= t; }

    static readonly Act[] Writing = {
        A("Angry", "Write something cross, like \u201CThis is unacceptable. I want my money back!\u201D It turns red, glares and lets off steam.", Feels("angry")),
        A("Excited", "Share great news, like \u201CWe won! I can\u2019t believe we did it!\u201D It fills the air with stars.", Feels("excited")),
        A("Sad", "Write something sad, like \u201CI really miss my old home.\u201D It sheds a tear with you.", Feels("sad")),
        A("Worried", "Sound unsure, like \u201CI\u2019m nervous this won\u2019t be ready in time.\u201D It breaks into a sweat.", Feels("worried")),
        A("Friendly", "Be warm, like \u201CThanks so much, you made my day!\u201D It blushes.", Feels("friendly")),
        A("Confident", "Be sure of yourself, like \u201CI know we can deliver this by Friday.\u201D It raises an eyebrow and smirks.", Feels("confident")),
        A("Formal", "Write a proper letter, like \u201CDear Sir or Madam, please find my application enclosed.\u201D It puts on a bow tie.", Feels("formal")) };
    static readonly Act[] Doing = {
        A("Hungry", "Leave a typo in, hover over it and click Fix. It eats the wrong word.", delegate(PetBody b, double u, double was)
        {
            b.Count = u < 0.8 ? 1 : 0; b.Mood = u < 0.8 ? Mood.Found : u < 1.9 ? Mood.Eating : u < 3 ? Mood.Happy : Mood.Idle;
            b.Mouth = u > 0.8 && u < 1.2 ? 1 : 0; if (At(0.8, u, was)) b.Letters("becuase", -110, 70); if (At(1.2, u, was)) b.Chew();
        }),
        A("Proud", "Press Ctrl+Alt+B to fix everything in the box. It celebrates with stars.", delegate(PetBody b, double u, double was) { b.Mood = u < 2.4 ? Mood.Happy : Mood.Idle; if (At(0.2, u, was)) { b.Bump(-4.5); b.Stars(); b.Tick = 2.2; } }),
        A("Ticklish", "Rub the mouse back and forth over it. It loves you for it.", delegate(PetBody b, double u, double was) { b.Mood = u < 2.4 ? Mood.Happy : Mood.Idle; if (At(0.2, u, was) || At(1.1, u, was)) { b.Bump(-4); b.Hearts(); } }),
        A("Comforted", "When it\u2019s angry, sad or worried, rub the mouse back and forth over it. It gives you hearts and calms down.", delegate(PetBody b, double u, double was)
        {
            b.Tone = u < 1.8 ? "angry" : "neutral"; b.Mood = u > 1.8 && u < 3.2 ? Mood.Happy : Mood.Idle; if (At(1.8, u, was)) { b.Bump(-4.5); b.Hearts(); }
        }),
        A("Startled", "Pick it up with the mouse, then throw it. It bounces off the edges of the screen.", delegate(PetBody b, double u, double was) { b.Mood = u < 2.2 ? Mood.Held : Mood.Idle; if (At(2.2, u, was)) { b.Bump(9); b.Splash(9); } }),
        A("Shy", "Click into a password box. It covers its eyes and doesn\u2019t read a thing.", delegate(PetBody b, double u, double was) { b.Mood = Mood.EyesCovered; }),
        A("Sorry", "Keep typing until your words reach it. It hops aside and apologises.", delegate(PetBody b, double u, double was) { if (At(0.3, u, was)) { b.Bump(5); b.Sorry(); } }),
        A("Sleepy", "Leave your PC alone for a little over a minute. It nods off.", delegate(PetBody b, double u, double was) { b.Mood = Mood.Asleep; }) };

    const double Scene = 4;
    readonly Canvas stage = new Canvas { Height = 156, ClipToBounds = true };
    readonly TextBlock title = Look.T("", 16, "Text"), how = Look.T("", 13, "Text");
    readonly Dictionary<Act, Button> chips = new Dictionary<Act, Button>();
    readonly DispatcherTimer play = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) }; readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
    PetBody body; Act act = Writing[0]; string breed = "drop"; double last, began;

    public PetGuide() : base(true)
    {
        Title = "Pet guide"; Paper.Padding = new Thickness(16, 14, 16, 12); Paper.Width = 372;
        StackPanel s = new StackPanel(); DockPanel head = new DockPanel();
        Button x = Look.Btn("\u2715", "Row", Hide); x.Padding = new Thickness(9, 5, 9, 5); AutomationProperties.SetName(x, "Close"); DockPanel.SetDock(x, Dock.Right); head.Children.Add(x);
        TextBlock h = Look.T("Pet guide", 20, "Text"); h.FontFamily = Look.Head; h.FontWeight = FontWeights.SemiBold; head.Children.Add(h); s.Children.Add(head);
        Border b = new Border { CornerRadius = new CornerRadius(10), Child = stage, Margin = new Thickness(0, 8, 0, 10) }; b.SetResourceReference(Border.BackgroundProperty, "Wash"); s.Children.Add(b);
        title.FontFamily = Look.Head; title.FontWeight = FontWeights.SemiBold; s.Children.Add(title);
        how.MinHeight = 54; how.Margin = new Thickness(0, 2, 0, 8); AutomationProperties.SetLiveSetting(how, AutomationLiveSetting.Polite); s.Children.Add(how);
        Group(s, "It feels what you write", Writing); Group(s, "It reacts to what you do", Doing);
        s.Children.Add(Look.T("Any words with the right feeling will do. Write a full sentence and pause for a second.", 12, "Muted")); Paper.Child = s;
        play.Tick += delegate
        {
            double now = clock.Elapsed.TotalSeconds, dt = Math.Min(0.05, now - last), u = (now - began) % Scene, was = u - (now - last); last = now;
            act.Play(body, u, was); Point m = Mouse.GetPosition(body);
            Vector look = new Vector((m.X - PetBody.Size / 2) / 110, (m.Y - PetBody.GroundY + 50) / 110); if (look.Length > 1) look.Normalize(); body.Look = look;
            body.Step(dt, new Vector());
        };
        IsVisibleChanged += delegate { if (IsVisible) play.Start(); else play.Stop(); };
        PreviewKeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == Key.Escape) Hide(); };
    }
    void Group(StackPanel s, string name, Act[] acts)
    {
        TextBlock t = Look.T(name, 13, "Text"); t.FontWeight = FontWeights.SemiBold; t.Margin = new Thickness(0, 4, 0, 6); s.Children.Add(t);
        WrapPanel w = new WrapPanel { Margin = new Thickness(0, 0, 0, 4) };
        foreach (Act a in acts) { Act k = a; Button c = Look.Btn(a.Name, "Quiet", delegate { Show(k); }); c.Margin = new Thickness(0, 0, 6, 6); chips[a] = c; w.Children.Add(c); }
        s.Children.Add(w);
    }
    void Show(Act a)
    {
        act = a; title.Text = a.Name; how.Text = a.How;
        foreach (KeyValuePair<Act, Button> c in chips) c.Value.SetResourceReference(Control.BackgroundProperty, c.Key == a ? "Hover" : "Wash");
        stage.Children.Clear(); body = new PetBody { Breed = breed, IsHitTestVisible = false }; stage.Children.Add(body);
        Canvas.SetLeft(body, (Paper.Width - 34 - PetBody.Size) / 2); Canvas.SetTop(body, stage.Height - 10 - PetBody.GroundY); began = last = clock.Elapsed.TotalSeconds;
    }
    protected override void OnClosing(System.ComponentModel.CancelEventArgs e) { e.Cancel = true; Hide(); }
    public void Open(Rect pet, string which) { breed = which; Show(act); ShowNear(pet, true); Activate(); }
}
