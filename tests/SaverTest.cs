// The token saver, without sending anything to an AI. Run through jalan.sh: "SaverTest all".
using System; using System.Collections.Generic; using System.Diagnostics; using System.IO; using System.Reflection; using System.Threading; using System.Windows.Forms; using Meong;
static class SaverTest {
  static int fails;
  static void Check(string n, bool ok, object x) { if (!ok) fails++; Console.WriteLine((ok ? "PASS " : "FAIL ") + n + (ok ? "" : " -> " + x)); }
  static object F(object o, string n) { return o.GetType().GetField(n, BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Public).GetValue(o); }
  static object M(object o, string n, params object[] a) { return o.GetType().GetMethod(n, BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Public).Invoke(o, a); }
  static void Say(ChatForm c, string s) { ((TextBox)F(c, "input")).Text = s; M(c, "Submit"); }
  static string Args(CatCfg c) { return string.Join("|", Session.BuildArgs(c, null).ToArray()); }
  static int Main(string[] a) { if (a.Length < 3) return LifeTest.Relaunch(a); StreamWriter o = new StreamWriter(Path.Combine(a[0], "log.txt")); o.AutoFlush = true; Console.SetOut(o); Thread t = new Thread(delegate() { try { Run(a[0]); } catch (Exception e) { fails++; Console.WriteLine(e); } }); t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join(); Console.WriteLine(fails == 0 ? "ALL PASS" : fails + " FAILED"); Environment.Exit(fails); return 0; }

  static void Run(string dir) {
    if (Environment.GetEnvironmentVariable("MEONG_DIR") == null) throw new Exception("MEONG_DIR is not set");
    CatCfg k = new CatCfg(); k.Folder = dir; k.Soul = "SOUL"; string off = Args(k); Check("off: nothing changes", !off.Contains("--autocompact") && !off.Contains("ReportFindings") && !off.Contains("--effort") && off.EndsWith("--append-system-prompt|SOUL"), off);
    k.Saver = true; string on = Args(k); Check("on: window, tools, depth, rules", on.Contains("--autocompact|200000") && on.Contains("ReportFindings,ListAgents") && on.Contains("--effort|medium") && on.Contains("SOUL\n\nToken saver is on") && on.Contains("Find the right place"), on);
    foreach (string t in new string[] { "Agent", "Bash", "PowerShell", "Skill", "Read", "WebSearch" }) Check("still has " + t, !on.Contains("," + t) && !on.Contains(t + ","), on);
    k.Effort = "high"; Check("a picked depth wins", Args(k).Contains("--effort|high") && !Args(k).Contains("medium"), Args(k)); k.Effort = ""; k.Mode = "chat"; Check("chat only: no rules about files", Args(k).Contains("Token saver is on") && !Args(k).Contains("Find the right place"), Args(k)); k.Mode = "ask";
    foreach (string ai in new string[] { "codex", "opencode" }) { CatCfg x = k.Copy(); x.Ai = ai; string s = Args(x); x.Saver = false; Check(ai + " is left alone", s == Args(x), s); }
    string key = Cli.ChromeKey; Cli.ChromeKey = "Software"; Check("browser connected: claude gets it", Args(k).Contains("|--chrome|"), Args(k)); k.Mode = "chat"; Check("chat only: no browser", !Args(k).Contains("--chrome"), Args(k)); k.Mode = "ask"; k.Ai = "codex"; Check("codex: no browser", !Args(k).Contains("--chrome"), Args(k)); k.Ai = "claude";
    Cli.ChromeKey = "Software\\MeongNoSuchKey"; Check("browser never connected: left out", !Args(k).Contains("--chrome"), Args(k)); Cli.ChromeKey = key;
    ProcessStartInfo si = new ProcessStartInfo("x"); Cli.Env(si, k); Check("skills budget set", si.EnvironmentVariables["SLASH_COMMAND_TOOL_CHAR_BUDGET"] == "8000", null); k.Saver = false; si = new ProcessStartInfo("x"); Cli.Env(si, k); Check("skills budget not set when off", si.EnvironmentVariables["SLASH_COMMAND_TOOL_CHAR_BUDGET"] != "8000", null);

    Config cfg = Config.Load(); Check("on by default", cfg.Saver, null); cfg.Cats[0].Folder = dir; App app = new App(cfg); PetForm p = app.Pets[0]; p.OpenChat(); ChatForm c = p.Chat; RichTextBox log = (RichTextBox)F(c, "log");
    Check("sync off by default", !cfg.Sync && !p.S.Now().Sync && !Args(p.S.Now()).Contains("replay-user"), null); c.FlipSync(); Check("sync on, kept in the settings", Config.Load().Sync && Args(p.S.Now()).Contains("|--replay-user-messages"), Args(p.S.Now()));
    ((ISink)p).Remote(null); ((ISink)p).Remote("halo dari web"); ((ISink)p).Text("jawaban"); ((ISink)p).TextEnd(); ((ISink)p).Finished(true, null); Check("a message from the web is in the chat and the history", log.Text.Contains("halo dari web") && log.Text.IndexOf("jawaban") > log.Text.IndexOf("halo dari web") && c.Log.Title == "halo dari web" && c.Log.Items.Count == 2, log.Text);
    c.FlipSync(); Check("sync off again", !Config.Load().Sync, null); p.Fresh();
    Check("a new chat follows the setting", p.S.Saver && p.S.Now().Saver, null); Say(c, "/hemat"); Check("/hemat turns it off", !cfg.Saver && !p.S.Saver && log.Text.Contains("Hemat token mati."), log.Text); Check("saved", !Config.Load().Saver, null); L.En = false; Say(c, "/saver"); Check("/saver turns it on", cfg.Saver && p.S.Saver, log.Text);
    p.S.Id = "old1"; p.S.Saver = false; Check("a chat from before stays without it", !p.S.Now().Saver, null); p.S.Saver = true; Say(c, "/hemat"); Check("a running chat keeps it, and that is said", p.S.Now().Saver && !cfg.Saver && log.Text.Contains("mulai obrolan baru berikutnya"), log.Text); Say(c, "/hemat");

    c.Log.Title = "t"; c.Log.Folder = dir; c.Log.Add("u", "halo"); c.Keep(); string file = File.ReadAllText(Path.Combine(Config.Dir, "chats", c.Log.Key + ".jsonl")); Check("the chat remembers it on disk", file.Contains("\"saver\":true"), file);
    p.S.Length = 99999; c.Done(true, null); Check("no hint for a normal chat", !log.Text.Contains("udah panjang"), null); p.S.Length = 120000; c.Done(true, null); Check("hint for a long chat", log.Text.Contains("udah panjang (120.000 token)"), log.Text); int n = log.TextLength; c.Done(true, null); Check("only once", log.TextLength == n, log.Text);
    ChatLog old = c.Log; p.Fresh(); Check("new chat: length forgotten, setting followed", p.S.Length == 0 && p.S.Saver, null); cfg.Saver = false; p.Resume(old); Check("reopened chat still saves", p.S.Now().Saver, null); cfg.Saver = true;

    Say(c, "/token"); DateTime e = DateTime.UtcNow.AddSeconds(25); while (DateTime.UtcNow < e && (F(c, "status") == null || (bool)F(F(c, "status"), "loading"))) { Application.DoEvents(); Thread.Sleep(10); }
    StatusPanel f = (StatusPanel)F(c, "status"); List<Line> l = (List<Line>)F(f, "lines"); Check("switch on top of the tokens", l[0].Left == "Hemat token" && l[0].Switch && l[0].On, l[0]);
    foreach (bool en in new bool[] { true, false }) { L.En = en; p.Words(); Application.DoEvents(); using (System.Drawing.Bitmap b = new System.Drawing.Bitmap(c.Width, c.Height)) { c.DrawToBitmap(b, new System.Drawing.Rectangle(0, 0, c.Width, c.Height)); b.Save(Path.Combine(dir, en ? "token-en.png" : "token-id.png")); } l = (List<Line>)F(f, "lines"); int w = TextRenderer.MeasureText(l[0].Small, (System.Drawing.Font)F(f, "small")).Width; Check("explanation fits " + en, w <= ((ListBox)F(f, "list")).ClientSize.Width - App.S(74) + 8, w); }
    M(f, "Pick", 0); Check("a click switches it", !cfg.Saver && !((List<Line>)F(f, "lines"))[0].On && ((Label)F(f, "foot")).Text.StartsWith("Hemat token mati"), ((Label)F(f, "foot")).Text); f.Close();
    Check("nothing in the error log", !File.Exists(Path.Combine(Config.Dir, "error.log")), "see error.log"); app.Quit();
  }
}
