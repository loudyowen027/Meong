// Hunger, affection, memory, toys and playing together. Build next to src\*.cs with /main:LifeTest, set MEONG_DIR to an empty folder, run: LifeTest.exe <output folder> <part>
// Parts, independent of each other: memory (files and numbers) | play (feeding, ball, on a hidden desktop) | pin (chat that stays open, on a hidden desktop) | card (the card of a cat, inside the chat) | toys (several cats with the ball and the feather wand) | pals (cats play with each other, stay put) | family (at most five cats, always the same) | type (Ctrl+Backspace, on a hidden desktop) | restart (closes and starts itself again) | ai (one short question to Claude Haiku)
using System; using System.Collections.Generic; using System.Drawing; using System.Drawing.Imaging; using System.IO; using System.Reflection; using System.Runtime.InteropServices; using System.Threading; using System.Windows.Forms; using Meong;
static class LifeTest {
  [DllImport("user32.dll", CharSet=CharSet.Unicode, SetLastError=true)] static extern IntPtr CreateDesktop(string n, IntPtr a, IntPtr b, int f, uint acc, IntPtr s);
  [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)] struct SI { public int cb; public string r, desktop, title; public int x, y, w, h, cx, cy, fill, flags; public short show, r2; public IntPtr r3, i, o, e; }
  [StructLayout(LayoutKind.Sequential)] struct PI { public IntPtr p, t; public int pid, tid; }
  [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)] static extern bool CreateProcess(string app, System.Text.StringBuilder cmd, IntPtr a, IntPtr b, bool inherit, uint f, IntPtr env, string dir, ref SI si, out PI pi);
  [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr h, uint ms); [DllImport("kernel32.dll")] static extern bool GetExitCodeProcess(IntPtr h, out int c); [DllImport("kernel32.dll")] static extern bool TerminateProcess(IntPtr h, uint c);
  /// <summary>Runs this exe again on its own hidden desktop, so the test never touches the user's screen.</summary>
  internal static int Relaunch(string[] a) {
    string desk = "MeongLife" + a[1]; IntPtr d = CreateDesktop(desk, IntPtr.Zero, IntPtr.Zero, 0, 0x10000000, IntPtr.Zero); if (d == IntPtr.Zero) { Console.WriteLine("no private desktop"); return 1; }
    SI si = new SI(); si.cb = Marshal.SizeOf(typeof(SI)); si.desktop = desk; PI pi; string log = Path.Combine(a[0], "log.txt");
    if (!CreateProcess(null, new System.Text.StringBuilder("\"" + Assembly.GetExecutingAssembly().Location + "\" \"" + a[0] + "\" " + a[1] + " child"), IntPtr.Zero, IntPtr.Zero, false, 0x08000000, IntPtr.Zero, null, ref si, out pi)) { Console.WriteLine("start failed " + Marshal.GetLastWin32Error()); return 1; }
    if (WaitForSingleObject(pi.p, 100000) != 0) { TerminateProcess(pi.p, 99); Console.WriteLine("TIMEOUT"); }
    int c; GetExitCodeProcess(pi.p, out c); Console.Write(File.ReadAllText(log)); return c; }
  [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
  static int fails; static string dir;
  static void Check(string n, bool ok, object x) { if (!ok) fails++; Console.WriteLine((ok ? "PASS " : "FAIL ") + n + (ok ? "" : " -> " + x)); }
  static FieldInfo Fi(object o, string n) { return o.GetType().GetField(n, BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Public); }
  static object F(object o, string n) { return Fi(o, n).GetValue(o); }
  static bool Pump(int ms, Func<bool> until) { DateTime e = DateTime.UtcNow.AddMilliseconds(ms); while (DateTime.UtcNow < e) { if (until != null && until()) return true; Application.DoEvents(); Thread.Sleep(5); } return until == null; }
  static void Say(ChatForm c, string s) { ((TextBox)F(c, "input")).Text = s; typeof(ChatForm).GetMethod("Submit", BindingFlags.NonPublic|BindingFlags.Instance).Invoke(c, null); }
  static string St(PetForm p) { return F(p, "st").ToString(); }
  static int Main(string[] a) {
    if (a.Length == 0) return Reborn(); dir = a[0]; if (a.Length < 3) return Relaunch(a);
    StreamWriter o = new StreamWriter(Path.Combine(dir, "log.txt")); o.AutoFlush = true; Console.SetOut(o);
    Thread t = new Thread(delegate() { try { if (Environment.GetEnvironmentVariable("MEONG_DIR") == null) throw new Exception("MEONG_DIR is not set"); if (a[1] == "memory") Memory(); else if (a[1] == "play") Play(); else if (a[1] == "pin") Pin(); else if (a[1] == "restart") Restart(); else if (a[1] == "card") Card(); else if (a[1] == "type") Type(); else if (a[1] == "pals") Pals(); else if (a[1] == "toys") Toys(); else if (a[1] == "family") Family(); else Ai(); if (File.Exists(Path.Combine(Config.Dir, "error.log")) && a[1] != "memory") { fails++; Console.WriteLine(File.ReadAllText(Path.Combine(Config.Dir, "error.log"))); } } catch (Exception e) { fails++; Console.WriteLine(e); } });
    t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join(); Console.WriteLine(fails == 0 ? "ALL PASS" : fails + " FAILED"); Environment.Exit(fails); return 0; }

  static void Memory() {
    DateTime now = new DateTime(2026, 1, 1, 8, 0, 0, DateTimeKind.Utc); Life.Clock = delegate { return now; };
    Directory.CreateDirectory(Config.Dir); File.WriteAllText(Config.FilePath, "{\"scale\":2,\"cats\":[{\"name\":\"Oren\",\"color\":\"oren\"},{\"name\":\"Abu\",\"color\":\"abu\"}]}"); // as written by the version before
    Config cfg = Config.Load(); App app = new App(cfg); PetForm o = app.Pets[0], b = app.Pets[1]; string id = o.Cfg.Id, idb = b.Cfg.Id;
    Check("old cats get their own permanent id", id.Length == 32 && idb.Length == 32 && id != idb && File.ReadAllText(Config.FilePath).Contains(id), id);
    o.Life.Learn("Suka kopi tanpa gula"); o.Life.Eat(o.Life.Fav); Check("favorite food is discovered", o.Life.KnowsFav, null); Check("the other cat is not affected", b.Life.Meals == 0 && b.Life.Facts.Count == 0, null);
    double full = o.Life.Full, love = o.Life.Love; for (int i = 0; i < 200; i++) o.Life.Play(); Check("clicking fast does not max the bond in one day", o.Life.Love < love + 26, o.Life.Love); Check("bond level went up", o.Life.Rank == 1, o.Life.Rank);
    now = now.AddDays(1); double before = o.Life.Love; o.Life.Pet(); Check("the next day it can grow again", o.Life.Love > before, o.Life.Love);
    app.Duplicate(o); PetForm d = app.Pets[2]; Check("a duplicate is its own cat", d.Cfg.Id != id && d.Life != o.Life && d.Life.Love < 10 && d.Life.Meals == 0 && d.Life.Parent == "Oren", d.Life.Love); Check("it was told about the user", d.Life.Facts.Contains("Suka kopi tanpa gula"), null);
    d.Life.Learn("Rahasia adik"); Check("after that memories are separate", !o.Life.Facts.Contains("Rahasia adik"), null);
    app.Rename(o, "Bos"); Check("renaming keeps the life", o.Life.Id == id && o.Life.Meals == 1 && o.Life.Cat.Name == "Bos", null); Check("no two cats with one name", app.Rename(b, "bos") != null, null);
    string dn = d.Cfg.Name, did = d.Cfg.Id; app.Remove(d); Check("a removed cat waits in the list", Lives.Away().Count == 1 && cfg.Cats.Count == 2, Lives.Away().Count);
    Lives.Forget(); Check("also after a restart", Lives.Away().Count == 1, null); Check("call back works", app.Recall(Lives.Away()[0]) == null && app.Pets.Count == 3 && app.Pets[2].Cfg.Id == did && app.Pets[2].Cfg.Name == dn && app.Pets[2].Life.Facts.Contains("Rahasia adik") && Lives.Away().Count == 0, null);
    app.Quit();

    Lives.Forget(); cfg = Config.Load(); Life l = Lives.For(cfg.Cats[0]); Check("everything is back after a restart", cfg.Cats.Count == 3 && l.Id == id && l.Cat.Name == "Bos" && l.Meals == 1 && l.Balls == 200 && l.Facts.Count == 1 && l.KnowsFav && l.Diary[0][1] == "Pertama ketemu", l.Meals);
    double best = l.Best; now = now.AddDays(30); l.Sync(); Check("a month away: hungry, bond halved at most, still remembers", l.Hungry && l.Full >= 4 && l.Love >= best / 2 - 0.01 && l.Rank == 1 && l.Facts.Count == 1, l.Full + " " + l.Love + " " + best);
    now = now.AddDays(-60); l.Sync(); Check("a clock set back does no harm", l.Love >= best / 2 - 0.01, l.Love); now = now.AddDays(60); l.Sync(); l.Save();
    File.WriteAllText(Path.Combine(Lives.Dir, id + ".json"), "{rusak"); Lives.Forget(); l = Lives.For(cfg.Cats[0]); Check("a damaged cat file falls back to the previous one", l.Meals == 1 && l.Facts.Count == 1, l.Meals); l.Save();
    File.WriteAllText(Config.FilePath, "rusak"); Lives.Forget(); cfg = Config.Load(); Check("a damaged config: all cats come back", cfg.Cats.Count == 3 && cfg.Cats.Exists(delegate(CatCfg k) { return k.Id == id && k.Name == "Bos"; }), cfg.Cats.Count);
    foreach (CatCfg k in cfg.Cats) k.Id = ""; Lives.Attach(cfg); Check("ids dropped by the old version are found again", cfg.Cats.Exists(delegate(CatCfg k) { return k.Id == id && k.Name == "Bos"; }) && cfg.Cats[0].Id != cfg.Cats[1].Id, null);
    Check("limits on memories", l.Learn("") != null && l.Learn(new string('x', 201)) != null && l.Learn("Suka kopi tanpa gula") != null, null); for (int i = 0; i < 60; i++) l.Learn("fakta " + i); Check("at most 40", l.Facts.Count == 40, l.Facts.Count);
    for (int i = 0; i < 40; i++) l.Forget(0); for (int i = 0; i < 40; i++) l.Learn(i + new string('"', 190)); CatCfg s = l.Cat.Copy(); s.Soul = l.Soul(); Check("command line stays within the limit of Windows", Cli.Quote(Session.BuildArgs(s, null)).Length < 32000, Cli.Quote(Session.BuildArgs(s, null)).Length);
    string soul = l.Soul(); l.Pet(); now = now.AddMinutes(5); Check("what the AI is told stays the same between messages", l.Soul() == soul, null); l.Forget(0); Check("but not after a memory changed", l.Soul() != soul, null);
  }

  [DllImport("user32.dll")] static extern bool SetKeyboardState(byte[] k); [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);
  /// <summary>Sends the real key messages, so Windows makes the same characters out of them as when typing.</summary>
  static void CtrlBack(TextBox t) { byte[] k = new byte[256]; k[0x11] = k[0xA2] = 0x80; SetKeyboardState(k); PostMessage(t.Handle, 0x100, new IntPtr(8), new IntPtr(0x000E0001)); PostMessage(t.Handle, 0x101, new IntPtr(8), new IntPtr(unchecked((int)0xC00E0001))); Pump(60, null); SetKeyboardState(new byte[256]); }
  static void Del(TextBox t, string before, int caret, string after, int at) { t.Text = before; t.Select(caret < 0 ? before.Length : caret, 0); CtrlBack(t); Check("ctrl+backspace: " + before.Replace("\r\n", "|"), t.Text == after && t.SelectionStart == at && t.SelectionLength == 0, "[" + t.Text.Replace("\x7f", "<DEL>") + "] " + t.SelectionStart); }
  static void Type() {
    using (Form f = new Form()) { TextBox old = new TextBox(); old.Multiline = true; f.Controls.Add(old); f.Show(); old.Text = "satu dua"; old.Select(8, 0); CtrlBack(old); Check("a plain text box types the square (the keys of this test are real)", old.Text == "satu dua\x7f", old.Text); }
    Config cfg = new Config(); CatCfg k = new CatCfg(); k.Folder = dir; cfg.Cats.Add(k); App app = new App(cfg); PetForm p = app.Pets[0]; p.OpenChat(); ChatForm c = p.Chat; TextBox t = (TextBox)F(c, "input");
    Del(t, "satu dua tiga", -1, "satu dua ", 9); Del(t, "satu dua   ", -1, "satu ", 5); Del(t, "satu dua tiga", 8, "satu  tiga", 5); Del(t, "satu dua", 7, "satu a", 5); Del(t, "satu", -1, "", 0); Del(t, "", -1, "", 0); Del(t, "satu", 0, "satu", 0); Del(t, "   ", -1, "", 0);
    Del(t, "halo, apa?!", -1, "halo, apa", 9); Del(t, "src/ChatForm.cs", -1, "src/ChatForm.", 13); Del(t, "kopi \ud83d\ude00", -1, "kopi ", 5); Del(t, "atas\r\nbawah", -1, "atas\r\n", 6); Del(t, "atas\r\n", -1, "atas", 4); Del(t, "atas\r\n  ", -1, "atas\r\n", 6); Del(t, "atas\r\n\r\n", -1, "atas\r\n", 6);
    t.Text = "satu dua tiga"; t.Select(5, 3); CtrlBack(t); Check("a selection: only that goes", t.Text == "satu  tiga", t.Text); t.Undo(); Check("ctrl+z brings it back", t.Text == "satu dua tiga", t.Text);
    t.Text = "/model son"; t.Select(10, 0); CtrlBack(t); Check("the / menu follows", t.Text == "/model " && ((ListBox)F(c, "menu")).Visible, t.Text); t.Clear();
    app.ShowCard(p); Pump(1000, delegate { return F(c, "status") != null; }); StatusPanel f2 = (StatusPanel)F(c, "status"); Pick(f2, "Yang diingat"); Pick(f2, "Suruh"); TextBox ed = (TextBox)F(f2, "edit"); Check("typing in the settings", ed.Visible, null); Del(ed, "suka teh", -1, "suka ", 5); Check("and it stays open", ed.Visible, null); app.Quit(); Pump(100, null);
  }

  static void Sheet() {
    int s = 4; using (Bitmap b = new Bitmap(900, 620)) using (Graphics g = Graphics.FromImage(b)) { g.Clear(Color.FromArgb(120, 150, 170)); int x = 0;
      foreach (string c in new string[] { "oren", "siam" }) foreach (object[] k in new object[][] { new object[] { Pose.Eat, Bub.None, 0 }, new object[] { Pose.Eat, Bub.None, 1 }, new object[] { Pose.Happy, Bub.Heart, 0 }, new object[] { Pose.Sit, Bub.Food, 0 } }) { Palette p = Palette.Get(c); Dib(g, Sprites.Rasterize(Sprites.Draw(p, (Pose)k[0], (int)k[2], false, false, (Bub)k[1], 0), p, s), Canvas.W * s, Canvas.H * s, x % 5 * 170, x / 5 * 190); x++; }
      for (int i = 0; i < 4; i++) Dib(g, Art.Ball(i, s), Art.BallSize * s, Art.BallSize * s, 540 + i * 60, 400); for (int i = 0; i < 3; i++) Dib(g, Art.Bowl(Food.All[i].Id, s), Art.BowlW * s, Art.BowlH * s, 540 + i * 90, 480);
      b.Save(Path.Combine(dir, "sheet.png"), ImageFormat.Png); } }
  static void Dib(Graphics g, int[] px, int w, int h, int x, int y) { using (Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppArgb)) { BitmapData d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb); Marshal.Copy(px, 0, d.Scan0, px.Length); b.UnlockBits(d); g.DrawImage(b, x, y, w, h); } }

  [DllImport("user32.dll")] static extern IntPtr GetCursor(); [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
  /// <summary>Asks the cat's window for its mouse pointer the way Windows does.</summary>
  static IntPtr Pointer(PetForm p) { Cursor.Current = Cursors.Default; SendMessage(p.Handle, 0x20, p.Handle, new IntPtr(0x02000001)); return GetCursor(); }
  static void Hands(PetForm p) {
    using (Bitmap q = new Bitmap(280, 140)) using (Graphics g = Graphics.FromImage(q)) { g.Clear(Color.FromArgb(120, 150, 170)); using (Bitmap o = Hand.Draw(false, 8), c = Hand.Draw(true, 8)) { g.DrawImage(o, 6, 6, 128, 128); g.DrawImage(c, 146, 6, 128, 128); } q.Save(Path.Combine(dir, "hands.png"), ImageFormat.Png); }
    Check("the hands are our own", Hand.Open != Cursors.Hand && Hand.Closed != Cursors.SizeAll, null); Check("over the cat: open hand", Pointer(p) == Hand.Open.Handle, null);
    SendMessage(p.Handle, 0x201, new IntPtr(1), new IntPtr(0x00500028)); Check("button held: closed hand", GetCursor() == Hand.Closed.Handle && p.Cursor == Hand.Closed, null);
    p.Capture = false; Check("let go: open hand again", Pointer(p) == Hand.Open.Handle, null); Fi(p, "down").SetValue(p, false); }

  static void Play() {
    Sheet(); Config cfg = new Config(); cfg.Scale = 2; CatCfg k = new CatCfg(); k.Folder = dir; cfg.Cats.Add(k); App app = new App(cfg); PetForm p = app.Pets[0]; Check("cat lands", Pump(5000, delegate { return St(p) == "Sit"; }), St(p)); Hands(p);
    p.Life.Full = 20; Food f = Food.All[0]; Check("food is accepted", p.Feed(f) == null, null); Check("not twice at once", p.Feed(f) != null, null);
    Check("cat walks to the bowl and eats", Pump(6000, delegate { return St(p) == "Eat"; }) && F(p, "bowl") != null && ((Form)F(p, "bowl")).Visible, St(p)); Check("full after eating", Pump(6000, delegate { return p.Life.Meals == 1; }) && p.Life.Full > 50 && F(p, "bowl") == null, p.Life.Full);
    p.Feed(f); Pump(6000, delegate { return St(p) == "Eat"; }); p.DropAt(p.FeetX, p.FeetY - 200); Check("interrupted: bowl goes away", F(p, "bowl") == null, null); Check("and it still gets its food", Pump(12000, delegate { return p.Life.Meals == 2; }), St(p));
    p.Life.Full = 95; Check("a full cat says no", p.Feed(f) != null && p.Life.Meals == 2, null);
    typeof(PetForm).GetField("x", BindingFlags.NonPublic|BindingFlags.Instance).SetValue(p, 600.0); Pump(300, null); MethodInfo rub = typeof(PetForm).GetMethod("Rub", BindingFlags.NonPublic|BindingFlags.Instance); for (int i = 0; i < 12; i++) rub.Invoke(p, new object[] { i % 2 * 30 }); Check("petting", p.Life.Pets == 1 && F(p, "mood").ToString() == "Heart", p.Life.Pets); for (int i = 0; i < 40; i++) rub.Invoke(p, new object[] { i % 2 * 30 }); Check("petting is counted once per five seconds", p.Life.Pets == 1, p.Life.Pets);

    app.ThrowBall(p); Ball b = app.Ball; Check("ball is on screen", Pump(1000, delegate { return b.Visible; }), null); Check("cat runs after it", Pump(4000, delegate { return St(p) == "Run"; }), St(p)); Check("and catches it", Pump(15000, delegate { return p.Life.Balls >= 2; }), p.Life.Balls + " " + St(p));
    b.Throw(99999, -99999); bool inside = true; Pump(2500, delegate { if (b.X < b.Area.Left || b.X > b.Area.Right || b.Y > b.Area.Bottom || b.Y < b.Area.Top) inside = false; return false; }); Check("the ball never leaves the screen", inside, b.X + " " + b.Y);
    app.StowBall(); Check("stowed: cat calms down", Pump(3000, delegate { return St(p) != "Run" && St(p) != "Paw" && b.IsDisposed; }), St(p));

    p.OpenChat(); ChatForm c = p.Chat; RichTextBox log = (RichTextBox)F(c, "log"); Say(c, "/ingat Film favorit gw Totoro"); Check("/ingat", p.Life.Facts.Contains("Film favorit gw Totoro") && log.Text.Contains("ingat: Film"), log.Text); Check("nothing went to the AI", !p.S.Busy, null);
    ((TextBox)F(c, "input")).Text = "/lupa "; Check("/lupa lists it", ((ListBox)F(c, "menu")).Items.Contains("Film favorit gw Totoro"), null); Say(c, "/lupa 1"); Check("/lupa", p.Life.Facts.Count == 0, null); Say(c, "/nama Mochi"); Check("/nama", p.Cfg.Name == "Mochi" && ((Label)F(c, "title")).Text.StartsWith("Mochi"), p.Cfg.Name);
    Say(c, "/diam"); Check("/diam", p.Cfg.Stay && c.Visible, null); Say(c, "/diam"); Check("/diam again", !p.Cfg.Stay, null); p.Life.Full = 40; int m = p.Life.Meals; Say(c, "/makan susu"); Check("/makan", Pump(12000, delegate { return p.Life.Meals == m + 1; }), St(p));
    app.Quit(); Pump(100, null);
  }
  static double X(PetForm p) { return (double)F(p, "x"); }
  static void At(PetForm p, double x) { Fi(p, "x").SetValue(p, x); }
  /// <summary>Starts one kind of play between two cats and waits until it is over.</summary>
  static void Duo(App app, PetForm a, PetForm b, string what, bool photo) {
    Pump(8000, delegate { return St(a) == "Sit" && St(b) == "Sit"; }); At(a, 300); At(b, 520); System.Type act = typeof(PetForm).GetNestedType("Duet", BindingFlags.NonPublic).GetNestedType("Act"); int n = a.Life.Plays, m = b.Life.Plays;
    bool ok = (bool)typeof(PetForm).GetMethod("Begin", BindingFlags.NonPublic|BindingFlags.Instance, null, new System.Type[] { typeof(PetForm), act }, null).Invoke(a, new object[] { b, Enum.Parse(act, what) }); Check(what + " starts", ok, null); if (!ok) return;
    object d = F(a, "duo"); Check(what + ": they meet", Pump(12000, delegate { return (bool)F(d, "Met"); }) && Math.Abs(X(a) - X(b)) < 80, X(a) + " " + X(b)); Pump(1800, null); Rectangle wa = Screen.PrimaryScreen.WorkingArea;
    if (photo) using (Bitmap q = new Bitmap(520, 240)) using (Graphics g = Graphics.FromImage(q)) { g.Clear(Color.FromArgb(120, 150, 170)); int left = (int)Math.Min(X(a), X(b)) - 100; foreach (PetForm p in new PetForm[] { b, a }) { Palette pal = Palette.Get(p.Cfg.Color); Pose po = (Pose)F(p, "duoPose"); Dib(g, Sprites.Rasterize(Sprites.Draw(pal, po, Math.Max(0, (int)F(p, "duoF")), false, (bool)F(p, "left"), (Bub)F(p, "duoBub"), 0), pal, 2), 80, 92, (int)X(p) - left - 40, 120 - (int)(double)F(p, "hop")); } q.Save(Path.Combine(dir, "duo-" + what + ".png"), ImageFormat.Png); }
    if (what != "Chase") Fi(d, "till").SetValue(d, 0L); bool inside = true; double low = 9999, high = 0; Check(what + ": it ends, both remember it", Pump(12000, delegate { low = Math.Min(low, Math.Min(X(a), X(b))); high = Math.Max(high, Math.Max(X(a), X(b))); inside = low >= SystemInformation.VirtualScreen.Left + 28 && high <= SystemInformation.VirtualScreen.Right - 28; return a.Friend == null && b.Friend == null; }) && a.Life.Plays == n + 1 && b.Life.Plays == m + 1 && inside, a.Life.Plays + " " + b.Life.Plays + " " + n + " " + m + " " + low + ".." + high + " in " + wa); }
  static void Busy(PetForm p, bool on) { FieldInfo c = Fi(p.S, "cur"); c.SetValue(p.S, on ? System.Runtime.Serialization.FormatterServices.GetUninitializedObject(c.FieldType) : null); }
  static void Toys() {
    using (Bitmap q = new Bitmap(1000, 180)) using (Graphics g = Graphics.FromImage(q)) { g.Clear(Color.FromArgb(120, 150, 170)); int i = 0; foreach (int f in new int[] { -6, -3, 0, 3, 6, Art.Lying }) Dib(g, Art.Wand(f, 4), Art.WandW * 4, Art.WandH * 4, 5 + 165 * i++, 20); q.Save(Path.Combine(dir, "wand.png"), ImageFormat.Png); }
    using (Bitmap q = new Bitmap(160 * Palette.All.Length, 400)) using (Graphics g = Graphics.FromImage(q)) { g.Clear(Color.FromArgb(120, 150, 170)); for (int i = 0; i < Palette.All.Length * 2; i++) Dib(g, Sprites.Rasterize(Sprites.Draw(Palette.All[i / 2], Pose.Leap, i % 2, false, false, Bub.None, 0), Palette.All[i / 2], 4), 160, 184, i / 2 * 160, i % 2 * 200); q.Save(Path.Combine(dir, "leap.png"), ImageFormat.Png); }
    Config cfg = new Config(); cfg.Scale = 2; foreach (string id in new string[] { "oren", "abu", "item", "putih" }) { CatCfg k = new CatCfg(); k.Folder = dir; k.Color = k.Name = id; cfg.Cats.Add(k); } App app = new App(cfg); List<PetForm> all = new List<PetForm>(app.Pets); PetForm w = all[3]; List<PetForm> three = all.GetRange(0, 3);
    foreach (PetForm p in all) Fi(p, "nextPal").SetValue(p, long.MaxValue); Check("all land", Pump(6000, delegate { return all.TrueForAll(delegate(PetForm p) { return St(p) == "Sit" || St(p) == "Walk"; }); }), null); for (int i = 0; i < 4; i++) At(all[i], 200 + i * 150);
    Busy(w, true); double wx = X(w); bool moved = false, apart = false; all[1].OpenChat(); app.ThrowBall(all[0]); Check("ball: an idle chat is put away", !all[1].Chat.Visible, null);
    Check("ball: every free cat runs", Pump(4000, delegate { if (St(w) != "Sit") moved = true; return three.TrueForAll(delegate(PetForm p) { return St(p) == "Run" || St(p) == "Paw"; }); }), St(all[0]) + St(all[1]) + St(all[2]));
    Check("ball: more than one catches it", Pump(25000, delegate { if (St(w) != "Sit") moved = true; return three.FindAll(delegate(PetForm p) { return p.Life.Balls > 0; }).Count >= 2; }), all[0].Life.Balls + " " + all[1].Life.Balls + " " + all[2].Life.Balls);
    app.ThrowBall(w); Pump(1500, delegate { if (St(w) != "Sit") moved = true; return false; }); Check("ball: the working cat stays out of it, also when thrown from it", !moved && X(w) == wx, St(w));
    app.TakeWand(all[0]); Wand v = app.Wand; Check("one toy at a time", app.Ball == null && Pump(1500, delegate { return v.Visible; }), null); Check("over the wand: open hand", v.Cursor == Hand.Open, null); Check("it flutters to the floor", Pump(6000, delegate { return (bool)F(v, "rest"); }) && v.Y == v.Area.Bottom, v.Y);
    SendMessage(v.Handle, 0x201, new IntPtr(1), new IntPtr(0x00100010)); Pump(100, null); Point m = Cursor.Position; Check("button pressed: it is in the hand", v.Held && v.Cursor == Hand.Closed && !(bool)F(v, "rest") && Math.Abs(v.X - m.X) < 2 && Math.Abs(v.Y - m.Y - 66) < 2, v.X + " " + v.Y + " " + m);
    SendMessage(v.Handle, 0x202, IntPtr.Zero, new IntPtr(0x00100010)); Check("button released: it falls", !v.Held && v.Cursor == Hand.Open && Pump(9000, delegate { return (bool)F(v, "rest"); }), v.Held);
    v.Held = true; Fi(v, "rest").SetValue(v, false); Rectangle a = Screen.PrimaryScreen.WorkingArea; double t0 = app.Now, top = 0; int leaps = 0; bool inside = true, shot = false; moved = false;
    Pump(14000, delegate { double t = (app.Now - t0) / 1000.0; v.X = a.Left + a.Width / 2 + Math.Sin(t * 0.9) * a.Width * 0.3; v.Y = a.Bottom - 70 + Math.Sin(t * 1.7) * 60; if (St(w) != "Sit") moved = true; int up = 0;
      foreach (PetForm p in three) { double h = (double)F(p, "hop"); top = Math.Max(top, h); if (St(p) == "Leap") up++; if (X(p) < a.Left + 28 || X(p) > a.Right - 28 || p.FeetY != a.Bottom) inside = false; } leaps = Math.Max(leaps, up);
      if (!shot && up >= 2 && t > 2) { shot = true; Scene(three, v); } return false; });
    Check("feather: cats jump, also at the same time", leaps >= 2 && top > 40, leaps + " " + top); Check("feather: every free cat catches it", three.TrueForAll(delegate(PetForm p) { return p.Life.Feathers > 0; }), all[0].Life.Feathers + " " + all[1].Life.Feathers + " " + all[2].Life.Feathers); Check("feather: they stay on the floor and on the screen", inside, null); Check("feather: the working cat keeps working", !moved && X(w) == wx, St(w));
    v.Y = a.Bottom - 20; v.X = a.Left + a.Width / 2; Pump(12000, delegate { Fi(v, "Moved").SetValue(v, app.Now); return three.TrueForAll(delegate(PetForm p) { return Math.Abs(X(p) - v.X) < 60; }); }); Pump(1000, null); int seen = 0, good = 0; double near = 9999; Pump(4000, delegate { v.X += Math.Sin(app.Now / 300.0); Fi(v, "Moved").SetValue(v, app.Now); List<double> xs = new List<double>(); foreach (PetForm p in three) xs.Add(X(p)); xs.Sort(); double d = Math.Min(xs[1] - xs[0], xs[2] - xs[1]); near = Math.Min(near, d); seen++; if (d > 14) good++; return false; }); apart = good > seen * 0.8; Check("they stand next to each other, not inside each other", apart, good + " of " + seen + ", nearest " + near); Console.WriteLine("     apart " + good * 100 / seen + "% of the time, nearest " + (int)near);
    Check("held still: they lose interest", Pump(9000, delegate { return three.TrueForAll(delegate(PetForm p) { return St(p) != "Run" && St(p) != "Paw" && St(p) != "Leap"; }); }) && three.TrueForAll(delegate(PetForm p) { return (double)F(p, "hop") == 0; }), St(all[0]));
    Busy(w, false); v.X += 200; Check("done working: joins in", Pump(3000, delegate { v.X += 1; return St(w) == "Run"; }), St(w));
    app.FlipStay(all[0]); At(all[0], a.Left + 100); double at = 0; Pump(1500, delegate { v.X += 1; return St(all[0]) == "Sit"; }); at = X(all[0]); Pump(1500, delegate { v.X += Math.Sin(app.Now / 200.0) * 4; return false; }); Check("stay put: does not run after the feather", X(all[0]) == at, X(all[0]) + " " + at); app.FlipStay(all[0]);
    typeof(Wand).GetMethod("Drop", BindingFlags.NonPublic|BindingFlags.Instance).Invoke(v, null); Check("let go: back on the floor", Pump(6000, delegate { return (bool)F(v, "rest"); }) && !v.Held, v.Y); Lives.Forget(); Config.Load(); Check("catches are remembered", Lives.For(all[1].Cfg).Feathers == all[1].Life.Feathers, null);
    app.StowWand(); Check("put away: cats calm down", Pump(3000, delegate { return v.IsDisposed && all.TrueForAll(delegate(PetForm p) { return St(p) != "Run" && St(p) != "Leap"; }); }), St(all[1])); app.Quit(); Pump(100, null);
  }
  /// <summary>A picture of the cats and the wand as they are right now.</summary>
  static void Scene(List<PetForm> cats, Wand v) {
    using (Bitmap q = new Bitmap(560, 320)) using (Graphics g = Graphics.FromImage(q)) { g.Clear(Color.FromArgb(120, 150, 170)); int l = (int)v.TipX - 280, fl = v.Area.Bottom - 310; foreach (PetForm p in cats) { Palette pal = Palette.Get(p.Cfg.Color); double h = (double)F(p, "hop"); bool up = St(p) == "Leap"; Dib(g, Sprites.Rasterize(Sprites.Draw(pal, up ? Pose.Leap : Pose.Walk, up && (bool)F(p, "caught") ? 1 : 0, false, (bool)F(p, "left"), Bub.None, 0), pal, 2), 80, 92, (int)X(p) - l - 40, (int)(p.FeetY - h) - fl - 92); }
      Dib(g, Art.Wand((int)F(v, "face"), 2), Art.WandW * 2, Art.WandH * 2, (int)v.X - l - Art.WandW, (int)v.Y - fl - Art.WandH * 2); q.Save(Path.Combine(dir, "scene.png"), ImageFormat.Png); }
  }
  static void Pals() {
    Config cfg = new Config(); cfg.Scale = 2; foreach (string id in new string[] { "oren", "abu" }) { CatCfg k = new CatCfg(); k.Folder = dir; k.Color = k.Name = id; cfg.Cats.Add(k); } App app = new App(cfg); PetForm a = app.Pets[0], b = app.Pets[1]; Fi(a, "nextPal").SetValue(a, long.MaxValue); Fi(b, "nextPal").SetValue(b, long.MaxValue);
    foreach (string w in new string[] { "Greet", "Groom", "Box", "Chase", "Nap" }) { Duo(app, a, b, w, true); Fi(a, "nextPal").SetValue(a, long.MaxValue); Fi(b, "nextPal").SetValue(b, long.MaxValue); }
    Check("they know each other, one diary entry", a.Life.Friends.Count == 1 && a.Life.Diary.FindAll(delegate(string[] e) { return e[1] == "Pertama kali main bareng abu"; }).Count == 1, a.Life.Friends.Count);

    At(a, 200); At(b, 600); Check("asked by the user", app.PlayTogether(a, b) == null && Pump(8000, delegate { return a.Friend == b && b.Friend == a; }), St(a)); a.OpenChat(); Pump(100, null); Check("opening the chat ends it for both", a.Friend == null && b.Friend == null && St(b) != "Duo", St(b)); a.Chat.Hide();
    app.PlayTogether(a, b); Pump(8000, delegate { return a.Friend == b; }); a.DropAt(300, 300); Check("carried away: the other one lets go too", b.Friend == null && St(b) != "Duo", St(b)); Pump(3000, delegate { return St(a) == "Sit"; });
    app.PlayTogether(a, b); Pump(8000, delegate { return a.Friend == b; }); app.HideCats(true); Check("hiding ends it", a.Friend == null && b.Friend == null, null); app.HideCats(false); Pump(300, null);
    app.PlayTogether(a, b); Pump(8000, delegate { return a.Friend == b; }); b.Life.Full = 20; b.Feed(Food.All[0]); Check("food goes first", Pump(12000, delegate { return b.Life.Meals == 1; }) && a.Friend == null, St(b));

    Pump(4000, delegate { return St(a) == "Sit" && St(b) == "Sit"; }); At(b, 700); At(a, 300); app.FlipStay(b); Check("stay is saved", File.ReadAllText(Config.FilePath).Contains("\"stay\":true"), null);
    double at = X(b); Check("who stays put gets visited, also when it is the one asked", app.PlayTogether(b, a) == null && Pump(12000, delegate { return b.Friend == a && (bool)F(F(b, "duo"), "Met"); }) && X(b) == at && Math.Abs(X(a) - at) < 80, X(a) + " " + X(b)); Pump(600, null); Fi(F(b, "duo"), "till").SetValue(F(b, "duo"), 0L); Check("and does not move while playing", Pump(12000, delegate { return b.Friend == null; }) && X(b) == at, X(b));
    MethodInfo dec = typeof(PetForm).GetMethod("Decide", BindingFlags.NonPublic|BindingFlags.Instance); for (int i = 0; i < 400; i++) dec.Invoke(b, new object[] { app.Now }); Pump(500, null); Check("stay put: never walks or jumps by itself", X(b) == at, X(b)); b.Life.Full = 20; int m = b.Life.Meals; b.Feed(Food.All[0]); Check("and eats where it sits", Pump(12000, delegate { return b.Life.Meals == m + 1; }) && X(b) == at, X(b));
    app.FlipStay(a); At(a, 200); Pump(200, null); Check("both stay put and far apart: says why not", app.PlayTogether(a, b) != null, null); app.FlipStay(a); app.FlipStay(b);

    Fi(a, "nextPal").SetValue(a, 0L); Fi(b, "nextPal").SetValue(b, 0L); At(a, 300); At(b, 700); object sit = F(a, "st"); int tries = 0; while (a.Friend == null && tries++ < 200) { Fi(a, "st").SetValue(a, sit); dec.Invoke(a, new object[] { app.Now }); } Check("also by themselves, but not every time", a.Friend == b && Pump(3000, delegate { return St(a) == "Duo" && St(b) == "Duo"; }), tries + " " + St(a) + " " + St(b)); app.Remove(b); Pump(100, null); Check("removing one frees the other", a.Friend == null && St(a) != "Duo", St(a)); app.Quit(); Pump(100, null);
  }
  static void Family() {
    Directory.CreateDirectory(Lives.Dir); string cats = ""; string[] col = { "oren", "abu", "abu", "item", "putih", "abu" }; string[] ids = new string[6];
    for (int i = 0; i < 6; i++) { ids[i] = new string((char)('a' + i), 32); string one = "\"id\":\"" + ids[i] + "\",\"home\":true,\"name\":\"K" + i + "\",\"color\":\"" + col[i] + "\""; if (i < 2) cats += (i > 0 ? "," : "") + "{" + one + "}"; File.WriteAllText(Path.Combine(Lives.Dir, ids[i] + ".json"), "{" + one + ",\"gone\":" + (i < 2 ? "false" : "true") + ",\"love\":" + (10 + i) + ",\"best\":" + (10 + i) + ",\"diary\":[[\"25/12/2026\",\"Pertama ketemu\"]]}"); }
    File.WriteAllText(Config.FilePath, "{\"scale\":2,\"kennelX\":0,\"cats\":[" + cats + "]}"); Lives.Forget(); Config cfg = Config.Load(); App app = new App(cfg); PetForm p = app.Pets[0]; List<Life> away = Lives.Away();
    Check("cats that were in the kennel are just there", app.Pets.Count == 2 && p.Visible && app.Pets[1].Visible, null); Check("six from before: five stay, different colors first", Lives.Known().Count == 5 && away.Exists(delegate(Life l) { return l.Id == ids[3]; }) && away.Exists(delegate(Life l) { return l.Id == ids[4]; }) && away.Exists(delegate(Life l) { return l.Id == ids[5]; }), Lives.Known().Count);
    Check("the sixth is kept on disk", File.Exists(Path.Combine(Lives.Dir, ids[2] + ".json")) && File.ReadAllText(Path.Combine(Lives.Dir, ids[2] + ".json")).Contains("K2"), null); Lives.Forget(); Config.Load(); Check("the same five after a restart", Lives.Known().Count == 5 && !Lives.Known().Exists(delegate(Life l) { return l.Id == ids[2]; }), null);
    app.Duplicate(p); Check("no new cat when all five are known", app.Pets.Count == 2, app.Pets.Count); List<Choice> add = App.Adds(); Check("only the known ones can come", add.Count == 3 && !add.Exists(delegate(Choice c) { return c.Id == "new"; }), add.Count);
    foreach (Choice c in add) Check("comes back: " + c.Label, app.Add(c.Id, p) == null, null); Check("all five here, nobody left to add", app.Pets.Count == 5 && App.Adds().Count == 0, app.Pets.Count); p.OpenChat(); Do(F(p.Chat, "twin"), "OnClick", EventArgs.Empty); Pump(300, null); Check("the button says so", ((RichTextBox)F(p.Chat, "log")).Text.Contains("udah di sini"), null);
    app.Remove(app.Pets[4]); Check("sent away: that one can come back", App.Adds().Count == 1 && App.Adds()[0].Id != "new", null); Do(F(p.Chat, "twin"), "OnClick", EventArgs.Empty); Pump(400, null); StatusPanel f = (StatusPanel)F(p.Chat, "status"); Check("the button opens the choice", f != null && Rows((ListBox)F(f, "list")).Contains(App.Adds()[0].Label), null); Shot(p.Chat, "tambah");
    app.NameCat(p); Pump(500, null); f = (StatusPanel)F(p.Chat, "status"); TextBox ed = (TextBox)F(f, "edit"); Check("rename from the menu: the box is ready", ed.Visible && ed.Text == "K0", ed.Text); Shot(p.Chat, "nama"); ed.Text = "Mochi"; Do(f, "ProcessCmdKey", new Message(), Keys.Enter); Check("renamed", p.Cfg.Name == "Mochi", p.Cfg.Name); app.Quit(); Pump(100, null);
  }
  static void Card() {
    Config cfg = new Config(); cfg.Scale = 2; CatCfg k = new CatCfg(); k.Folder = dir; cfg.Cats.Add(k); App app = new App(cfg); PetForm p = app.Pets[0]; Pump(5000, delegate { return St(p) == "Sit"; }); p.OpenChat(); ChatForm c = p.Chat; app.Duplicate(p); for (int i = 0; i < 25; i++) p.Life.Note("Kenangan nomor " + i);
    int m; p.Life.Learn("Kerja shift malam, jadi jangan bangunin gw pagi-pagi kalau nggak penting banget ya"); c.Hide(); app.ShowCard(p); Pump(1000, delegate { return F(c, "status") != null; }); StatusPanel f = (StatusPanel)F(c, "status"); ListBox li = (ListBox)F(f, "list");
    Check("the card opens inside the chat", c.Visible && f.Parent == c && li.Items[0].ToString().StartsWith("Kartu kucing") && Rows(li).Contains("Kenyang: "), Rows(li)); Shot(c, "card");
    p.Life.Full = 40; m = p.Life.Meals; Pick(f, "Kasih makan"); Shot(c, "card-makan"); Pick(f, "Susu"); Check("feeding from the card", ((string)F(f, "note")).Contains("nyamperin susu") && Pump(12000, delegate { return p.Life.Meals == m + 1; }), F(f, "note")); string full = "Kenyang: " + Math.Round(p.Life.Full) + "%"; Check("the card follows by itself", Pump(3000, delegate { return Rows(li).Contains(full); }), full + " in " + Rows(li));
    Pick(f, "Main bareng"); Check("the other cat can be chosen from the card", Rows(li).Contains(app.Pets[1].Cfg.Name), Rows(li)); Shot(c, "card-main"); Do(f, "ProcessCmdKey", new Message(), Keys.Escape);
    Pick(f, "Yang diingat"); Shot(c, "card-ingatan"); Pick(f, "Suruh"); TextBox ed = (TextBox)F(f, "edit"); Check("a memory can be typed", ed.Visible && ed.MaxLength == 200, null); Shot(c, "card-ketik"); ed.Text = "Suka teh"; Do(f, "ProcessCmdKey", new Message(), Keys.Enter); Check("and is remembered", p.Life.Facts.Contains("Suka teh") && Rows(li).Contains("Suka teh") && !ed.Visible, Rows(li));
    Pick(f, "Kerja shift"); Check("the whole text can be read", Rows(li).Contains("penting banget ya"), Rows(li)); Shot(c, "card-satu"); Pick(f, "Lupain ini"); Check("only that one is forgotten", p.Life.Facts.Count == 1 && p.Life.Facts[0] == "Suka teh", p.Life.Facts.Count);
    Do(f, "ProcessCmdKey", new Message(), Keys.Escape); Check("esc goes back to the card", (string)F(f, "page") == "Kartu kucing", F(f, "page")); Pick(f, "Kenangan"); Check("memories, latest first", Rows(li).Contains("Pertama ketemu") && Rows(li).IndexOf("nomor 24") < Rows(li).IndexOf("nomor 3"), Rows(li)); Shot(c, "card-kenangan"); for (int i = 0; i < 6; i++) Do(f, "ProcessCmdKey", new Message(), Keys.Down); Check("down scrolls them", li.TopIndex > 0, li.TopIndex);
    Do(f, "ProcessCmdKey", new Message(), Keys.Escape); Pick(f, "Lempar bola"); Pump(300, null); Check("the ball puts the chat away", app.Ball != null && f.Closed && !c.Visible, null); app.StowBall();
    app.ShowCard(p); Pump(300, null); app.Remove(p); Pump(100, null); Check("removing the cat closes its card", c.IsDisposed && app.Pets.Count == 1, null); app.Quit(); Pump(100, null);
  }
  static string Rows(ListBox li) { string s = ""; foreach (object o in li.Items) s += o + "\n"; return s; }
  static void Pick(StatusPanel f, string left) { Do(f, "Pick", ((List<Line>)F(f, "lines")).FindIndex(delegate(Line l) { return l.Can && l.Kind != Kind.Back && l.Left.StartsWith(left); })); Pump(50, null); }

  static string Mark { get { return Path.Combine(Config.Dir, "lahir-lagi.txt"); } }
  /// <summary>This exe as the new Meong: started without arguments, after a restart. Reports whether the old one had really let go.</summary>
  static int Reborn() {
    bool first; using (Mutex m = new Mutex(true, "Local\\MeongAssistant" + Environment.GetEnvironmentVariable("MEONG_DIR").Replace('\\', '/'), out first)) { Config c = Config.Load(); string s = first + "|" + c.Cats.Count + "|" + Lives.For(c.Cats[0]).Facts.Count; File.WriteAllText(Mark + ".tmp", s); File.Move(Mark + ".tmp", Mark); } return 0; }
  /// <summary>The real Main of Meong, ended by the button in the settings.</summary>
  static void Restart() {
    bool began = false, quiet = false; App app = null;
    Application.Idle += delegate { if (began) return; PetForm p = null; foreach (Form o in Application.OpenForms) if (o is PetForm) p = (PetForm)o; if (p == null) return; began = true; app = (App)F(p, "app");
      app.Ui.Post(delegate { app.Duplicate(p); p.Life.Learn("Suka kopi"); app.OpenSettings(p); System.Windows.Forms.Timer t = new System.Windows.Forms.Timer(); t.Interval = 500; t.Tick += delegate { t.Stop(); StatusPanel f = (StatusPanel)F(p.Chat, "status"); f.Open("Aplikasi Meong", null, null); Shot(p.Chat, "restart"); quiet = !File.Exists(Mark); int i = ((List<Line>)F(f, "lines")).FindIndex(delegate(Line l) { return l.Left == "Restart Meong"; }); Do(f, "Pick", i); }; t.Start(); }, null); };
    typeof(App).Assembly.GetType("Meong.Program").GetMethod("Main", BindingFlags.NonPublic|BindingFlags.Static).Invoke(null, null);
    Check("the button closes all cats", began && quiet && app.Pets.Count == 0, began + " " + quiet); DateTime e = DateTime.UtcNow.AddSeconds(20); while (!File.Exists(Mark) && DateTime.UtcNow < e) Thread.Sleep(50);
    string s = File.Exists(Mark) ? File.ReadAllText(Mark) : "never started"; Check("a new one starts, alone, with all cats and memories", s == "True|2|1", s); }
  static object Do(object o, string n, params object[] a) { return o.GetType().GetMethod(n, BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Public).Invoke(o, a); }
  static void Shot(Form f, string n) { f.Refresh(); Application.DoEvents(); using (Bitmap q = new Bitmap(f.Width, f.Height)) { using (Graphics g = Graphics.FromImage(q)) { IntPtr dc = g.GetHdc(); PrintWindow(f.Handle, dc, 2); g.ReleaseHdc(dc); } q.Save(Path.Combine(dir, n + ".png"), ImageFormat.Png); } }
  /// <summary>What Windows reports when the user clicks another app.</summary>
  static void Other(App app, ChatForm c) { Do(c, "OnDeactivate", EventArgs.Empty); Do(app, "OnWinEvent", IntPtr.Zero, 3u, new IntPtr(0x7FFFFFF0), 0, 0, 0u, 0u); }
  static void Pin() {
    Config cfg = new Config(); cfg.Scale = 2; CatCfg k = new CatCfg(); k.Folder = dir; cfg.Cats.Add(k); App app = new App(cfg); PetForm p = app.Pets[0]; Pump(5000, delegate { return St(p) == "Sit"; });
    p.OpenChat(); ChatForm c = p.Chat; Shot(c, "pin-off"); Point at = c.Location; c.Grab(new Point(c.Left + 20, c.Top + 10)); c.Drag(new Point(c.Left - 200, c.Top - 100)); Check("not pinned: title bar does not move it", c.Location == at, c.Location);
    Other(app, c); Check("not pinned: another app hides it", !c.Visible, null);
    p.OpenChat(); at = c.Location; Button b = (Button)F(c, "pin"); Do(b, "OnClick", EventArgs.Empty); Check("button pins it in place", k.Pin && c.Visible && c.Location == at, c.Location); Shot(c, "pin-on");
    Other(app, c); Check("pinned: stays with another app", c.Visible, null); p.SetHidden(true); Check("pinned: stays with a fullscreen app, cat hides", c.Visible && !p.Visible, null); p.SetHidden(false);
    Rectangle wa = Screen.PrimaryScreen.WorkingArea; c.Grab(new Point(c.Left + 20, c.Top + 10)); c.Drag(new Point(wa.Left + 60, wa.Top + 50)); c.Drop(); Check("title bar moves it", c.Location == new Point(wa.Left + 40, wa.Top + 40), c.Location);
    c.Drag(new Point(900, 900)); Check("let go: it stops following", c.Location == new Point(wa.Left + 40, wa.Top + 40), c.Location);
    p.DropAt(wa.Right - 100, wa.Top + 300); Pump(1500, null); Check("cat moves, chat does not", c.Visible && c.Location == new Point(wa.Left + 40, wa.Top + 40), c.Location);
    p.Chat.Hide(); p.OpenChat(); Check("closed and opened: same spot", c.Location == new Point(wa.Left + 40, wa.Top + 40), c.Location);
    c.Grab(c.Location); c.Drag(new Point(99999, 99999)); c.Drop(); Check("never leaves the screen", wa.Contains(c.Bounds), c.Bounds);
    CatCfg r = Config.Load().Cats[0]; Check("saved", r.Pin && r.PinX == c.Left && r.PinY == c.Top, r.PinX + " " + r.PinY);
    c.Stream("satu dua"); c.StreamEnd(); c.Done(true, null); Other(app, c); Check("an answer arrives while pinned", c.Visible && ((RichTextBox)F(c, "log")).Text.Contains("satu dua"), null);
    PermReq q = new PermReq(); q.Id = "x"; q.Tool = "Write"; q.Input = Json.Obj("file_path", "a.txt"); p.S.Pending.Add(q); c.Permission(); Check("a permission question shows in it", c.Visible && ((Panel)F(c, "perm")).Visible, null); p.S.Pending.Clear(); c.Permission();
    app.ThrowBall(p); Pump(300, null); Check("ball: pinned chat stays, cat still plays", c.Visible && Pump(4000, delegate { return St(p) == "Run"; }), St(p)); app.StowBall();
    app.Duplicate(p); Check("a duplicate starts unpinned", !app.Pets[1].Cfg.Pin && k.Pin, null); app.Pets[1].OpenChat(); Other(app, app.Pets[1].Chat); Check("only the pinned one stays", c.Visible && !app.Pets[1].Chat.Visible, null);
    Say(c, "/pin"); Check("/pin lets go, back to the cat", !k.Pin && c.Visible && c.Location != new Point(r.PinX, r.PinY), c.Location); Other(app, c); Check("and it hides again", !c.Visible, null);
    c.SetPin(true); Check("pinning a closed chat opens it", c.Visible && k.Pin, null); Do(c, "ProcessCmdKey", new Message(), Keys.Escape); Check("esc still closes it", !c.Visible && k.Pin, null); app.Quit(); Pump(100, null);
  }
  static bool Open(PetForm p) { p.OpenChat(); return p.Chat.Visible; }

  static void Ai() {
    Config cfg = new Config(); CatCfg k = new CatCfg(); k.Folder = dir; k.Model = "haiku"; k.Mode = "chat"; k.Name = "Mochi"; cfg.Cats.Add(k); App app = new App(cfg); PetForm p = app.Pets[0]; p.Life.Learn("Minuman favorit gw teh melati"); p.OpenChat();
    Say(p.Chat, "Jawab satu kalimat pendek: siapa nama lo, dan minuman favorit gw apa?"); Check("answer arrives", Pump(60000, delegate { return !p.S.Busy; }), null); string s = ((RichTextBox)F(p.Chat, "log")).Text; Check("the AI knows its name and the memory", s.Contains("Mochi") && s.ToLower().Contains("melati"), s); app.Quit();
  }
}
