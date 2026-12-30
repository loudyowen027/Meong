using System; using System.Collections.Generic; using System.Drawing; using System.Drawing.Imaging; using System.IO; using System.Reflection; using System.Runtime.InteropServices; using System.Threading; using System.Windows.Forms; using Meong;
static class UiTest {
  [DllImport("user32.dll", CharSet=CharSet.Unicode, SetLastError=true)] static extern IntPtr CreateDesktop(string n, IntPtr a, IntPtr b, int f, uint acc, IntPtr s);
  [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)] struct SI { public int cb; public string r, desktop, title; public int x, y, w, h, cx, cy, fill, flags; public short show, r2; public IntPtr r3, i, o, e; }
  [StructLayout(LayoutKind.Sequential)] struct PI { public IntPtr p, t; public int pid, tid; }
  [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)] static extern bool CreateProcess(string app, System.Text.StringBuilder cmd, IntPtr a, IntPtr b, bool inherit, uint f, IntPtr env, string dir, ref SI si, out PI pi);
  [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr h, uint ms); [DllImport("kernel32.dll")] static extern bool GetExitCodeProcess(IntPtr h, out int c); [DllImport("kernel32.dll")] static extern bool TerminateProcess(IntPtr h, uint c);
  /// <summary>Runs this exe again on its own hidden desktop, so the test never touches the user's screen.</summary>
  static int Relaunch(string[] a) {
    IntPtr d = CreateDesktop("MeongTest", IntPtr.Zero, IntPtr.Zero, 0, 0x10000000, IntPtr.Zero); if (d == IntPtr.Zero) { Console.WriteLine("no private desktop"); return 1; }
    SI si = new SI(); si.cb = Marshal.SizeOf(typeof(SI)); si.desktop = "MeongTest"; PI pi; string log = Path.Combine(a[0], "log.txt");
    if (!CreateProcess(null, new System.Text.StringBuilder("\"" + Assembly.GetExecutingAssembly().Location + "\" \"" + a[0] + "\" \"" + a[1] + "\" child"), IntPtr.Zero, IntPtr.Zero, false, 0x08000000, IntPtr.Zero, null, ref si, out pi)) { Console.WriteLine("start failed " + Marshal.GetLastWin32Error()); return 1; }
    if (WaitForSingleObject(pi.p, 540000) != 0) TerminateProcess(pi.p, 99);
    int c; GetExitCodeProcess(pi.p, out c); Console.Write(File.ReadAllText(log)); return c; }
  [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
  static int fails; static string dir;
  static void Check(string n, bool ok, string x) { if (!ok) fails++; Console.WriteLine((ok ? "PASS " : "FAIL ") + n + (ok ? "" : " -> " + x)); }
  static object F(object o, string n) { return o.GetType().GetField(n, BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Public).GetValue(o); }
  static void Key(ChatForm c, Keys k) {
    if (k == Keys.Tab || k == Keys.Escape) { object[] a = { new Message(), k }; typeof(ChatForm).GetMethod("ProcessCmdKey", BindingFlags.NonPublic|BindingFlags.Instance).Invoke(c, a); }
    else typeof(ChatForm).GetMethod("OnKey", BindingFlags.NonPublic|BindingFlags.Instance).Invoke(c, new object[] { c, new KeyEventArgs(k) }); }
  static void Pump(int ms, Func<bool> until) { DateTime e = DateTime.UtcNow.AddMilliseconds(ms); while (DateTime.UtcNow < e && (until == null || !until())) { Application.DoEvents(); Thread.Sleep(10); } }
  static void Shot(Form f, string n) { f.Refresh(); Application.DoEvents(); using (Bitmap b = new Bitmap(f.Width, f.Height)) { using (Graphics g = Graphics.FromImage(b)) { IntPtr dc = g.GetHdc(); PrintWindow(f.Handle, dc, 2); g.ReleaseHdc(dc); } b.Save(Path.Combine(dir, n + ".png"), ImageFormat.Png); } }
  static int Main(string[] a) { dir = a[0]; if (a.Length < 3) return Relaunch(a); StreamWriter o = new StreamWriter(Path.Combine(dir, "log.txt")); o.AutoFlush = true; Console.SetOut(o); Thread t = new Thread(delegate() { try { Run(a[1]); } catch (Exception e) { fails++; Console.WriteLine(e); } }); t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join(); Console.WriteLine(fails == 0 ? "ALL PASS" : fails + " FAILED"); Environment.Exit(fails); return 0; }
  static void Run(string work) {
    Check("config is the sandbox copy", Config.Dir != Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Meong"), Config.Dir);
    Config cfg = new Config(); CatCfg k = new CatCfg(); k.Folder = work; cfg.Cats.Add(k); App app = new App(cfg); PetForm pet = app.Pets[0];
    pet.OpenChat(); ChatForm c = pet.Chat; TextBox input = (TextBox)F(c, "input"); ListBox menu = (ListBox)F(c, "menu"); RichTextBox log = (RichTextBox)F(c, "log");
    Check("no menu at start", !menu.Visible, null);
    input.Text = "/"; Check("menu opens on /", menu.Visible && menu.Items.Count >= 8, "" + menu.Items.Count); int n0 = menu.Items.Count;
    Pump(25000, delegate { return Catalog.Get(k) != null; }); Pump(100, null);
    Check("CLI commands arrive", menu.Items.Count > n0 + 10 && menu.Items.Contains("/usage") && menu.Items.Contains("/compact"), "" + menu.Items.Count); Shot(c, "1-menu");
    input.Text = "/mo"; Check("/mo selects /model", (string)menu.Items[0] == "/model", "" + menu.Items[0]);
    Key(c, Keys.Enter); Check("enter opens the model list", input.Text == "/model " && menu.Visible && menu.SelectedIndex == 0, input.Text); Shot(c, "2-model");
    input.Text = "/model son"; Key(c, Keys.Enter); Check("model picked", k.Model == "sonnet" && input.Text == "" && !menu.Visible && c.Visible, k.Model);
    Check("args carry the model", Session.BuildArgs(k, null).Contains("sonnet"), null);
    input.Text = "/setting"; Check("/setting finds /settings", (string)menu.Items[0] == "/settings", "" + menu.Items[0]);
    input.Text = "/effort "; Check("effort list", menu.Items.Count >= 5, "" + menu.Items.Count); Key(c, Keys.Down); Key(c, Keys.Enter); Check("effort set", k.Effort == "low" && Session.BuildArgs(k, null).Contains("--effort"), k.Effort);
    input.Text = "/eff"; Key(c, Keys.Tab); Check("tab completes", input.Text == "/effort ", input.Text); Key(c, Keys.Escape); Check("esc closes only the menu", !menu.Visible && c.Visible, null); input.Clear();
    input.Text = "/permissions edit"; Key(c, Keys.Enter); Check("permission set", k.Mode == "edit", k.Mode); k.Mode = "ask";
    input.Text = "/c/Users/x"; Check("a path is not a command", !menu.Visible, null); input.Clear();
    input.Text = "/status"; string stat = ""; Key(c, Keys.Enter); Pump(3000, delegate { return F(c, "status") != null; }); Pump(300, null); StatusPanel sp = (StatusPanel)F(c, "status"); if (sp != null) { foreach (object l in ((ListBox)F(sp, "list")).Items) stat += l + "\n"; sp.Close(); } Pump(100, null); Check("status shown", stat.Contains("Model: Sonnet") && stat.Contains("Akun: "), stat);
    k.Model = "haiku"; k.Effort = ""; int at = log.TextLength; input.Text = "/usage"; Key(c, Keys.Enter); Check("CLI command is sent", pet.S.Busy, null); Pump(40000, delegate { return !pet.S.Busy; });
    Check("CLI command answers in the chat", log.TextLength > at + 40, log.Text.Substring(at)); Console.WriteLine("     /usage gave " + (log.TextLength - at) + " chars");
    input.Text = "/kucing "; Shot(c, "3-kucing"); input.Text = "/kucing sembunyi"; Key(c, Keys.Enter); Pump(100, null); Check("cat hidden, chat open", !pet.Visible && c.Visible && cfg.HideCats, null);
    Check("hidden state is saved", File.ReadAllText(Config.FilePath).Contains("\"hideCats\":true"), null);
    pet.HideChat(); pet.OpenChat(); Check("chat opens while hidden", c.Visible, null);
    app.CallCats(); Pump(100, null); Check("calling brings it back", pet.Visible && !cfg.HideCats, null);
    cfg.HideCats = true; app.Duplicate(pet); Check("a cat started hidden still has a window handle", app.Pets.Count == 2 && !app.Pets[1].Visible && app.Pets[1].IsHandleCreated, null);
    Config r = new Config(); typeof(Config).GetMethod("Read", BindingFlags.NonPublic|BindingFlags.Instance).Invoke(r, new object[] { Json.Parse(File.ReadAllText(Config.FilePath)) }); Check("config reloads", r.HideCats && r.Cats.Count == 2, null);
    Flow(app, pet, c, input, menu, log, k, work);
    c.Restart(); input.Text = "/keluar"; Key(c, Keys.Enter); Pump(300, null); Check("quit closes everything", app.Pets.Count == 0 && c.IsDisposed, "" + app.Pets.Count);
  }
  static int asked;
  /// <summary>Answers the next question: 6 = yes, 7 = no.</summary>
  static void Auto(int button) { asked = 0; System.Windows.Forms.Timer t = new System.Windows.Forms.Timer(); t.Interval = 100; int n = 0;
    t.Tick += delegate { if (++n > 30) { t.Stop(); return; } foreach (Form o in Application.OpenForms) if (o is Prompt) { asked++; t.Stop(); o.DialogResult = button == 6 ? DialogResult.Yes : DialogResult.No; return; } }; t.Start(); }
  static void Say(TextBox input, ChatForm c, string s) { input.Text = s; typeof(ChatForm).GetMethod("Submit", BindingFlags.NonPublic|BindingFlags.Instance).Invoke(c, null); }
  /// <summary>An item of the menu at the top of the chat; null when it isn't there.</summary>
  static ToolStripMenuItem Tool(ChatForm c, string start) { ContextMenuStrip m = new ContextMenuStrip(); c.GetType().GetMethod("ToolItems", BindingFlags.NonPublic|BindingFlags.Instance).Invoke(c, new object[] { m.Items }); foreach (ToolStripItem i in m.Items) if (i.Text.StartsWith(start)) return (ToolStripMenuItem)i; return null; }
  static void Click(ChatForm c, string n) { Button b = (Button)F(c, n); typeof(Control).GetMethod("OnClick", BindingFlags.NonPublic|BindingFlags.Instance).Invoke(b, new object[] { EventArgs.Empty }); }
  static void Flow(App app, PetForm pet, ChatForm c, TextBox input, ListBox menu, RichTextBox log, CatCfg k, string work) {
    app.Cfg.HideCats = false; k.Mode = "ask"; k.Model = "haiku"; k.Effort = ""; pet.NewChat(); pet.OpenChat();
    Say(input, c, "Remember the word MANGGA. Use the Write tool to create a.txt containing x, then use the Write tool to create b.txt containing y, then reply DONE.");
    Pump(60000, delegate { return pet.S.Pending.Count > 0 || !pet.S.Busy; }); Check("permission is asked", pet.S.Pending.Count > 0, log.Text); Pump(800, null); Shot(c, "4-permission");
    Click(c, "all"); int later = 0; Pump(90000, delegate { if (pet.S.Pending.Count > 0) later++; return !pet.S.Busy; });
    Check("allow all: both files, no more questions", later == 0 && File.Exists(Path.Combine(work, "a.txt")) && File.Exists(Path.Combine(work, "b.txt")), later + log.Text); Check("header shows it", pet.ModeText.StartsWith("Izinkan semua"), pet.ModeText); Shot(c, "5-allowed");
    Check("allow all is never saved", !File.ReadAllText(Config.FilePath).Contains("\"all\""), null);
    string id = pet.S.Id; input.Text = "draf"; Click(c, "fresh"); Check("new chat is empty and asks again", c.Log.Items.Count == 0 && pet.S.Id == null && !pet.S.AllowAll && log.Text.Contains("kesimpen") && input.Text == "draf", log.Text);
    Click(c, "past"); Check("history lists the old chat", menu.Visible && menu.Items.Count > 0 && ((string)menu.Items[0]).StartsWith("Remember"), "" + menu.Items.Count); Shot(c, "6-history");
    Key(c, Keys.Enter); Check("old chat is back", pet.S.Id == id && id != null && log.Text.Contains("MANGGA") && pet.S.AllowAll && input.Text == "draf", pet.S.Id + "|" + input.Text); Shot(c, "7-reopened"); input.Clear();
    Say(input, c, "Which word did I ask you to remember? Then write a 1500 word story about a cat."); int at = log.TextLength; Pump(60000, delegate { return log.TextLength > at + 300 || !pet.S.Busy; });
    Check("AI still knows the conversation", log.Text.Substring(at).Contains("MANGGA"), log.Text.Substring(at));
    Auto(7); Click(c, "fresh"); Check("+ while working asks; no = keeps going", asked == 1 && pet.S.Busy && c.Visible && log.Text.Contains("MANGGA"), asked + " " + pet.S.Busy);
    ChatLog cut = c.Log; Auto(6); Click(c, "fresh"); Check("yes = new chat, old one saved as cut", asked == 1 && !pet.S.Busy && cut.Cut && c.Log != cut && cut.Id != null, "" + asked);
    typeof(ChatStore).GetField("all", BindingFlags.NonPublic|BindingFlags.Static).SetValue(null, null); ChatLog disk = ChatStore.All().Find(delegate(ChatLog x) { return x.Key == cut.Key; }); // as after a restart
    Check("survives a restart", disk != null && disk.Cut && disk.Id == cut.Id && !disk.AllowAll && disk.Items == null, null); pet.Resume(disk); Check("reopened from disk", log.Text.Contains("lanjut") && log.Text.Contains("MANGGA") && !pet.S.AllowAll, log.Text); Shot(c, "8-cut");
    Say(input, c, "Stop the story. Reply only with the word you had to remember."); at = log.TextLength; Pump(60000, delegate { return !pet.S.Busy; }); Check("a cut chat can be continued", log.Text.Substring(at).Contains("MANGGA"), log.Text.Substring(at));
    int cats = app.Pets.Count; PetForm two = app.Pets[1]; two.OpenChat(); two.Resume(disk); Check("one chat, one cat", !(two.Chat.Log == disk) && c.Log == disk, null);
    pet.HideChat(); two.OpenChat(); Auto(7); Tool(two.Chat, "Hapus").PerformClick(); Check("delete asks; no = stays", asked == 1 && app.Pets.Count == cats, "" + asked);
    Auto(6); Tool(two.Chat, "Hapus").PerformClick(); Check("delete removes only that cat", asked == 1 && app.Pets.Count == cats - 1 && app.Pets[0] == pet, "" + app.Pets.Count);
    pet.OpenChat(); Tool(c, "Hapus").PerformClick(); Check("the last cat can't be deleted", app.Pets.Count == 1 && log.Text.Contains("kucing terakhir"), null);
  }
}
