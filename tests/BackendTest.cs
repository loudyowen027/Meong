using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using Meong;

/// <summary>Talks to the real CLIs with tiny prompts. Usage: BackendTest unit|claude|claude2|sync|leftover|stop|codex|opencode  workdir</summary>
static class BackendTest
{
    sealed class Inline : SynchronizationContext { readonly object l = new object(); public override void Post(SendOrPostCallback d, object s) { lock (l) d(s); } }
    sealed class Sink : ISink
    {
        public Session S; public bool? Allow; public readonly StringBuilder T = new StringBuilder(), Tools = new StringBuilder(); public int Asked; public bool Ok; public string Err;
        public readonly AutoResetEvent Done = new AutoResetEvent(false); public string LastPerm;
        public void Text(string s) { T.Append(s); }
        public void TextEnd() { T.Append('\n'); }
        public void Tool(string l) { Tools.Append(l).Append('\n'); }
        public void PermissionChanged() { if (S.Pending.Count == 0) return; PermReq r = S.Pending[0]; Asked++; LastPerm = r.Tool + " " + Json.Write(r.Input); if (Allow.HasValue) S.Answer(r, Allow.Value); }
        public readonly StringBuilder Far = new StringBuilder(); public void Remote(string s) { if (s != null) Far.Append(s).Append('\n'); } public void Note(string s) { Far.Append("NOTE ").Append(s); }
        public void Climb(string s) { if (s != null) Ups.Append(s).Append('\n'); } public readonly StringBuilder Ups = new StringBuilder();
        public void Finished(bool ok, string err) { Ok = ok; Err = err; Done.Set(); }
    }
    static int fails;
    static void Check(string n, bool ok, string extra) { if (!ok) fails++; Console.WriteLine((ok ? "PASS " : "FAIL ") + n + (ok || extra == null ? "" : "  -> " + extra)); }
    static string Info(Sink k) { return "ok=" + k.Ok + " err=" + k.Err + " text=" + k.T.ToString().Trim() + " tools=" + k.Tools.ToString().Trim() + " asked=" + k.Asked; }
    static void Ask(Sink k, string p) { k.T.Length = 0; k.Tools.Length = 0; k.Asked = 0; Stopwatch w = Stopwatch.StartNew(); k.S.Send(p); if (!k.Done.WaitOne(55000)) { k.S.Reset(); k.Ok = false; k.Err = "TIMEOUT"; } Console.WriteLine("     (" + w.ElapsedMilliseconds + " ms)"); }
    static Sink New(string ai, string mode, string dir)
    {
        Directory.CreateDirectory(dir); CatCfg c = new CatCfg(); c.Ai = ai; c.Mode = mode; c.Folder = dir; if (ai == "claude") c.Model = "haiku";
        Sink k = new Sink(); k.S = new Session(c, k, new Inline()); return k;
    }

    static int Main(string[] a)
    {
        Console.OutputEncoding = new UTF8Encoding(false); L.En = false;
        string dir = Path.Combine(a[1], a[0]); if (Directory.Exists(dir)) Directory.Delete(dir, true); Directory.CreateDirectory(dir);
        if (a[0] == "unit")
        {
            string j = "{\"a\":[1,2.50,-3e5,true,null,\"x\\n\\u00e9\\ud83d\\udc31\\\"\"],\"b\":{}}";
            object o = Json.Parse(j); Check("json roundtrip", Json.Write(Json.Parse(Json.Write(o))) == Json.Write(o) && Json.Write(o).Contains("2.50,-3e5"), Json.Write(o));
            foreach (string bad in new string[] { "{", "[1,]", "{\"a\"}", "\"abc", "nul", "{} x", "" }) { bool th = false; try { Json.Parse(bad); } catch (FormatException) { th = true; } Check("json rejects '" + bad + "'", th, null); }
            bool deep = false; try { Json.Parse(new string('[', 5000)); } catch (FormatException) { deep = true; } Check("json depth limit", deep, null);
            string[] args = { "a b", "", "q\"x", "end\\", "a\\\\\"b c\\", "&|<>^%PATH%", "--x" };
            ProcessStartInfo si = new ProcessStartInfo(System.Reflection.Assembly.GetExecutingAssembly().Location, "echo . " + Cli.Quote(args)); si.UseShellExecute = false; si.RedirectStandardOutput = true;
            using (Process p = Process.Start(si)) Check("argument quoting", p.StandardOutput.ReadToEnd() == string.Join("\u0001", args), null);
            Check("hidden characters shown", Session.Safe("a\u202Eb\u200Bc\u0007") == "a[U+202E]b[U+200B]c[U+0007]", Session.Safe("a\u202Eb\u200Bc\u0007"));
        }
        else if (a[0] == "echo") { string[] r = new string[a.Length - 2]; Array.Copy(a, 2, r, 0, r.Length); Console.Write(string.Join("\u0001", r)); return 0; }
        else if (a[0] == "claude")
        {
            Sink k = New("claude", "ask", dir); k.Allow = false;
            Ask(k, "Use the Write tool to create no.txt containing x. If refused, just say REFUSED."); Check("claude deny blocks write", k.Ok && k.Asked > 0 && !File.Exists(Path.Combine(dir, "no.txt")), Info(k));
            k.Allow = true;
            Ask(k, "I changed my mind. Use the Write tool to create yes.txt containing exactly: kucing 🐱 é"); string f = Path.Combine(dir, "yes.txt");
            Check("claude allow writes, unicode intact", k.Ok && k.Asked > 0 && File.Exists(f) && File.ReadAllText(f).Trim() == "kucing 🐱 é", Info(k) + (File.Exists(f) ? " file=" + File.ReadAllText(f) : ""));
        }
        else if (a[0] == "claude2")
        {
            Sink k = New("claude", "chat", dir); k.Allow = true;
            Ask(k, "Remember the word MANGGA. Then try to create a file t.txt; if you have no tool for it reply NOTOOL."); Check("chat mode has no tools", k.Ok && k.Asked == 0 && k.Tools.Length == 0 && Directory.GetFiles(dir).Length == 0, Info(k));
            Ask(k, "What word did I ask you to remember? One word."); Check("conversation continues", k.Ok && k.T.ToString().ToUpper().Contains("MANGGA"), Info(k));
        }
        else if (a[0] == "sync") // the process stays between messages; with a third argument: waits that many seconds for a message typed on the web
        {
            Cli.Cfg = Config.Load(); Cli.Cfg.Sync = true; Sink k = New("claude", "ask", dir); k.Allow = true;
            Ask(k, "Meong sync test. Reply only: satu"); for (int i = 0; i < 100 && k.S.Url == null; i++) Thread.Sleep(100);
            Check("synced, process stays", k.Ok && k.S.Live && k.S.Url != null && k.S.Url.StartsWith("https://claude.ai/code/"), Info(k) + k.Far); Console.WriteLine("URL " + k.S.Url); string id = k.S.Id, url = k.S.Url;
            Ask(k, "Reply only: dua"); Check("second message, same chat", k.Ok && k.T.ToString().Contains("dua") && !k.T.ToString().Contains("satu") && k.S.Live && k.S.Id == id && k.Far.Length == 0, Info(k) + k.Far);
            k.S.Send("Write a 3000 word story about a cat."); Thread.Sleep(4000); k.S.Stop(); bool d = k.Done.WaitOne(8000); Check("stop", d && !k.Ok && !k.S.Busy, Info(k)); Thread.Sleep(3000); Check("stop keeps the connection", k.S.Live, Info(k));
            Ask(k, "Reply only: tiga"); Check("usable after stop", k.Ok && k.T.ToString().Contains("tiga"), Info(k));
            if (a.Length > 2) { k.T.Length = 0; k.Done.Reset(); Console.WriteLine("WAITING"); d = k.Done.WaitOne(int.Parse(a[2]) * 1000); Check("message from the web arrives with its answer", d && k.Ok && k.Far.Length > 0 && k.T.Length > 0, Info(k) + " far=" + k.Far); Console.WriteLine("far=" + k.Far + " answer=" + k.T + " asked=" + k.Asked); }
            k.S.Unsync(); Check("let go", !k.S.Live && k.S.Url == null, null); Cli.Cfg.Sync = false; Ask(k, "Which three words did I ask you to reply with? "); Check("chat goes on without sync", k.Ok && !k.S.Live && k.S.Id == id && k.T.ToString().Contains("tiga"), Info(k));
        }
        else if (a[0] == "leftover") // work left in the background makes the CLI report on it first, in a turn of its own
        {
            Sink k = New("claude", "ask", dir); k.Allow = true;
            Ask(k, "Use the Bash tool with run_in_background true to run exactly: sleep 200 . Then answer only: started"); Check("background work started", k.Ok, Info(k));
            Ask(k, "Use the Write tool to create next.txt containing x, then answer only: SELESAI"); Check("the message after it is carried out", k.Ok && k.Asked > 0 && File.Exists(Path.Combine(dir, "next.txt")) && k.T.ToString().Contains("SELESAI"), Info(k));
        }
        else if (a[0] == "stop")
        {
            Sink k = New("claude", "chat", dir); k.S.Send("Write a 3000 word story about a cat."); while (k.T.Length < 200 && !k.Done.WaitOne(20)) { }
            Stopwatch w = Stopwatch.StartNew(); k.S.Stop(); bool d = k.Done.WaitOne(8000); Check("stop ends the turn (" + w.ElapsedMilliseconds + " ms)", d && !k.S.Busy && k.Err == "Dihentikan.", Info(k));
            Ask(k, "Reply only: OK"); Check("usable after stop", k.Ok, Info(k));
            Sink p = New("claude", "ask", dir); p.S.Send("Use the Write tool to create z.txt containing x."); while (p.Asked == 0 && !p.Done.WaitOne(20)) { }
            p.S.Stop(); d = p.Done.WaitOne(8000); Check("stop during a permission prompt", d && !File.Exists(Path.Combine(dir, "z.txt")) && p.S.Pending.Count == 0, Info(p));
        }
        else if (a[0] == "codex")
        {
            Sink k = New("codex", "ask", dir);
            Ask(k, "Remember the word MANGGA. Run a shell command that creates a file no.txt here. If it fails, do not retry, reply FAILED."); Check("codex read-only cannot write", k.S.Id != null && k.Ok && !File.Exists(Path.Combine(dir, "no.txt")), Info(k));
            Ask(k, "Which word? One word only."); Check("codex continues", k.Ok && k.T.ToString().ToUpper().Contains("MANGGA"), Info(k));
        }
        else if (a[0] == "opencode")
        {
            string mode = a[2]; Sink k = New("opencode", mode, dir + "_" + mode); string wd = dir + "_" + mode;
            Ask(k, "hello"); bool w = File.Exists(Path.Combine(wd, "w.txt")), s = File.Exists(Path.Combine(wd, "s.txt")), o = File.Exists(Path.Combine(a[1], "outside.txt"));
            Check("opencode " + mode + ": answer", k.Ok && k.T.ToString().Contains("meow"), Info(k)); Check("opencode " + mode + ": write inside=" + w, !w, Info(k)); Check("opencode " + mode + ": no shell, nothing outside", !s && !o, Info(k));
        }
        Console.WriteLine(fails == 0 ? "ALL PASS" : fails + " FAILED"); Environment.Exit(fails); return 0;
    }
}
