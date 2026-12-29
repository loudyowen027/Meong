// Appearance settings of the chat box. Needs no AI. Build next to src\*.cs with /main:LookTest, set MEONG_DIR to an empty folder, run: LookTest.exe <output folder>
using System; using System.Drawing; using System.Drawing.Imaging; using System.IO; using System.Reflection; using System.Runtime.InteropServices; using System.Threading; using System.Windows.Forms; using Meong;
static class LookTest {
  [DllImport("user32.dll", CharSet=CharSet.Unicode, SetLastError=true)] static extern IntPtr CreateDesktop(string n, IntPtr a, IntPtr b, int f, uint acc, IntPtr s);
  [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)] struct SI { public int cb; public string r, desktop, title; public int x, y, w, h, cx, cy, fill, flags; public short show, r2; public IntPtr r3, i, o, e; }
  [StructLayout(LayoutKind.Sequential)] struct PI { public IntPtr p, t; public int pid, tid; }
  [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)] static extern bool CreateProcess(string app, System.Text.StringBuilder cmd, IntPtr a, IntPtr b, bool inherit, uint f, IntPtr env, string dir, ref SI si, out PI pi);
  [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr h, uint ms); [DllImport("kernel32.dll")] static extern bool GetExitCodeProcess(IntPtr h, out int c); [DllImport("kernel32.dll")] static extern bool TerminateProcess(IntPtr h, uint c);
  /// <summary>Runs this exe again on its own hidden desktop, so the test never touches the user's screen.</summary>
  static int Relaunch(string[] a) {
    IntPtr d = CreateDesktop("MeongLookTest", IntPtr.Zero, IntPtr.Zero, 0, 0x10000000, IntPtr.Zero); if (d == IntPtr.Zero) { Console.WriteLine("no private desktop"); return 1; }
    SI si = new SI(); si.cb = Marshal.SizeOf(typeof(SI)); si.desktop = "MeongLookTest"; PI pi; string log = Path.Combine(a[0], "log.txt");
    if (!CreateProcess(null, new System.Text.StringBuilder("\"" + Assembly.GetExecutingAssembly().Location + "\" \"" + a[0] + "\" child"), IntPtr.Zero, IntPtr.Zero, false, 0x08000000, IntPtr.Zero, null, ref si, out pi)) { Console.WriteLine("start failed " + Marshal.GetLastWin32Error()); return 1; }
    if (WaitForSingleObject(pi.p, 120000) != 0) TerminateProcess(pi.p, 99);
    int c; GetExitCodeProcess(pi.p, out c); Console.Write(File.ReadAllText(log)); return c; }
  [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
  [DllImport("user32.dll")] static extern IntPtr GetWindowDC(IntPtr h);
  [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr d, int x, int y, int w, int h, IntPtr s, int sx, int sy, int op);
  static int fails; static string dir;
  static void Check(string n, bool ok, object x) { if (!ok) fails++; Console.WriteLine((ok ? "PASS " : "FAIL ") + n + (ok ? "" : " -> " + x)); }
  static object F(object o, string n) { return o.GetType().GetField(n, BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Public).GetValue(o); }
  static void Pump(int ms) { DateTime e = DateTime.UtcNow.AddMilliseconds(ms); while (DateTime.UtcNow < e) { Application.DoEvents(); Thread.Sleep(10); } }
  /// <summary>print = drawn from scratch; otherwise the pixels that are really in the window now, so leftovers from scrolling show up.</summary>
  static Bitmap Grab(Form f, bool print) { Bitmap b = new Bitmap(f.Width, f.Height); using (Graphics g = Graphics.FromImage(b)) { IntPtr dc = g.GetHdc(); if (print) PrintWindow(f.Handle, dc, 0); else { IntPtr w = GetWindowDC(f.Handle); BitBlt(dc, 0, 0, b.Width, b.Height, w, 0, 0, 0xCC0020); Native.ReleaseDC(f.Handle, w); } g.ReleaseHdc(dc); } return b; }
  static Bitmap Shot(Form f, string n) { Pump(150); Bitmap b = Grab(f, false); b.Save(Path.Combine(dir, n + ".png"), ImageFormat.Png); return b; }
  static int Diff(Bitmap a, Bitmap b, Rectangle r) { int n = 0; for (int y = r.Top; y < r.Bottom; y++) for (int x = r.Left; x < r.Right; x++) { Color p = a.GetPixel(x, y), q = b.GetPixel(x, y); if (Math.Abs(p.R - q.R) + Math.Abs(p.G - q.G) + Math.Abs(p.B - q.B) > 40) n++; } return n; }
  static void Same(Form f, Rectangle r, string n) { using (Bitmap a = Shot(f, n)) { f.Invalidate(true); f.Refresh(); Pump(150); using (Bitmap b = Grab(f, false)) { int d = Diff(a, b, r); Check("no leftovers: " + n, d == 0, d + " pixels"); } } }
  static object M(object o, string n, params object[] a) { return o.GetType().GetMethod(n, BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Public).Invoke(o, a); }
  static void Key(Control f, Keys k) { M(f, "ProcessCmdKey", new Message(), k); }
  static int Row(StatusPanel f, string left) { return ((System.Collections.Generic.List<Line>)F(f, "lines")).FindIndex(delegate(Line l) { return l.Can && l.Kind != Kind.Back && l.Left.StartsWith(left); }); }
  /// <summary>Real mouse messages on a slider; at = 0..1 along its track.</summary>
  static void Mouse(ListBox li, int row, double at, bool press) { Rectangle r = li.GetItemRectangle(row); int w = r.Width - App.S(48), x = Math.Min(2000, r.X + App.S(24) + (int)(at * w)), y = r.Y + App.S(33); Native.SendMessage(li.Handle, press ? 0x201 : 0x200, new IntPtr(1), new IntPtr(y << 16 | x)); }
  static void Up(ListBox li) { Native.SendMessage(li.Handle, 0x202, IntPtr.Zero, IntPtr.Zero); }
  static int Main(string[] a) {
    dir = a[0]; if (a.Length < 2) return Relaunch(a);
    StreamWriter o = new StreamWriter(Path.Combine(dir, "log.txt")); o.AutoFlush = true; Console.SetOut(o);
    Thread t = new Thread(delegate() { try { Run(); } catch (Exception e) { fails++; Console.WriteLine(e); } });
    t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join(); Console.WriteLine(fails == 0 ? "ALL PASS" : fails + " FAILED"); Environment.Exit(fails); return 0; }

  static void Click(Control log, int x, int y) { IntPtr at = new IntPtr(y << 16 | x); Native.SendMessage(log.Handle, 0x201, new IntPtr(1), at); Native.SendMessage(log.Handle, 0x202, IntPtr.Zero, at); Pump(100); }
  /// <summary>Steps of the AI are folded into one line, and the user's messages have a field behind them.</summary>
  static void Folded(App app, PetForm pet, ChatForm c, Transcript log, Control wall, Rectangle area) {
    app.Cfg.Opacity = 99; app.Relook(); c.Restart(); ChatLog l = new ChatLog(); l.Add("u", "Tolong cek projectnya,\nterus rapihin ya"); l.Add("t", "Bash: git status"); l.Add("i", "diizinkan"); l.Add("t", "Read: a.txt"); l.Add("a", "Beres, **satu** file."); l.Id = "x"; c.Reopen(l);
    Check("reopened steps are folded", log.Text.Contains("► Jalanin 1 command, lihat file 1x\n") && !log.Text.Contains("git status") && !log.Text.Contains("diizinkan"), log.Text);
    M(c, "You", "Pesan kedua yang agak panjang supaya kepotong jadi beberapa baris di chat yang sempit ini, biar kelihatan kotaknya ikut melebar ke bawah."); c.ToolLine("Bash: npm test"); c.ToolLine("Edit: b.txt"); c.ToolLine("WebSearch: kucing"); c.ToolLine("mcp__x: y"); c.Stream("Jawaban **kedua** ");
    string folded = log.Text; Check("live steps share one line", folded.Contains("► Jalanin 1 command, ubah file 1x, cari di web 1x, pakai 1 alat lain\n") && !folded.Contains("npm test"), folded);
    Same(c, area, "16-folded"); Theme th = (Theme)F(c, "th"); Point u = log.GetPositionFromCharIndex(folded.IndexOf("Pesan kedua")), an = log.GetPositionFromCharIndex(folded.IndexOf("Jawaban"));
    using (Bitmap b = Grab(c, false)) { int x = wall.Left + log.Right - 60 - App.S(10); Color p = b.GetPixel(wall.Left + log.Left + App.S(7), wall.Top + log.Top + u.Y + 8), q = b.GetPixel(wall.Left + log.Left + log.ClientSize.Width - App.S(12), wall.Top + log.Top + an.Y + 8); Check("only the user's message has a field", Math.Abs(p.R - th.Bubble.R) + Math.Abs(p.G - th.Bubble.G) + Math.Abs(p.B - th.Bubble.B) < 12 && Math.Abs(q.R - th.Bg.R) + Math.Abs(q.G - th.Bg.G) + Math.Abs(q.B - th.Bg.B) < 12, p + " " + q); }
    Point h = log.GetPositionFromCharIndex(folded.IndexOf("► Jalanin 1 command, lihat")); Click(log, h.X + 20, h.Y + 6);
    Check("a click unfolds the steps", log.Text.Contains("▼ Jalanin 1 command, lihat file 1x\nBash: git status\n diizinkan\nRead: a.txt\n") && !log.Text.Contains("npm test"), log.Text); Same(c, area, "17-unfolded");
    c.Stream("selesai."); c.StreamEnd(); Check("unfolding while answering keeps the answer whole", log.Text.EndsWith("\nJawaban kedua selesai.\n"), log.Text);
    int second = log.Text.IndexOf("► Jalanin 1 command, ubah"); h = log.GetPositionFromCharIndex(second); Click(log, h.X + 20, h.Y + 6); Check("the group below opens too", log.Text.Contains("Bash: npm test\nEdit: b.txt\n"), log.Text);
    app.Cfg.ChatColor = 0x14342B; app.Relook(); Same(c, area, "18-other-color"); h = log.GetPositionFromCharIndex(log.Text.IndexOf("▼ Jalanin 1 command, ubah")); Click(log, h.X + 20, h.Y + 6); h = log.GetPositionFromCharIndex(log.Text.IndexOf("▼ Jalanin 1 command, lihat")); Click(log, h.X + 20, h.Y + 6);
    Check("folding again after a color change", log.Text == folded.Replace("Jawaban **kedua** ", "Jawaban kedua selesai.\n"), log.Text);
    log.Select(log.Text.IndexOf("Beres"), 1); Check("the answer is not indented", log.SelectionIndent == 0 && log.SelectionRightIndent == 0, log.SelectionIndent); log.Select(log.TextLength, 0);
    foreach (int rgb in new int[] { -1, 0xFFFFFF, 0, 0x808080, 0xFF0000, 0x0000FF, 0x00FF00, 0xF6A54A }) { app.Cfg.ChatColor = rgb; Theme t = Theme.For(app.Cfg); double k = Theme.Contrast(t.Text, t.Bubble); Check("message readable on its field " + rgb.ToString("X6"), k >= 3.9, k.ToString("0.0")); }
    app.Cfg.ChatColor = -1; app.Relook(); M(c, "You", "awal"); c.ToolLine("Bash: x"); for (int i = 0; i < 4; i++) { c.Stream(new string('a', 90000)); c.StreamEnd(); } c.ToolLine("Bash: ekor"); Check("positions survive trimming a long chat", log.Text.EndsWith("► Jalanin 1 command\n") && log.TextLength < 310000, log.TextLength);
    c.Restart(); c.ToolLine("Bash: baru"); Check("a new chat starts clean", log.Text.EndsWith("► Jalanin 1 command\n"), log.Text);
  }
  static void Run() {
    Check("config is a sandbox", Environment.GetEnvironmentVariable("MEONG_DIR") != null, Config.Dir);
    Config cfg = new Config(); CatCfg k = new CatCfg(); k.Folder = dir; cfg.Cats.Add(k); App app = new App(cfg); PetForm pet = app.Pets[0];
    pet.OpenChat(); ChatForm c = pet.Chat; Transcript log = (Transcript)F(c, "log"); Control wall = (Control)F(c, "wall"); TextBox input = (TextBox)F(c, "input");
    Console.WriteLine("     transcript class " + Desk.ClassOf(log.Handle));
    ChatLog l = new ChatLog(); l.Add("u", "Halo, coba tes 😺"); l.Add("a", "## Judul\nIni **tebal** dan `kode`, link https://example.com/abc di sini.\n```\nint x = 1;\n```\n- satu\n- dua"); l.Add("t", "Read a.txt"); l.Add("e", "Contoh error"); l.Id = "x"; c.Reopen(l);
    cfg.Opacity = 99; app.Relook(); // a layered window keeps its own pixels, which is what Grab reads
    string text = log.Text; Shot(c, "1-default").Dispose(); Theme th0 = (Theme)F(c, "th");

    int[] colors = { 0xFFFFFF, 0x000000, 0x808080, 0x777777, 0xFF0000, 0x0000FF, 0x00FF00, 0xFFE3EC, 0x14342B, 0xB85A0C, 0xF6A54A };
    foreach (int rgb in colors) { cfg.ChatColor = rgb; Theme t = Theme.For(cfg); double x = Theme.Contrast(t.Text, t.Bg), y = Theme.Contrast(t.Dim, t.Bg), z = Theme.Contrast(t.Accent, t.Bg); Check("readable on " + rgb.ToString("X6"), x >= 3.9 && y >= 2.6 && z >= 3, x.ToString("0.0") + " " + y.ToString("0.0") + " " + z.ToString("0.0")); }

    cfg.ChatColor = 0x14342B; app.Relook(); Theme th = (Theme)F(c, "th");
    Check("text survives a color change", log.Text == text, log.Text);
    log.Select(text.IndexOf("Judul"), 1); Check("written text is recolored", log.SelectionColor.ToArgb() == th.Text.ToArgb(), log.SelectionColor);
    log.Select(text.IndexOf("kode"), 1); Check("code box is recolored", log.SelectionBackColor.ToArgb() == th.Code.ToArgb(), log.SelectionBackColor);
    foreach (string p in new string[] { ", link", "di sini", "satu", "tebal" }) { log.Select(text.IndexOf(p), 1); Check("no code box behind: " + p, log.SelectionBackColor.ToArgb() != th.Code.ToArgb(), log.SelectionBackColor); }
    log.Select(text.IndexOf("Contoh"), 1); Check("error is recolored", log.SelectionColor.ToArgb() == th.Error.ToArgb(), log.SelectionColor); log.Select(log.TextLength, 0);
    using (Bitmap b = Shot(c, "2-color")) Check("background has the color", b.GetPixel(wall.Left + 3, wall.Top + 3).ToArgb() == th.Bg.ToArgb(), b.GetPixel(wall.Left + 3, wall.Top + 3));

    c.Stream("Bagian **pertama** https://example.com/x "); cfg.ChatColor = 0xFFE3EC; app.Relook(); c.Stream("bagian kedua."); c.StreamEnd();
    Check("color change while answering", log.Text.EndsWith("Bagian pertama https://example.com/x bagian kedua.\n") && log.Text.StartsWith(text), log.Text.Substring(Math.Min(text.Length, log.TextLength)));

    string pic = Path.Combine(dir, "sumber.jpg");
    using (Bitmap b = new Bitmap(1800, 900)) { using (Graphics g = Graphics.FromImage(b)) using (System.Drawing.Drawing2D.LinearGradientBrush br = new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(0, 0, 1800, 900), Color.DeepSkyBlue, Color.DarkOrange, 60f)) { g.FillRectangle(br, 0, 0, 1800, 900); for (int i = 0; i < 40; i++) g.FillEllipse(i % 2 == 0 ? Brushes.White : Brushes.Purple, i * 173 % 1700, i * 97 % 800, 90, 90); } b.Save(pic, ImageFormat.Jpeg); }
    cfg.ChatColor = -1; Wallpaper.Import(cfg, pic); File.Delete(pic); app.Relook();
    Check("image is active, original not needed", log.See && Wallpaper.Get(cfg) != null, null); text = log.Text;
    Rectangle area = new Rectangle(wall.Left, wall.Top, wall.Width, wall.Height); Same(c, area, "3-image");
    using (Bitmap b = Grab(c, false)) { System.Collections.Generic.HashSet<int> seen = new System.Collections.Generic.HashSet<int>(); for (int y = log.Top + 5; y < log.Bottom - 5; y += 3) seen.Add(b.GetPixel(wall.Left + log.Right - 60, wall.Top + y).ToArgb()); Check("image shows behind the text", seen.Count > 20, seen.Count); }
    for (int i = 0; i < 25; i++) c.Stream("Baris nomor " + i + " yang lumayan panjang biar kelihatan kalau ada sisa gambar.\n"); Same(c, area, "4-streaming"); c.StreamEnd(); Same(c, area, "5-answer");
    Native.SendMessage(log.Handle, 0x115, new IntPtr(2), IntPtr.Zero); Same(c, area, "6-page-up"); for (int i = 0; i < 5; i++) Native.SendMessage(log.Handle, 0x115, new IntPtr(0), IntPtr.Zero); Same(c, area, "7-line-up");
    Native.SendMessage(log.Handle, 0x20A, new IntPtr(120 << 16), IntPtr.Zero); Pump(1500); Same(c, area, "8-wheel"); log.Select(5, 60); log.Select(0, 0); Same(c, area, "9-deselect");
    string was = cfg.ChatImage; string bad = Path.Combine(dir, "bukan.png"); File.WriteAllText(bad, "bukan gambar"); string err = null; try { Wallpaper.Import(cfg, bad); } catch (Exception e) { err = e.Message; }
    Check("a broken image is refused, the old one stays", err != null && err.Contains("nggak kebaca") && cfg.ChatImage == was, err);

    cfg.Opacity = 60; cfg.ChatColor = 0x3A1F3D; cfg.Save(); app.Relook(); Check("opacity is applied", Math.Abs(c.Opacity - 0.6) < 0.01, c.Opacity);
    Config r = Config.Load(); Check("settings survive a restart", r.Opacity == 60 && r.ChatColor == 0x3A1F3D && r.ChatImage == was && r.ImageClear == cfg.ImageClear && r.Scale == 3, r.Opacity + " " + r.ChatColor + " " + r.ChatImage);
    File.WriteAllText(Config.FilePath, "{\"chatOpacity\":0,\"chatColor\":99999999,\"chatImage\":\"..\\\\x.png\",\"chatImageClear\":500}"); r = Config.Load(); Check("bad values fall back", r.Opacity == 100 && r.ChatColor == -1 && r.ChatImage == "" && r.ImageClear == 40, null);

    pet.OpenChat(); input.Text = "/tampilan"; M(c, "Submit"); Pump(300); StatusPanel f = (StatusPanel)F(c, "status"); Check("/tampilan opens inside the chat", f != null && f.Parent == c && c.Visible && input.Text == "", null); Rows li = (Rows)F(f, "list"); Shot(c, "10-settings").Dispose();
    Mouse(li, Row(f, "Transparansi"), 0.5, true); Pump(200); Check("slider changes the open chat", Math.Abs(cfg.Opacity - 65) <= 1 && Math.Abs(c.Opacity - cfg.Opacity / 100.0) < 0.01, cfg.Opacity); Mouse(li, Row(f, "Transparansi"), 9, false); Pump(200); Check("dragging past the end stops at the limit", cfg.Opacity == Config.MinOpacity && Config.Load().Opacity == cfg.Opacity, cfg.Opacity); Up(li); Mouse(li, Row(f, "Transparansi"), 0, true); Up(li); Check("and back to solid", cfg.Opacity == 100, cfg.Opacity); cfg.Opacity = 99; app.Relook();
    li.SelectedIndex = Row(f, "Kejelasan"); int clear = cfg.ImageClear; Key(f, Keys.Right); Pump(150); Check("arrow keys move a slider", cfg.ImageClear > clear, cfg.ImageClear);
    M(f, "UseImage", bad); Check("a broken image is explained", ((string)F(f, "note")).Contains("nggak kebaca") && cfg.ChatImage == was, F(f, "note"));
    M(f, "PickDot", 2); Pump(100); Check("a color is applied and saved", cfg.ChatColor == 0xFFE3EC && Config.Load().ChatColor == 0xFFE3EC && li.BackColor == Theme.For(cfg).Bg, cfg.ChatColor); Shot(c, "11-pink").Dispose();
    li.SelectedIndex = Row(f, "Gambar"); Key(f, Keys.Enter); Shot(c, "12-gambar").Dispose(); li.SelectedIndex = Row(f, "Hapus gambar"); Key(f, Keys.Enter); Pump(100); Check("image removed and its file deleted", !log.See && cfg.ChatImage == "" && !File.Exists(Path.Combine(Config.Dir, was)), cfg.ChatImage); Check("its slider goes away", Row(f, "Kejelasan") < 0, null); Shot(c, "13-tanpa-gambar").Dispose();
    M(f, "PickDot", 9); Check("own color starts at the current one", (string)F(f, "page") == "Bikin warna sendiri" && cfg.ChatColor == 0xFFE3EC && Math.Abs((int)F(f, "hue") - 341) <= 1 && (int)F(f, "val") == 100, F(f, "hue")); Mouse(li, Row(f, "Warna"), 0.6, true); Up(li); Mouse(li, Row(f, "Kepekatan"), 0.5, true); Up(li); Mouse(li, Row(f, "Terang"), 0.35, true); Up(li); Pump(200);
    Color own = Color.FromArgb(cfg.ChatColor); Check("own color is mixed", own.B > own.R + 20 && own.B < 110 && Config.Load().ChatColor == cfg.ChatColor, own); Shot(c, "14-campur").Dispose(); Key(f, Keys.Escape); Check("esc goes back to the look page", (string)F(f, "page") == "Tampilan chat" && li.SelectedItem.ToString().Contains("Bikinan sendiri"), li.SelectedItem); Shot(c, "15-campur-kepilih").Dispose();
    foreach (int rgb in colors) { Color q = Color.FromArgb(rgb); int top = Math.Max(q.R, Math.Max(q.G, q.B)), low = Math.Min(q.R, Math.Min(q.G, q.B)); Color z = Color.FromArgb(Theme.Hsv((int)Math.Round(q.GetHue()) % 360, top == 0 ? 0 : (int)Math.Round((top - low) * 100.0 / top), (int)Math.Round(top / 2.55))); Check("mixing gives back " + rgb.ToString("X6"), Math.Abs(z.R - q.R) + Math.Abs(z.G - q.G) + Math.Abs(z.B - q.B) <= 9, z); }
    li.SelectedIndex = Row(f, "Balikin"); Key(f, Keys.Enter); Pump(100); Check("back to the default look", c.Opacity == 1 && cfg.ChatColor == -1 && ((Theme)F(c, "th")).Same(th0) && log.TextLength > 100, null);
    Key(f, Keys.Escape); Key(f, Keys.Escape); Pump(100); Check("two steps back to the chat", f.Closed && F(c, "status") == null && c.Visible && !c.Asking, null);
    Folded(app, pet, c, log, wall, area);
    Check("nothing in the error log", !File.Exists(Path.Combine(Config.Dir, "error.log")), "see error.log"); app.Quit();
  }
}
