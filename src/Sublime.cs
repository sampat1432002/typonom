using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

/// <summary>Talks to the Sublime Text add-on (Typonom.py). Sublime draws its own text and tells screen readers nothing, so this asks the add-on. Reader thread only.</summary>
class Sublime : IDisposable
{
    readonly string name, keyFile, key = Guid.NewGuid().ToString("N");
    NamedPipeServerStream pipe; IAsyncResult calling; DateTime again = DateTime.MinValue;
    readonly byte[] chunk = new byte[65536];
    string stamp = "";

    public string Text = "", File = ""; public long Id; public bool Whole, Code;      // Code: some of the selection, or of the file, was left out
    public Rect Field = Rect.Empty; public List<Rect> Lines = new List<Rect>();
    public int From = -1, To = -1;              // the selection
    Point origin; double dpi = 1;

    public Sublime(string pipeName, string dir) { name = pipeName; keyFile = Path.Combine(dir, name + ".key"); }
    public void Dispose() { HangUp(); try { System.IO.File.Delete(keyFile); } catch (Exception) { } }
    void HangUp() { if (pipe != null) pipe.Dispose(); pipe = null; calling = null; stamp = ""; }

    bool Ready()
    {
        if (pipe == null)
        {
            if (DateTime.UtcNow < again) return false;
            try
            {
                System.IO.File.WriteAllText(keyFile, key);
                PipeSecurity who = new PipeSecurity();
                who.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid, null), PipeAccessRights.FullControl, AccessControlType.Deny));
                who.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User, PipeAccessRights.FullControl, AccessControlType.Allow));
                pipe = new NamedPipeServerStream(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 65536, 65536, who);
                calling = pipe.BeginWaitForConnection(null, null);
            }
            catch (Exception) { HangUp(); again = DateTime.UtcNow.AddSeconds(5); return false; }
        }
        if (calling == null) return true;
        if (!calling.IsCompleted) return false;
        try { pipe.EndWaitForConnection(calling); calling = null; return true; } catch (IOException) { HangUp(); return false; }
    }

    static void Done(Task t) { if (!t.Wait(1500)) throw new TimeoutException(); }
    /// <summary>One question, one answer; null when the add-on isn't there or can't say.</summary>
    Dictionary<string, object> Ask(string what, Dictionary<string, object> q)
    {
        if (!Ready()) return null;
        try
        {
            q["do"] = what; q["key"] = key;
            byte[] b = new UTF8Encoding(false).GetBytes(Ink.Json(q) + "\n");
            Done(pipe.WriteAsync(b, 0, b.Length));
            MemoryStream all = new MemoryStream(); int n;
            do
            {
                Task<int> t = pipe.ReadAsync(chunk, 0, chunk.Length); Done(t); n = t.Result;
                if (n == 0) throw new IOException();
                all.Write(chunk, 0, n);
            } while (chunk[n - 1] != '\n');
            Dictionary<string, object> r = Ink.Obj(Encoding.UTF8.GetString(all.ToArray()));
            return Ink.Str(r, "ok") == "True" ? r : null;
        }
        catch (Exception) { HangUp(); return null; }       // Sublime closed or hung; the add-on calls again by itself
    }

    static double[] Nums(object o) { return ((object[])o).Select(delegate(object x) { return Convert.ToDouble(x); }).ToArray(); }
    Rect Place(object o) { double[] r = Nums(o); return new Rect(origin.X + r[0] * dpi, origin.Y + r[1] * dpi, Math.Max(0, r[2] * dpi), Math.Max(0, r[3] * dpi)); }

    /// <summary>Reads the file in front of that window. False when it isn't prose, or there is no add-on.</summary>
    public bool Look(IntPtr h)
    {
        Dictionary<string, object> r = Ask("look", new Dictionary<string, object> { { "have", stamp } });
        if (r == null || (Convert.ToInt64(r["hwnd"]) & 0xFFFFFFFF) != (h.ToInt64() & 0xFFFFFFFF)) return false;
        if (r.ContainsKey("text")) Text = Ink.Str(r, "text");
        stamp = Ink.Str(r, "stamp"); Id = Convert.ToInt64(r["id"]); File = Ink.Str(r, "name"); Whole = Ink.Str(r, "whole") == "True"; Code = Ink.Str(r, "code") == "True";
        origin = Native.Origin(h); dpi = Native.Dpi(origin);
        Field = Place(r["field"]); Lines = ((object[])r["lines"]).Select(delegate(object x) { Rect l = Place(x); l.Intersect(Field); return l; }).Where(delegate(Rect l) { return !l.IsEmpty; }).ToList();
        double[] s = Nums(r["sel"]); From = (int)s[0]; To = (int)s[1];
        return true;
    }

    /// <summary>Where each issue is on screen, one list per issue.</summary>
    public List<List<Rect>> Spots(List<Issue> issues)
    {
        Dictionary<string, object> r = issues.Count == 0 ? null : Ask("spots", new Dictionary<string, object> { { "stamp", stamp }, { "spots", issues.Take(60).Select(delegate(Issue i) { return new[] { i.Off, i.End }; }).ToArray() } });
        object[] at = r == null ? new object[0] : (object[])r["spots"];
        return issues.Select(delegate(Issue i, int n) { return n < at.Length ? ((object[])at[n]).Select(Place).ToList() : new List<Rect>(); }).ToList();
    }

    /// <summary>Replaces the words if they are still exactly there.</summary>
    public bool Swap(int at, string old, string with)
    {
        return Ask("swap", new Dictionary<string, object> { { "stamp", stamp }, { "at", at }, { "old", old }, { "new", with.Replace("\r\n", "\n").Replace('\r', '\n') } }) != null;
    }

    public static bool SelfTest()
    {
        string n = "Typonom.Test." + Guid.NewGuid().ToString("N"), dir = Path.GetTempPath(), heard = "";
        using (Sublime s = new Sublime(n, dir))
        {
            s.Look(IntPtr.Zero);
            Thread t = new Thread(delegate()
            {
                using (NamedPipeClientStream c = new NamedPipeClientStream(n))
                {
                    c.Connect(3000); StreamReader r = new StreamReader(c);
                    foreach (string say in new[] { "{\"ok\":true,\"hwnd\":0,\"id\":4,\"name\":\"a.txt\",\"stamp\":\"4.1\",\"whole\":true,\"code\":true,\"field\":[0,0,500,300],\"lines\":[[10,20,80.5,18]],\"sel\":[2,5],\"text\":\"teh cat\"}", "{\"ok\":false}" })
                    { heard += r.ReadLine(); byte[] b = Encoding.UTF8.GetBytes(say + "\n"); c.Write(b, 0, b.Length); }
                    c.WaitForPipeDrain();
                }
            }) { IsBackground = true };
            t.Start(); bool ok = false;
            for (int i = 0; i < 100 && !ok; i++) { ok = s.Look(IntPtr.Zero); if (!ok) Thread.Sleep(30); }
            ok = ok && s.Text == "teh cat" && s.Id == 4 && s.Lines.Count == 1 && Math.Abs(s.Lines[0].Height - 18 * s.dpi) < 0.01 && s.To == 5;
            return ok && s.Code && !s.Swap(0, "teh", "the") && heard.Contains(s.key) && heard.Contains("\"old\":\"teh\"");
        }
    }
}
