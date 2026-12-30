// The "/status" panel against the real Claude CLI. Build next to src\*.cs with /main:StatusTest, set MEONG_DIR to an empty folder, run: StatusTest.exe <output folder> <part>
// Parts, independent of each other: look (reads limits, sends one tiny message to Haiku) | set (changes settings, only inside a temporary CLAUDE_CONFIG_DIR)
using System; using System.Collections.Generic; using System.Drawing; using System.Drawing.Imaging; using System.IO; using System.Reflection; using System.Runtime.InteropServices; using System.Threading; using System.Windows.Forms; using Meong;
static class StatusTest {
  [DllImport("user32.dll", CharSet=CharSet.Unicode, SetLastError=true)] static extern IntPtr CreateDesktop(string n, IntPtr a, IntPtr b, int f, uint acc, IntPtr s);
  [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)] struct SI { public int cb; public string r, desktop, title; public int x, y, w, h, cx, cy, fill, flags; public short show, r2; public IntPtr r3, i, o, e; }
  [StructLayout(LayoutKind.Sequential)] struct PI { public IntPtr p, t; public int pid, tid; }
  [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)] static extern bool CreateProcess(string app, System.Text.StringBuilder cmd, IntPtr a, IntPtr b, bool inherit, uint f, IntPtr env, string dir, ref SI si, out PI pi);
  [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr h, uint ms); [DllImport("kernel32.dll")] static extern bool GetExitCodeProcess(IntPtr h, out int c); [DllImport("kernel32.dll")] static extern bool TerminateProcess(IntPtr h, uint c);
  /// <summary>Runs this exe again on its own hidden desktop, so the test never touches the user's screen.</summary>
  static int Relaunch(string[] a) {
    string desk = "MeongStatus" + a[1]; IntPtr d = CreateDesktop(desk, IntPtr.Zero, IntPtr.Zero, 0, 0x10000000, IntPtr.Zero); if (d == IntPtr.Zero) { Console.WriteLine("no private desktop"); return 1; }
    SI si = new SI(); si.cb = Marshal.SizeOf(typeof(SI)); si.desktop = desk; PI pi; string log = Path.Combine(a[0], "log.txt");
    if (!CreateProcess(null, new System.Text.StringBuilder("\"" + Assembly.GetExecutingAssembly().Location + "\" \"" + a[0] + "\" " + a[1] + " child"), IntPtr.Zero, IntPtr.Zero, false, 0x08000000, IntPtr.Zero, null, ref si, out pi)) { Console.WriteLine("start failed " + Marshal.GetLastWin32Error()); return 1; }
    if (WaitForSingleObject(pi.p, 100000) != 0) { TerminateProcess(pi.p, 99); Console.WriteLine("TIMEOUT"); }
    int c; GetExitCodeProcess(pi.p, out c); Console.Write(File.ReadAllText(log)); return c; }
  [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
  static int fails; static string dir;
  static void Check(string n, bool ok, object x) { if (!ok) fails++; Console.WriteLine((ok ? "PASS " : "FAIL ") + n + (ok ? "" : " -> " + x)); }
  static object F(object o, string n) { return o.GetType().GetField(n, BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Public).GetValue(o); }
  static object M(object o, string n, params object[] a) { return o.GetType().GetMethod(n, BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Public).Invoke(o, a); }
  static void Pump(int ms, Func<bool> until) { DateTime e = DateTime.UtcNow.AddMilliseconds(ms); while (DateTime.UtcNow < e && (until == null || !until())) { Application.DoEvents(); Thread.Sleep(10); } }
  /// <summary>An item of the menu at the top of the chat; null when it isn't there.</summary>
  static ToolStripMenuItem Tool(ChatForm c, string start) { ContextMenuStrip m = new ContextMenuStrip(); c.GetType().GetMethod("ToolItems", BindingFlags.NonPublic|BindingFlags.Instance).Invoke(c, new object[] { m.Items }); foreach (ToolStripItem i in m.Items) if (i.Text.StartsWith(start)) return (ToolStripMenuItem)i; return null; }
  static void Shot(Control part, string n) { Control f = part.TopLevelControl ?? part; f.Refresh(); Application.DoEvents(); using (Bitmap b = new Bitmap(f.Width, f.Height)) { using (Graphics g = Graphics.FromImage(b)) { IntPtr dc = g.GetHdc(); PrintWindow(f.Handle, dc, 2); g.ReleaseHdc(dc); } b.Save(Path.Combine(dir, n + ".png"), ImageFormat.Png); } }
  /// <summary>Rows without readable text where their name should be, as really painted: the content of the list alone doesn't prove that it can be seen.</summary>
  static string Blank(StatusPanel f) {
    ListBox li = (ListBox)F(f, "list"); Control top = f.TopLevelControl; top.Refresh(); Application.DoEvents(); string bad = "";
    using (Bitmap b = new Bitmap(top.Width, top.Height)) { using (Graphics g = Graphics.FromImage(b)) { IntPtr dc = g.GetHdc(); PrintWindow(top.Handle, dc, 2); g.ReleaseHdc(dc); }
      for (int i = 0; i < li.Items.Count; i++) { Rectangle r = li.GetItemRectangle(i); if (r.Bottom > li.ClientSize.Height) break; r.Offset(f.Left + li.Left, f.Top + li.Top); Color back = b.GetPixel(r.X + 60, r.Y + 4); int ink = 0;
        for (int y = r.Y + 6; y < r.Bottom - 5; y++) for (int x = r.X + 40; x < r.X + 110; x++) { Color p = b.GetPixel(x, y); if (Math.Abs(p.R - back.R) + Math.Abs(p.G - back.G) + Math.Abs(p.B - back.B) > 150) ink++; }
        if (ink < 15) bad += li.Items[i] + " (" + ink + ")\n"; } }
    return bad; }
  static void Key(Control f, Keys k) { M(f, "ProcessCmdKey", new Message(), k); }
  static void Say(ChatForm c, string s) { ((TextBox)F(c, "input")).Text = s; M(c, "Submit"); }
  static string All(StatusPanel f) { List<string> l = new List<string>(); foreach (object o in ((ListBox)F(f, "list")).Items) l.Add(o.ToString()); return string.Join("\n", l.ToArray()); }
  static bool Ready(StatusPanel f) { return !(bool)F(f, "loading") && !(bool)F(f, "saving"); }
  static Line Get(StatusPanel f, string left) { return ((List<Line>)F(f, "lines")).Find(delegate(Line l) { return l.Left.StartsWith(left); }); }
  static StatusPanel Find(ChatForm c) { return (StatusPanel)F(c, "status"); }
  /// <summary>Windows of Meong besides the chats and the cats: the settings must not need any.</summary>
  static string Extra() { string s = ""; foreach (Form o in Application.OpenForms) if (o.Visible && !(o is ChatForm) && !(o is PetForm)) s += o.GetType().Name + " "; return s; }
  static int Main(string[] a) {
    dir = a[0]; if (a.Length < 3) return Relaunch(a);
    if (a[1] == "set") { string home = Path.Combine(dir, "claude-home"); Directory.CreateDirectory(home); Environment.SetEnvironmentVariable("CLAUDE_CONFIG_DIR", home); }
    StreamWriter o = new StreamWriter(Path.Combine(dir, "log.txt")); o.AutoFlush = true; Console.SetOut(o);
    Thread t = new Thread(delegate() { try { Run(a[1]); } catch (Exception e) { fails++; Console.WriteLine(e); } });
    t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join(); Console.WriteLine(fails == 0 ? "ALL PASS" : fails + " FAILED"); Environment.Exit(fails); return 0; }

  static void Run(string part) {
    if (Environment.GetEnvironmentVariable("MEONG_DIR") == null) throw new Exception("MEONG_DIR is not set");
    string work = Path.Combine(dir, "work"); Directory.CreateDirectory(work);
    Config cfg = new Config(); CatCfg k = new CatCfg(); k.Folder = work; k.Model = "haiku"; cfg.Cats.Add(k); App app = new App(cfg); PetForm pet = app.Pets[0]; pet.OpenChat(); ChatForm c = pet.Chat;
    if (part == "look") Look(app, pet, c, k); else Change(app, pet, c, k, work);
    Check("nothing in the error log", !File.Exists(Path.Combine(Config.Dir, "error.log")), "see error.log"); app.Quit();
  }

  /// <summary>Runs a command that opens the panel, then the checks, then closes it.</summary>
  static void With(ChatForm c, string cmd, Action<StatusPanel> body) { With(c, cmd, delegate { Say(c, cmd); }, body); }
  static void With(ChatForm c, string cmd, Action open, Action<StatusPanel> body) {
    open(); Pump(1500, delegate { return Find(c) != null; }); StatusPanel f = Find(c); Check(cmd + " opens the panel", f != null, null); if (f == null) return;
    Check(cmd + ": is inside the chat, no window of its own", f.Parent == c && f.Visible && Extra() == "", Extra()); try { body(f); } catch (Exception e) { fails++; Console.WriteLine(e); }
    f.Close(); Pump(100, null); Check(cmd + ": chat is back after closing", c.Visible && !c.Asking && Find(c) == null && f.IsDisposed && !c.Controls.Contains(f), c.Visible + " " + c.Asking); }

  static void Look(App app, PetForm pet, ChatForm c, CatCfg k) {
    With(c, "/token", delegate(StatusPanel f) {
      Pump(25000, delegate { return Ready(f); }); string s = All(f); Check("empty chat: limits yes, no tokens yet", s.Contains("Sesi 5 jam") && s.Contains("Mingguan") && s.Contains("Reset ") && s.Contains("Belum ada token"), s); });
    Say(c, "Reply only: OK"); Pump(50000, delegate { return !pet.S.Busy; }); Check("one message sent", pet.S.Id != null, ((RichTextBox)F(c, "log")).Text);
    With(c, "/status", delegate(StatusPanel f) {
      Check("covers the chat", f.Bounds == Rectangle.Inflate(c.ClientRectangle, -1, -1) && c.Controls.GetChildIndex(f) == 0, f.Bounds); Shot(f, "0-loading"); Pump(25000, delegate { return Ready(f); });
      string s = All(f); foreach (string w in new string[] { "AI: Claude", "Akun: ", "Paket: ", "Model: Haiku", "claude-haiku", "Izin: Tanya dulu", "Folder: ", "ID obrolan: " + pet.S.Id }) Check("status has " + w.Split(':')[0], s.Contains(w), "missing " + w);
      Check("no load error", F(f, "error") == null, F(f, "error")); Shot(f, "1-status");
      Key(f, Keys.Right); s = All(f); foreach (string w in new string[] { "Sesi 5 jam", "Konteks obrolan ini", " token", "Isi obrolan: ", "Input: ", "Output: ", "Setara harga API: $" }) Check("tokens have " + w.Trim(), s.Contains(w), "missing " + w);
      Shot(f, "2-token"); for (int i = 0; i < 40; i++) Key(f, Keys.Down); Check("down scrolls the tokens", ((ListBox)F(f, "list")).TopIndex > 3, null); Shot(f, "3-token-end");
      ListBox li = (ListBox)F(f, "list"); Func<string> at = delegate { return li.SelectedItem == null ? "" : li.SelectedItem.ToString(); };
      Key(f, Keys.Tab); Check("settings start with the pages", li.SelectedIndex == 1 && at().StartsWith("AI & izin: Claude"), at()); Shot(f, "4-settings"); Check("text is painted on the first page", Blank(f) == "", Blank(f)); Key(f, Keys.Down); Check("down moves", at().StartsWith("Kucing"), at());
      foreach (string p in new string[] { "AI & izin", "Kucing", "Kartu kucing", "Tampilan chat", "Aplikasi Meong", "Lanjutan" }) { M(f, "Open", p, null, null); Pump(50, null); Shot(f, "5-" + p.Split(' ')[0]); Check(p + ": text is painted", Blank(f) == "", Blank(f)); int hi = 0; for (int i = 0; i < li.Items.Count; i++) hi += li.GetItemHeight(i); Check(p + " fits without scrolling", hi <= li.ClientSize.Height, hi + " > " + li.ClientSize.Height); Key(f, Keys.Escape); Check(p + ": esc goes one step back", !f.IsDisposed && f.Visible && at().StartsWith(p), at()); }
      M(f, "Open", "AI & izin", null, "Izin"); Key(f, Keys.Enter); Check("choices open in the panel, the current one selected", at().StartsWith("Tanya dulu: dipilih"), at()); Shot(f, "5-izin");
      Key(f, Keys.Up); Key(f, Keys.Enter); Check("picking goes back to the row", k.Mode == "chat" && at().StartsWith("Izin: Chat aja"), k.Mode + " " + at()); k.Mode = "ask"; M(f, "Mark", "Izin"); Key(f, Keys.Enter); Key(f, Keys.Left); Check("left leaves the choices", at().StartsWith("Izin"), at());
      M(f, "Open", "AI & izin", null, "Kedalaman mikir"); Key(f, Keys.Enter); Shot(f, "5-mikir"); M(f, "Open", "Kucing", null, "Warna"); Key(f, Keys.Enter); Shot(f, "5-warna");
      M(f, "Open", "Kucing", null, "Nama"); Key(f, Keys.Enter); TextBox ed = (TextBox)F(f, "edit"); Check("name can be typed", ed.Visible && ed.Text == "Oren", ed.Text); Shot(f, "5-nama"); ed.Text = " "; Key(f, Keys.Enter); Check("an empty name is refused", ed.Visible && k.Name == "Oren", k.Name); ed.Text = "Mochi"; Key(f, Keys.Enter); Check("name is saved", !ed.Visible && k.Name == "Mochi" && at().StartsWith("Nama: Mochi"), k.Name + " " + at()); app.Rename(pet, "Oren");
      M(f, "Open", "", null, null); Key(f, Keys.Escape); Check("esc goes back to the chat", f.Closed && Find(c) == null && c.Visible, null); });
    Tool(c, "Pengaturan").PerformClick(); Check("the menu in the chat opens the settings inside it", Find(c) != null && All(Find(c)).StartsWith("Mau atur apa?") && Extra() == "", Extra()); c.Hide(); Check("hiding the chat closes the settings", Find(c) == null, null); pet.OpenChat(); Pump(100, null);
    foreach (string menu in new string[] { "CatItems", "TrayItems" }) using (ContextMenuStrip m = new ContextMenuStrip()) {
      if (menu == "CatItems") M(app, menu, m.Items, pet); else M(app, menu, m.Items); List<string> l = new List<string>(); ToolStripItem set = null; foreach (ToolStripItem i in m.Items) { if (!(i is ToolStripSeparator)) l.Add(i.Text); if (i.Text == "Pengaturan…") set = i; }
      Check(menu + " is short and has the settings", l.Count <= 12 && set != null && l[l.Count - 1].StartsWith("Tutup Meong"), string.Join(" | ", l.ToArray())); MenuLook.On(m, app.Cfg); m.Show(new Point(50, 50)); Pump(150, null); Shot(m, "7-" + menu); m.Close(); c.Hide();
      With(c, menu + " > Pengaturan", delegate { set.PerformClick(); }, delegate(StatusPanel f) { Check(menu + ": lands on the first page", c.Visible && All(f).StartsWith("Mau atur apa?"), All(f)); }); }
    app.Cfg.ChatColor = 0x14342B; app.Relook(); With(c, "/token", delegate(StatusPanel f) { Pump(25000, delegate { return Ready(f); }); Shot(f, "6-colored"); });
    k.Ai = "opencode"; With(c, "/token", delegate(StatusPanel f) { Pump(300, null); Check("other AI: says it is not supported", All(f).Contains("belum didukung") && Ready(f), All(f)); Key(f, Keys.Right); string h = All(f); M(f, "Open", "AI & izin", null, null); h += All(f); M(f, "Open", "Lanjutan", null, null); h += All(f); Check("other AI: no Claude settings", !h.Contains("Claude") && !h.Contains("Bahasa") && !h.Contains("Gaya") && h.Contains("Izin"), h); }); k.Ai = "claude";
  }

  static void Change(App app, PetForm pet, ChatForm c, CatCfg k, string work) {
    string file = Path.Combine(dir, "claude-home", "settings.json"), local = Path.Combine(work, ".claude", "settings.local.json");
    With(c, "/setelan", delegate(StatusPanel f) {
      M(f, "Open", "Lanjutan", null, null); Pump(25000, delegate { return Ready(f); }); Check("settings are read", Get(f, "Ringkas").Right == "nyala" && Get(f, "Gaya").Right == "default", All(f));
      Get(f, "Ringkas").Run(null); Pump(25000, delegate { return Ready(f); }); Check("auto-compact off is saved by the CLI", Get(f, "Ringkas").Right == "mati" && File.ReadAllText(file).Contains("\"autoCompactEnabled\": false"), All(f) + F(f, "note")); Check("says saved", ((string)F(f, "note")).StartsWith("Kesimpen"), F(f, "note"));
      M(f, "Open", "AI & izin", null, null); Check("language is read", Get(f, "Bahasa").Right == "Ikut bahasa lo", All(f)); Get(f, "Bahasa").Run("Bahasa Indonesia"); Pump(25000, delegate { return Ready(f); }); Check("language is saved", Get(f, "Bahasa").Right == "Bahasa Indonesia" && File.ReadAllText(file).Contains("Bahasa Indonesia"), All(f) + F(f, "note"));
      Check("language shows as picked", Get(f, "Bahasa").Options().Exists(delegate(Choice x) { return x.On && x.Id == "Bahasa Indonesia"; }), null);
      Get(f, "Bahasa").Run("default"); Pump(25000, delegate { return Ready(f); }); Check("language back to default", Get(f, "Bahasa").Right == "Ikut bahasa lo", All(f) + F(f, "note"));
      M(f, "Open", "Lanjutan", null, null); Check("styles come from the CLI", Get(f, "Gaya").Options().Count >= 3, Get(f, "Gaya").Options().Count); Get(f, "Gaya").Run("Concise"); Pump(25000, delegate { return Ready(f); }); Check("style is saved in the folder", Get(f, "Gaya").Right == "Concise" && File.Exists(local), All(f) + F(f, "note"));
      M(f, "Set", "autoCompact", "ngawur"); Pump(25000, delegate { return Ready(f); }); Check("a refusal of the CLI is shown", ((string)F(f, "note")).Contains("true or false"), F(f, "note"));
      M(f, "Open", "AI & izin", null, null); Get(f, "Model").Run("sonnet"); Get(f, "Kedalaman").Run("low"); Get(f, "Izin").Run("edit"); Check("model, effort, permission", k.Model == "sonnet" && k.Effort == "low" && k.Mode == "edit" && Get(f, "Izin").Right == "Auto edit", All(f)); Pump(25000, delegate { return Ready(f); });
      M(f, "Open", "Kucing", null, null); Get(f, "Warna").Run("abu"); Check("color, and the name that came with the old one", k.Color == "abu" && k.Name == "Abu", k.Color + " " + k.Name); Line z = Get(f, "Ukuran"); Check("size goes from 1x to 12x", z.Min == 10 && z.Max == 120, z.Min + " " + z.Max); z.Set(120); Check("largest", app.Cfg.Scale == 12 && Config.Load().Scale == 12, app.Cfg.Scale); z.Set(13); Check("sizes in between", app.Cfg.Scale == 1.3 && Config.Load().Scale == 1.3 && z.Shown == "1,3x", z.Shown); z.Set(10); Check("smallest", app.Cfg.Scale == 1 && Config.Load().Scale == 1, app.Cfg.Scale); z.Set(40); Check("size", app.Cfg.Scale == 4 && z.Now() == 40, All(f)); Get(f, "Sembunyiin").Run(null); Check("hide cats, the settings stay open", app.Cfg.HideCats && !pet.Visible && !f.Closed && f.Visible, null); Get(f, "Sembunyiin").Run(null);
      Get(f, "Diam").Run(null); M(f, "Open", "Aplikasi Meong", null, null); Get(f, "Ngumpet").Run(null); Config r = Config.Load(); Check("own settings are on disk", r.Cats[0].Stay && !r.HideFullscreen && r.Scale == 4 && r.Cats[0].Effort == "low", null); });
    With(c, "/tampilan", delegate(StatusPanel f) { Check("/tampilan lands on its page", (string)F(f, "page") == "Tampilan chat", F(f, "page")); });
    With(c, "/pengaturan", delegate(StatusPanel f) {
      M(f, "Open", "Kucing", null, null); app.Duplicate(pet); M(f, "Open", "Kucing", null, null); Shot(f, "8-kucing"); int asked = 0; System.Windows.Forms.Timer t = new System.Windows.Forms.Timer(); t.Interval = 150;
      t.Tick += delegate { foreach (Form o in Application.OpenForms) if (o is Prompt) { asked++; t.Stop(); Rectangle r = c.Bounds; Check("the question is in the middle of the chat", r.Contains(o.Bounds) && !f.Closed && c.Visible, o.Bounds + " in " + r); Shot(o, "8-tanya"); o.DialogResult = DialogResult.No; return; } }; t.Start();
      Get(f, "Hapus").Run(null); Pump(1500, delegate { return asked > 0; }); Pump(200, null); t.Stop(); Check("no = the cat stays, settings still open", asked == 1 && app.Pets.Count == 2 && !f.Closed, asked + " " + app.Pets.Count); app.Remove(app.Pets[1]); });
    bool gone = false; With(c, "/status", delegate(StatusPanel f) { PermReq p = new PermReq(); p.Id = "x"; p.Tool = "Write"; p.Input = Json.Obj("file_path", "a.txt"); pet.S.Pending.Add(p); c.Permission(); gone = f.Closed; }); Check("a permission question closes the panel", gone && ((Panel)F(c, "perm")).Visible, null); pet.S.Pending.Clear(); c.Permission();
  }
}
