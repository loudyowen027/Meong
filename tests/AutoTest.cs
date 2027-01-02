// The model "Auto" with a stand-in for the Claude CLI, so nothing goes to an AI. Run through jalan.sh: "AutoTest all".
using System; using System.Collections.Generic; using System.IO; using System.Reflection; using System.Text; using System.Threading; using System.Windows.Forms; using Meong;
static class AutoTest {
  static int fails;
  static void Check(string n, bool ok, object x) { if (!ok) fails++; Console.WriteLine((ok ? "PASS " : "FAIL ") + n + (ok ? "" : " -> " + x)); }
  static object F(object o, string n) { return o.GetType().GetField(n, BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Public).GetValue(o); }
  static object M(object o, string n, params object[] a) { return o.GetType().GetMethod(n, BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Public).Invoke(o, a); }
  static void Out(params object[] kv) { Console.Out.Write(Json.Write(Json.Obj(kv)) + "\n"); Console.Out.Flush(); }
  static void Turn(object content) { Out("type", "assistant", "message", Json.Obj("content", content)); }

  /// <summary>What the stand-in does is written in the message: "id=mark" per level.</summary>
  static int Fake(string[] a) {
    Console.SetOut(new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)));
    if (Array.IndexOf(a, "-p") < 0 || Array.IndexOf(a, "--no-session-persistence") >= 0) return 1; // login check, list of models
    string model = a[Array.IndexOf(a, "--model") + 1], effort = a[Array.IndexOf(a, "--effort") + 1], me = model + " " + effort, home = Environment.GetEnvironmentVariable("MEONG_DIR");
    StreamReader r = new StreamReader(Console.OpenStandardInput(), new UTF8Encoding(false)); string said = null, line;
    while (said == null && (line = r.ReadLine()) != null) { object o = Json.Parse(line); if (Json.S(o, "type") == "user") said = Json.S(o, "message", "content"); }
    if (said == null) return 0;
    string plan = Path.Combine(home, "plan.txt"); if (!said.StartsWith("[Automatic")) File.WriteAllText(plan, said); string task = File.ReadAllText(plan);
    File.AppendAllText(Path.Combine(home, "calls.txt"), me + (Array.IndexOf(a, "--resume") >= 0 ? " resume" : " new") + " | " + said + "\n");
    Out("type", "system", "subtype", "init", "session_id", "fake1");
    foreach (string step in task.Split(';')) {
      int e = step.IndexOf('='); if (e < 0 || step.Substring(0, e).Trim() != me) continue; string what = step.Substring(e + 1).Trim();
      if (what == "error") { Out("type", "result", "is_error", true, "result", "model not available", "session_id", "fake1"); return 1; }
      if (what == "fail" || what == "denied") {
        for (int i = 0; i < 6; i++) {
          Turn(new object[] { Json.Obj("type", "tool_use", "id", "t" + i, "name", "Bash", "input", Json.Obj("command", "x")) });
          Out("type", "user", "message", Json.Obj("role", "user", "content", new object[] { Json.Obj("type", "tool_result", "tool_use_id", "t" + i, "is_error", true, "content", what == "fail" ? "Exit code 1" : "User menolak aksi ini. Jangan dicoba lewat cara lain; tanya user maunya gimana.") }));
          if (what == "fail" && i == 4) { line = r.ReadLine(); File.AppendAllText(Path.Combine(home, "calls.txt"), "control " + Json.S(Json.Parse(line), "request", "subtype") + "\n"); Out("type", "result", "is_error", true, "subtype", "error_during_execution", "session_id", "fake1"); return 0; }
        }
        what = "";
      }
      string text = "jawaban " + me + " [[ok]]" + (what == "" ? "" : "\n" + what.Replace("~", ":"));
      for (int i = 0; i < text.Length; i += 3) Out("type", "stream_event", "event", Json.Obj("type", "content_block_delta", "delta", Json.Obj("type", "text_delta", "text", text.Substring(i, Math.Min(3, text.Length - i)))));
      Turn(new object[] { Json.Obj("type", "text", "text", text) }); Out("type", "result", "is_error", false, "result", text, "session_id", "fake1"); return 0;
    }
    Turn(new object[] { Json.Obj("type", "text", "text", "selesai " + me) }); Out("type", "result", "is_error", false, "result", "selesai " + me, "session_id", "fake1"); return 0;
  }

  static int Main(string[] a) {
    if (Path.GetFileName(Assembly.GetExecutingAssembly().Location) == "claude.exe") return Fake(a);
    if (a.Length < 3) return LifeTest.Relaunch(a); StreamWriter o = new StreamWriter(Path.Combine(a[0], "log.txt")); o.AutoFlush = true; Console.SetOut(o); Thread t = new Thread(delegate() { try { Run(a[0]); } catch (Exception e) { fails++; Console.WriteLine(e); } }); t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join(); Console.WriteLine(fails == 0 ? "ALL PASS" : fails + " FAILED"); Environment.Exit(fails); return 0; }

  static string Sift(string s, int n, out int? want) { Auto.Sieve v = new Auto.Sieve(); StringBuilder b = new StringBuilder(); for (int i = 0; i < s.Length; i += n) b.Append(v.Put(s.Substring(i, Math.Min(n, s.Length - i)))); b.Append(v.End()); want = v.Want; return b.ToString(); }
  static string dir; static PetForm p; static ChatForm c; static RichTextBox log;
  static string Calls() { string f = Path.Combine(Config.Dir, "calls.txt"), s = File.Exists(f) ? File.ReadAllText(f) : ""; File.Delete(f); return s; }
  static void Say(string s) { ((TextBox)F(c, "input")).Text = s; M(c, "Submit"); Wait(); }
  static void Wait() { DateTime e = DateTime.UtcNow.AddSeconds(15); while (DateTime.UtcNow < e && p.S.Busy) { Application.DoEvents(); Thread.Sleep(5); } Application.DoEvents(); }
  static void Shot(string n) { Application.DoEvents(); using (System.Drawing.Bitmap b = new System.Drawing.Bitmap(c.Width, c.Height)) { c.DrawToBitmap(b, new System.Drawing.Rectangle(0, 0, c.Width, c.Height)); b.Save(Path.Combine(dir, n + ".png")); } }

  static void Run(string d) {
    dir = d; if (Environment.GetEnvironmentVariable("MEONG_DIR") == null) throw new Exception("MEONG_DIR is not set"); int? w;
    for (int n = 1; n < 12; n += 5) {
      Check("mark taken out, pieces of " + n, Sift("halo [[x]] a\n[[meong:up opus-medium: berat banget]]\n", n, out w) == "halo [[x]] a\n\n" && w == 2, w);
      Check("only the last line counts " + n, Sift("[[meong:up opus-medium: x]]\nlanjut kerja", n, out w) == "\nlanjut kerja" && w == null, w);
      string s = "tulis [[meong:up apa aja]] atau [[meong: gitu\nya [[meo"; Check("text about it stays " + n, Sift(s, n, out w) == s && w == null, Sift(s, n, out w));
      Check("done " + n, Sift("ok\n[[meong:done]]", n, out w) == "ok\n" && w == 0, w);
    }
    CatCfg k = new CatCfg(); k.Folder = dir; k.Model = "auto"; k.Saver = true; string args = string.Join("|", Session.BuildArgs(k, null).ToArray());
    Check("starts on Sonnet medium", args.Contains("--model|sonnet|--effort|medium") && args.Contains("Token saver is on") && args.Contains("[[meong:up opus-medium"), args);
    k.Rung = 3; args = string.Join("|", Session.BuildArgs(k, null).ToArray()); Check("the highest level can't ask for more", args.Contains("--model|opus|--effort|high") && !args.Contains("[[meong:up") && args.Contains("[[meong:done]]"), args);
    k.Model = "opus"; k.Effort = "medium"; args = string.Join("|", Session.BuildArgs(k, null).ToArray()); Check("a picked model is left alone", args.Contains("--model|opus|--effort|medium") && !args.Contains("Auto mode"), args);

    string home = Path.Combine(Config.Dir, "home"); Directory.CreateDirectory(Path.Combine(home, ".local", "bin")); File.Copy(Assembly.GetExecutingAssembly().Location, Path.Combine(home, ".local", "bin", "claude.exe"), true);
    typeof(Config).GetField("Home").SetValue(null, home); Check("the stand-in is used", Cli.Find("claude").StartsWith(home), Cli.Find("claude"));
    Config cfg = Config.Load(); cfg.Cats[0].Folder = dir; cfg.Cats[0].Model = "opus"; cfg.Cats[0].Effort = "medium"; App app = new App(cfg); p = app.Pets[0]; p.OpenChat(); c = p.Chat; log = (RichTextBox)F(c, "log");
    for (DateTime e = DateTime.UtcNow.AddSeconds(3); DateTime.UtcNow < e; Thread.Sleep(10)) Application.DoEvents(); // the login check
    Gate.Skip("claude");
    M(c, "Local", "/model auto"); Check("/model auto", cfg.Cats[0].Model == "auto" && cfg.Cats[0].Effort == "" && Config.Load().Cats[0].Model == "auto" && c.ModelName() == "Auto (Sonnet medium)", c.ModelName()); Calls();

    Say("tugas enteng"); string l = Calls(); Check("easy: stays on Sonnet medium", l == "sonnet medium new | tugas enteng\n" && log.Text.Contains("selesai sonnet medium"), l + log.Text);
    Say("sonnet medium=[[meong:up sonnet-high~ perlu mikir]]; sonnet high=[[meong:up opus-medium~ bagian kodenya banyak]]"); l = Calls(); string[] ln = l.Split('\n');
    Check("goes up twice by itself, same chat", ln.Length == 4 && ln[0].StartsWith("sonnet medium resume") && ln[1].StartsWith("sonnet high resume | [Automatic") && ln[2].StartsWith("opus medium resume | [Automatic"), l);
    Check("said in the chat with the reason, mark hidden", log.Text.Contains("↑ Naik ke Sonnet high: perlu mikir") && log.Text.Contains("↑ Naik ke Opus medium: bagian kodenya banyak") && log.Text.Contains("jawaban sonnet high [[ok]]") && log.Text.LastIndexOf("selesai opus medium") > log.Text.IndexOf("Naik ke Opus") && !log.Text.Substring(log.Text.LastIndexOf("jawaban sonnet medium")).Contains("[[meong"), log.Text);
    Check("button and name", ((Button)F(c, "send")).Text == "Kirim" && c.ModelName() == "Auto (Opus medium)" && p.S.Pending.Count == 0, null); Shot("naik");

    Say("opus medium=[[meong:up opus-high~ perlu analisis dalam]]"); l = Calls(); Panel perm = (Panel)F(c, "perm");
    Check("Opus high: asks first, nothing started", l.Split('\n').Length == 2 && p.S.Pending.Count == 1 && !p.S.Busy && p.S.Rung == 2 && p.Waiting, l); string box = ((TextBox)F(c, "permBox")).Text;
    Check("the question", ((Label)F(c, "permTitle")).Text.EndsWith("mau pakai Opus high?") && box.Contains("perlu analisis dalam") && ((Button)F(c, "yes")).Text == "Boleh" && ((Button)F(c, "no")).Text == "Nggak", ((Label)F(c, "permTitle")).Text + box); Shot("tanya");
    p.S.AllowAll = true; Check("allow all doesn't say yes to it", p.S.Pending.Count == 1 && p.S.Rung == 2, null); p.S.AllowAll = false;
    M(c, "Answer", false); Wait(); l = Calls(); Check("no: goes on with Opus medium, no second question", l.StartsWith("opus medium resume | [Automatic") && p.S.Pending.Count == 0 && p.S.Rung == 2 && !p.S.Busy && log.Text.Contains("Tetap di Opus medium"), l);
    Say("opus medium=[[meong:up opus-high~ x]]; opus high=[[meong:done]]"); Calls(); M(c, "Answer", true); Wait(); l = Calls(); Check("yes: Opus high, and back down when it is done", l.StartsWith("opus high resume") && p.S.Rung == 0 && log.Text.Contains("balik ke Sonnet medium"), l + p.S.Rung); Shot("turun");
    p.S.Rung = 2; Say("opus medium=[[meong:up opus-high~ x]]"); Calls(); Say("nggak jadi"); l = Calls(); Check("another message answers the question", l == "opus medium resume | nggak jadi\n" && p.S.Pending.Count == 0 && F(c, "asking") == null, l);

    p.S.Rung = 0; Say("sonnet medium=fail"); l = Calls(); Check("five failures in a row: interrupted and moved up", l.Contains("control interrupt") && l.Contains("opus medium resume | [Automatic") && log.Text.Contains("5 langkah berturut-turut gagal"), l);
    p.S.Rung = 0; Say("sonnet medium=denied"); l = Calls(); Check("a no from the user is no failure", l.Split('\n').Length == 2 && p.S.Rung == 0, l);
    p.S.Rung = 2; Say("opus medium=error"); l = Calls(); Check("a level that fails goes back to the start", p.S.Rung == 0 && log.Text.Contains("model not available") && !p.S.Busy, l); 
    p.S.Rung = 2; p.S.GetType().GetField("rested", BindingFlags.NonPublic|BindingFlags.Instance).SetValue(p.S, DateTime.UtcNow.AddHours(-2)); Say("besoknya"); l = Calls(); Check("after a long pause it starts low again", l.StartsWith("sonnet medium resume"), l);

    p.S.Rung = 2; Say("opus medium=[[meong:up opus-high~ x]]"); c.SetEffort("high"); Check("a picked depth turns Auto off and drops the question", cfg.Cats[0].Model == "opus" && cfg.Cats[0].Effort == "high" && p.S.Pending.Count == 0 && !perm.Visible && log.Text.Contains("Auto mati"), cfg.Cats[0].Model); Calls();
    Say("opus high=[[meong:up opus-high~ x]]"); l = Calls(); Check("without Auto nothing climbs", l.Split('\n').Length == 2 && p.S.Rung == 0 && p.S.Pending.Count == 0, l);
    c.SetModel("auto"); p.S.Rung = 2; p.Fresh(); Check("a new chat starts low", p.S.Rung == 0, null); bool has = c.Models(false)[0].Id == "auto" && c.Efforts()[0].Desc.Contains("Auto"); Check("first in the list of models", has, null);
    Check("nothing in the error log", !File.Exists(Path.Combine(Config.Dir, "error.log")), "see error.log"); app.Quit();
  }
}
