// The setup for somebody without an AI. Run through jalan.sh: "SetupTest all". Asks the real CLIs only whether they are logged in, with an empty settings folder; installs nothing.
using System; using System.Collections.Generic; using System.Drawing; using System.Drawing.Imaging; using System.IO; using System.Reflection; using System.Runtime.InteropServices; using System.Threading; using System.Windows.Forms; using Meong;
static class SetupTest {
  [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
  static int fails; static string dir;
  static void Check(string n, bool ok, object x) { if (!ok) fails++; Console.WriteLine((ok ? "PASS " : "FAIL ") + n + (ok ? "" : " -> " + x)); }
  static object F(object o, string n) { return o.GetType().GetField(n, BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Public).GetValue(o); }
  static object M(object o, string n, params object[] a) { return o.GetType().GetMethod(n, BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Public).Invoke(o, a); }
  static bool Pump(int ms, Func<bool> until) { DateTime e = DateTime.UtcNow.AddMilliseconds(ms); while (DateTime.UtcNow < e) { if (until != null && until()) return true; Application.DoEvents(); Thread.Sleep(10); } return false; }
  static void Shot(Control f, string n) { f.Refresh(); Application.DoEvents(); using (Bitmap b = new Bitmap(f.Width, f.Height)) { using (Graphics g = Graphics.FromImage(b)) { IntPtr dc = g.GetHdc(); PrintWindow(f.Handle, dc, 2); g.ReleaseHdc(dc); } b.Save(Path.Combine(dir, n + ".png"), ImageFormat.Png); } }
  static string Texts(Control c) { string s = c.Text + "\n"; foreach (Control k in c.Controls) s += Texts(k); return s; }
  /// <summary>Texts that don't fit their label.</summary>
  static string Cut(Control c) { string s = ""; Label l = c as Label; if (l != null && l.AutoEllipsis && TextRenderer.MeasureText(l.Text, l.Font).Width > l.Width + 6) s += l.Text + "\n"; Button b = c as Button; if (b != null && TextRenderer.MeasureText(b.Text, b.Font).Width > b.Width) s += b.Text + "\n"; foreach (Control k in c.Controls) s += Cut(k); return s; }
  static int Main(string[] a) { dir = a[0]; if (a.Length < 3) return LifeTest.Relaunch(a); StreamWriter o = new StreamWriter(Path.Combine(dir, "log.txt")); o.AutoFlush = true; Console.SetOut(o); Thread t = new Thread(delegate() { try { Run(); } catch (Exception e) { fails++; Console.WriteLine(e); } }); t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join(); Console.WriteLine(fails == 0 ? "ALL PASS" : fails + " FAILED"); Environment.Exit(fails); return 0; }

  static void Run() {
    if (Environment.GetEnvironmentVariable("MEONG_DIR") == null) throw new Exception("MEONG_DIR is not set");
    string empty = Path.Combine(dir, "empty"); Directory.CreateDirectory(empty); string oldC = Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR"), oldX = Environment.GetEnvironmentVariable("CODEX_HOME");
    Environment.SetEnvironmentVariable("CLAUDE_CONFIG_DIR", empty); Environment.SetEnvironmentVariable("CODEX_HOME", empty);
    MethodInfo read = typeof(Gate).GetMethod("Read", BindingFlags.NonPublic | BindingFlags.Static); foreach (string ai in new string[] { "claude", "codex" }) { bool there = Cli.Find(ai) != null; object r = read.Invoke(null, new object[] { ai }); Check("nobody logged in: " + ai, (Ready)r == (there ? Ready.Out : Ready.Missing), r + " " + Cli.Find(ai)); }
    Environment.SetEnvironmentVariable("CLAUDE_CONFIG_DIR", oldC); Environment.SetEnvironmentVariable("CODEX_HOME", oldX);
    foreach (string ai in new string[] { "claude", "codex" }) Console.WriteLine("PASS (info) with the account of this PC: " + ai + " " + read.Invoke(null, new object[] { ai }));

    Dictionary<string, Ready> now = new Dictionary<string, Ready>(); now["claude"] = Ready.Missing; now["codex"] = Ready.Out; now["opencode"] = Ready.Missing; Gate.Fake = delegate(string ai) { lock (now) return now[ai]; };
    Config cfg = Config.Load(); Check("no config: a first start", cfg.New, null); App app = new App(cfg); PetForm p = app.Pets[0]; Check("the next start is not the first", !Config.Load().New, null);
    p.OpenChat(); ChatForm c = p.Chat; c.Setup(); SetupPanel s = (SetupPanel)F(c, "setup"); Check("setup is open", s != null, null); Pump(3000, delegate { return Gate.Asked("claude") && Gate.Asked("codex") && Gate.Asked("opencode"); }); Pump(200, null);
    foreach (bool en in new bool[] { true, false }) { L.En = en; M(c, "Words"); Pump(100, null); string t = Texts(s), cut = Cut(s); Check((en ? "English" : "Indonesian") + " buttons", t.Contains(en ? "Install\n" : "Pasang\n") && t.Contains("Login\n"), t); Check("nothing cut off", cut == "", cut); Shot(c, en ? "setup-en" : "setup-id"); }
    Size was = c.Size; c.Size = c.MinimumSize; Pump(200, null); Check("smallest chat: nothing cut off", Cut(s) == "", Cut(s)); Shot(c, "setup-small"); c.Size = new Size(App.S(900), App.S(640)); Pump(200, null); Shot(c, "setup-big"); c.Size = was;

    Button skip = (Button)F(s, "skip"); skip.PerformClick(); Pump(100, null); Check("skip closes it", F(c, "setup") == null, null); Check("and it stays away", !Gate.Shut("claude"), null);
    Gate.Forget("claude"); c.Hide(); p.OpenChat(); Check("opening the chat without the AI brings it back", Pump(3000, delegate { return F(c, "setup") != null; }), null);
    s = (SetupPanel)F(c, "setup"); s.Drop(); TextBox input = (TextBox)F(c, "input"); input.Text = "halo"; M(c, "Submit"); Check("sending without an AI: setup, the text stays, nothing is sent", F(c, "setup") != null && input.Text == "halo" && !p.S.Busy, input.Text); input.Text = "";

    s = (SetupPanel)F(c, "setup"); Pump(400, null); lock (now) now["codex"] = Ready.In; M(s, "Look"); Pump(1000, delegate { return Gate.Known("codex") == Ready.In; }); Pump(100, null); Shot(c, "setup-ready"); M(s, "Step", "codex"); Pump(300, null);
    Check("a ready AI is taken over", p.Cfg.Ai == "codex" && F(c, "setup") == null, p.Cfg.Ai); Check("and the chat says so", ((RichTextBox)F(c, "log")).Text.Contains("udah nyambung"), ((RichTextBox)F(c, "log")).Text); Check("saved", File.ReadAllText(Config.FilePath).Contains("codex"), null); Shot(c, "connected");

    lock (now) now["codex"] = Ready.Out; Gate.Forget("codex"); M(c, "ShowStatus", 2, null); M(c, "Gated"); Pump(600, null); Check("open settings are not pushed away", F(c, "status") != null && F(c, "setup") == null, null);
    ((StatusPanel)F(c, "status")).Close(); Check("the setup comes after them", Pump(3000, delegate { return F(c, "setup") != null; }), null); ((SetupPanel)F(c, "setup")).Drop();

    // the window for installing and logging in, with harmless commands
    string mark = Path.Combine(dir, "mark 1.txt"); bool done = false; string cmd = Path.Combine(Environment.SystemDirectory, "cmd.exe"), ps = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell\\v1.0\\powershell.exe");
    Gate.Window("\"" + ps + "\" -NoProfile -ExecutionPolicy Bypass -Command \"'Set-Content -LiteralPath ''" + mark + "'' $env:CODEX_NON_INTERACTIVE' | iex\"", "Pasang ChatGPT (Codex)", app.Ui, delegate { done = true; });
    Check("window runs the command and reports back", Pump(20000, delegate { return done; }), null); Check("with the pipe inside the quotes", File.Exists(mark) && File.ReadAllText(mark).Trim() == "1", null);
    Check("installer commands", Gate.Installer("claude").Contains("claude.ai/install.ps1 | iex") && Gate.Installer("codex").Contains("chatgpt.com/codex/install.ps1 | iex"), null); Check("login command", Cli.Find("claude") == null || Gate.Login("claude").EndsWith("claude.exe\" auth login"), Gate.Login("claude"));

    // after a login that worked, and one that didn't
    c.Setup(); s = (SetupPanel)F(c, "setup"); Pump(500, null); M(s, "Run", "claude", "\"" + cmd + "\" /c exit 0", "Login Claude", false); Check("busy while the window is open", (string)F(s, "busy") == "claude", null); Shot(c, "setup-busy"); Check("still not there: says so", Pump(15000, delegate { return F(s, "busy") == null; }) && ((Label)F(s, "foot")).Text.Contains("Belum login"), ((Label)F(s, "foot")).Text); Shot(c, "setup-failed");
    lock (now) now["claude"] = Ready.In; M(s, "Run", "claude", "\"" + cmd + "\" /c exit 0", "Login Claude", false); Check("logged in: the cat uses it", Pump(15000, delegate { return F(c, "setup") == null; }) && p.Cfg.Ai == "claude", p.Cfg.Ai);
    Console.WriteLine(fails == 0 ? "ALL PASS" : "FAILS " + fails); app.Quit();
  }
}
