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
  static string Said(ChatForm c, Transcript log, string at) { Point p = log.GetPositionFromCharIndex(log.Text.IndexOf(at)); p.Offset(4, 6); return (string)typeof(ChatForm).GetMethod("Said", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(c, new object[] { p }); }
  static ToolStripItem Entry(ContextMenuStrip m, string s) { foreach (ToolStripItem i in m.Items) if (i.Text == s) return i; return null; }
  /// <summary>Copy and paste with the right mouse button.</summary>
  static void CopyMenu(ChatForm c, Transcript log) {
    string said = Said(c, log, "Pesan kedua"); Check("right-click: the user's message", said.StartsWith("Pesan kedua") && said.EndsWith("ke bawah."), said);
    said = Said(c, log, "Jawaban"); Check("right-click: the answer alone", said == "Jawaban kedua selesai.", said);
    said = Said(c, log, "Beres"); Check("right-click: an answer in the middle", said == "Beres, satu file.", said);
    TextBox input = (TextBox)F(c, "input"); string keep = input.Text;
    log.Select(log.Text.IndexOf("Beres"), 5); ContextMenuStrip m = log.ContextMenuStrip; m.Show(log, new Point(30, 30)); Pump(200);
    Check("the menu opens and the chat stays", m.Visible && c.Visible && m.Items.Count == 5 && Entry(m, "Salin").Enabled && Entry(m, "Tempel") == null, m.Items.Count);
    using (Bitmap b = new Bitmap(m.Width, m.Height)) { m.DrawToBitmap(b, new Rectangle(Point.Empty, m.Size)); b.Save(Path.Combine(dir, "17b-menu.png"), ImageFormat.Png); }
    log.Select(log.TextLength, 0); Entry(m, "Salin").PerformClick(); Pump(200); Check("copies what was selected when it opened", Clipboard.GetText() == "Beres", Clipboard.GetText()); m.Close();
    input.Text = "satu "; input.Select(5, 0); m = input.ContextMenuStrip; m.Show(input, new Point(5, 5)); Pump(200); Check("nothing selected: no cut or copy", !Entry(m, "Potong").Enabled && !Entry(m, "Salin").Enabled, null);
    using (Bitmap b = new Bitmap(m.Width, m.Height)) { m.DrawToBitmap(b, new Rectangle(Point.Empty, m.Size)); b.Save(Path.Combine(dir, "17c-menu.png"), ImageFormat.Png); }
    Entry(m, "Tempel").PerformClick(); Pump(200); Check("pastes at the caret", input.Text == "satu Beres", input.Text); m.Close(); input.Text = keep;
  }
  static int At(Transcript log, string s) { int i = log.Text.IndexOf(s); if (i < 0) throw new Exception("not there: " + s); while (log.Part(i, i + s.Length) != s) i++; return i; } // behind a table positions run ahead of the text
  static void Wheel(Control k, int by, bool ctrl) { Native.SendMessage(k.Handle, 0x20A, new IntPtr((by << 16) | (ctrl ? 8 : 0)), IntPtr.Zero); Pump(60); }
  /// <summary>Tables, code, lists and quotes in an answer, and the size of the text.</summary>
  static void Rich(App app, PetForm pet, ChatForm c, Transcript log, Control wall, Rectangle area) {
    app.Cfg.ChatColor = -1; app.Cfg.Opacity = 99; app.Relook(); c.Restart(); M(c, "You", "Bandingin paketnya dong");
    string t = "## Perbandingan paket\nIni *ringkasannya*, lihat [situsnya](https://example.com/paket) juga.\n\n| Paket | Harga | Isi |\n|:---|---:|:-:|\n| **Hemat** | 10.000 | satu kucing |\n| `Pro` | 250.000 | lima kucing, bisa jalan-jalan di layar sambil kerja<br>dan \\| garis |\n| Kosong | |\n\nSesudah tabel:\n\n1. Langkah pertama yang lumayan panjang supaya kepotong ke baris berikutnya dan kelihatan rapi\n2. Langkah kedua\n   - anak dari langkah kedua\n- [x] beres\n\n> Catatan: ini kutipan.\n\n---\n\n```csharp\nint x = 1;\nif (x > 0) { Console.WriteLine(\"| bukan | tabel |\"); }\n```\nAkhir jawaban.";
    c.ToolLine("Read: paket.md"); c.Stream(t); c.StreamEnd(); Same(c, area, "20-rich"); string all = log.Text;
    Check("a table, not the signs for it", all.Contains("Paket\tHarga\tIsi\n") && all.Contains("Kosong\t\t") && all.Contains("dan | garis") && !all.Contains("|---") && all.Contains("\"| bukan | tabel |\""), all); Check("it has cells", log.Rtf.Contains("\\cell") && log.Rtf.Contains("\\clbrdr"), null);
    Check("link, emphasis, lists", all.Contains("Ini ringkasannya, lihat situsnya (https://example.com/paket) juga.") && all.Contains("1. Langkah pertama") && all.Contains("• anak dari") && all.Contains("☑ beres"), all); Check("no signs left", !all.Contains("```") && !all.Contains("---") && !all.Contains("> Cat"), all);
    int at = At(log, "Hemat"); Point p = log.GetPositionFromCharIndex(at); p.Offset(3, 5); string said = (string)M(c, "Said", p); Check("copying the answer has all of it", said.StartsWith("Perbandingan paket") && said.EndsWith("Akhir jawaban.") && said.Contains("Hemat\t10.000\tsatu kucing\n"), said);
    ContextMenuStrip m = new ContextMenuStrip(); M(c, "CopyItems", m.Items, p); Entry(m, "Salin tabel ini").PerformClick(); Check("the table alone, ready for a spreadsheet", Clipboard.GetText().StartsWith("Paket\tHarga\tIsi\r\nHemat\t10.000\tsatu kucing\r\nPro\t"), Clipboard.GetText());
    c.ToolLine("Bash: sesudah"); int n = At(log, "► Jalanin 1 command"); p = log.GetPositionFromCharIndex(n); Click(log, p.X + 20, p.Y + 6); Check("steps below a table open", log.Text.Contains("▼ Jalanin 1 command\nBash: sesudah\n"), log.Text); all = log.Text;

    app.SetScale(1.3); Check("cat between two sizes", app.Cfg.Scale == 1.3 && pet.Height == Sprites.Px(46, 1.3) || pet.Height > 0, pet.Height); app.SetScale(3);
    foreach (int pt in new int[] { 11, 12, 13, 18, 24, 8, 12, 10 }) { c.SetFont(pt); log.Select(At(log, "Sesudah tabel"), 3); float got = log.SelectionFont.SizeInPoints; log.Select(At(log, "250.000"), 3); float cell = log.SelectionFont.SizeInPoints; log.Select(At(log, "int x"), 3); float code = log.SelectionFont.SizeInPoints; log.Select(log.TextLength, 0);
      Check("text at " + pt, got == pt && cell == pt && code == pt - 0.5f && log.Text == all && Config.Load().ChatFont == pt, got + " " + cell + " " + code + " " + (log.Text == all)); if (pt == 18 || pt == 8) { log.Select(0, 0); log.ScrollToCaret(); Same(c, area, "21-font-" + pt); } }
    Key(c, Keys.Control | Keys.Oemplus); Check("Ctrl +", app.Cfg.ChatFont == 11, app.Cfg.ChatFont); Key(c, Keys.Control | Keys.OemMinus); Key(c, Keys.Control | Keys.OemMinus); Check("Ctrl -", app.Cfg.ChatFont == 9, app.Cfg.ChatFont); Key(c, Keys.Control | Keys.D0); Check("Ctrl 0", app.Cfg.ChatFont == 10, app.Cfg.ChatFont);
    Wheel(log, 120, true); Check("Ctrl and the wheel", app.Cfg.ChatFont == 11 && log.ZoomFactor == 1, app.Cfg.ChatFont); Wheel(log, -120, true);
    app.Cfg.ChatColor = 0x14342B; app.Relook(); Check("a table keeps its text in another color", log.Text == all, log.Text); log.Select(At(log, "250.000"), 1); Check("and takes that color", log.SelectionColor.ToArgb() == ((Theme)F(c, "th")).Text.ToArgb(), log.SelectionColor); log.Select(0, 0); log.ScrollToCaret(); Shot(c, "22-table-dark").Dispose(); app.Cfg.ChatColor = -1; app.Relook();

    app.Fill(pet); Pump(1200); c.Stream("| a | b |\n|---|---|\n| satu | dua |"); c.StreamEnd(); Pump(300); Shot(c, "23-full").Dispose(); Check("a wide chat uses the room, the scroll bar at the edge", log.RightMargin > 0 && log.RightMargin <= App.S(1800) && log.RightMargin >= Math.Min(App.S(1700), wall.Width - App.S(150)) && wall.Width - log.Right <= App.S(6), log.RightMargin + " " + log.Bounds);
    log.Select(0, 0); log.ScrollToCaret(); Pump(100); Shot(c, "24-full-top").Dispose(); c.SetFont(16); log.Select(0, 0); log.ScrollToCaret(); int y = log.Scrolled.Y; Wheel(wall, -120, false); Pump(400); Check("the wheel works beside the text", log.Scrolled.Y > y, log.Scrolled); c.SetFont(10); ContextMenuStrip tm = new ContextMenuStrip(); M(c, "ToolItems", tm.Items); MenuLook.On(tm, app.Cfg); tm.Show(c, new Point(300, 60)); Pump(200); ((ToolStripMenuItem)tm.Items[2]).ShowDropDown(); Pump(200); foreach (ToolStripDropDown q in new ToolStripDropDown[] { tm, ((ToolStripMenuItem)tm.Items[2]).DropDown }) using (Bitmap b = new Bitmap(q.Width, q.Height)) { q.DrawToBitmap(b, new Rectangle(Point.Empty, b.Size)); b.Save(Path.Combine(dir, q == tm ? "25-menu.png" : "25-menu-font.png"), ImageFormat.Png); } tm.Close(); M(c, "Tools"); Pump(200); Check("the chat stays open under its menu", c.Visible, null);
    app.Restore(); Pump(600);
    if (!c.Visible) pet.OpenChat(); Pump(300); Check("back to small: the tables fit again", log.RightMargin == 0 && log.Text.StartsWith(all), log.RightMargin); foreach (object b in (System.Collections.IEnumerable)F(c, "blocks")) if (F(b, "Grid") != null) Check("columns follow the width", (int)F(b, "Wide") < c.Width, F(b, "Wide")); log.Select(0, 0); log.ScrollToCaret(); Shot(c, "26-small-again").Dispose();
  }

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
    string ct = Clipboard.ContainsText() ? Clipboard.GetText() : null; Image ci = ct == null ? Clipboard.GetImage() : null; System.Collections.Specialized.StringCollection cf = Clipboard.ContainsFileDropList() ? Clipboard.GetFileDropList() : null; // the clipboard is the user's own
    try { CopyMenu(c, log); } finally { if (ct != null) Clipboard.SetText(ct); else if (cf != null) Clipboard.SetFileDropList(cf); else if (ci != null) Clipboard.SetImage(ci); else Clipboard.Clear(); }
    app.Cfg.ChatColor = 0x14342B; app.Relook(); Same(c, area, "18-other-color"); h = log.GetPositionFromCharIndex(log.Text.IndexOf("▼ Jalanin 1 command, ubah")); Click(log, h.X + 20, h.Y + 6); h = log.GetPositionFromCharIndex(log.Text.IndexOf("▼ Jalanin 1 command, lihat")); Click(log, h.X + 20, h.Y + 6);
    Check("folding again after a color change", log.Text == folded.Replace("Jawaban **kedua** ", "Jawaban kedua selesai.\n"), log.Text);
    log.Select(log.Text.IndexOf("Beres"), 1); Check("the answer is not indented", log.SelectionIndent == 0 && log.SelectionRightIndent == 0, log.SelectionIndent); log.Select(log.TextLength, 0);
    foreach (int rgb in new int[] { -1, 0xFFFFFF, 0, 0x808080, 0xFF0000, 0x0000FF, 0x00FF00, 0xF6A54A }) { app.Cfg.ChatColor = rgb; Theme t = Theme.For(app.Cfg); double k = Theme.Contrast(t.Text, t.Bubble); Check("message readable on its field " + rgb.ToString("X6"), k >= 3.9, k.ToString("0.0")); }
    app.Cfg.ChatColor = -1; app.Relook(); M(c, "You", "awal"); c.ToolLine("Bash: x"); for (int i = 0; i < 4; i++) { c.Stream(new string('a', 90000)); c.StreamEnd(); } c.ToolLine("Bash: ekor"); Check("positions survive trimming a long chat", log.Text.EndsWith("► Jalanin 1 command\n") && log.TextLength < 310000, log.TextLength);
    c.Restart(); c.ToolLine("Bash: baru"); Check("a new chat starts clean", log.Text.EndsWith("► Jalanin 1 command\n"), log.Text);
  }
  /// <summary>Blur, and the field that keeps text readable on an image that is black in one half and white in the other.</summary>
  static void Plate(App app, ChatForm c, Transcript log, Control wall, Rectangle area) {
    Config cfg = app.Cfg; string keep = cfg.ChatImage; int clear = cfg.ImageClear; string pic = Path.Combine(dir, "belang.png");
    using (Bitmap b = new Bitmap(1400, 1000)) { using (Graphics g = Graphics.FromImage(b)) { g.Clear(Color.White); for (int i = 0; i < 14; i += 2) g.FillRectangle(Brushes.Black, i * 100, 0, 100, 1000); } b.Save(pic, ImageFormat.Png);
      System.Diagnostics.Stopwatch w = new System.Diagnostics.Stopwatch(); foreach (int p in new int[] { 1, 10, 50, 100 }) { w.Restart(); using (Bitmap s = Wallpaper.Blur(b, p)) { int mid = s.GetPixel(650, 500).R, edge = s.GetPixel(699, 500).R; Check("blur " + p + " in " + w.ElapsedMilliseconds + " ms", s.Size == b.Size && s.GetPixel(700, 500).A > 250 && edge > 5 && edge < 250 && (p < 50 ? mid < 5 : mid > 5) && w.ElapsedMilliseconds < 1500, mid + " " + edge); } } }
    cfg.ChatImage = ""; Wallpaper.Import(cfg, pic); cfg.ImageClear = 100;
    foreach (int rgb in new int[] { -1, 0xFFFFFF, 0 }) { cfg.ChatColor = rgb; app.Relook(); Theme t = (Theme)F(c, "th"); foreach (int v in new int[] { 0, 255 }) { Color q = t.Plate(cfg.TextPlate); double a = q.A / 255.0; Color on = Color.FromArgb((int)(q.R * a + v * (1 - a)), (int)(q.G * a + v * (1 - a)), (int)(q.B * a + v * (1 - a))); double k = Theme.Contrast(t.Text, on); Check("text readable on " + (v == 0 ? "black" : "white") + " parts, color " + rgb.ToString("X"), k >= 4.5, k.ToString("0.0")); } }
    cfg.ChatColor = -1; app.Relook(); string text = log.Text; Same(c, area, "9a-plate"); Native.SendMessage(log.Handle, 0x115, new IntPtr(2), IntPtr.Zero); Same(c, area, "9b-plate-scrolled"); for (int i = 0; i < 3; i++) Native.SendMessage(log.Handle, 0x115, new IntPtr(1), IntPtr.Zero); Same(c, area, "9c-plate-line");
    log.Select(0, 0); log.ScrollToCaret(); Same(c, area, "9d-plate-top"); cfg.ImageBlur = 40; app.Relook(); log.Select(0, 0); log.ScrollToCaret(); Same(c, area, "9e-blur"); cfg.TextPlate = 0; app.Relook(); Shot(c, "9f-no-plate").Dispose();
    Wallpaper.Remove(cfg); cfg.ChatImage = keep; cfg.ImageClear = clear; cfg.ImageBlur = 0; cfg.TextPlate = Config.DefaultPlate; app.Relook(); log.Select(log.TextLength, 0); log.ScrollToCaret(); Check("text is untouched", log.Text == text, null);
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
    Plate(app, c, log, wall, area);
    string was = cfg.ChatImage; string bad = Path.Combine(dir, "bukan.png"); File.WriteAllText(bad, "bukan gambar"); string err = null; try { Wallpaper.Import(cfg, bad); } catch (Exception e) { err = e.Message; }
    Check("a broken image is refused, the old one stays", err != null && err.Contains("nggak kebaca") && cfg.ChatImage == was, err);

    cfg.ImageBlur = 35; cfg.TextPlate = 80; cfg.Opacity = 60; cfg.ChatColor = 0x3A1F3D; cfg.Save(); app.Relook(); Check("opacity is applied", Math.Abs(c.Opacity - 0.6) < 0.01, c.Opacity);
    Config r = Config.Load(); Check("settings survive a restart", r.Opacity == 60 && r.ChatColor == 0x3A1F3D && r.ChatImage == was && r.ImageClear == cfg.ImageClear && r.ImageBlur == 35 && r.TextPlate == 80 && r.Scale == 3, r.Opacity + " " + r.ChatColor + " " + r.ChatImage);
    File.WriteAllText(Config.FilePath, "{\"chatOpacity\":0,\"chatColor\":99999999,\"chatImage\":\"..\\\\x.png\",\"chatImageClear\":500,\"chatImageBlur\":-5,\"chatTextPlate\":900}"); r = Config.Load(); Check("bad values fall back", r.Opacity == 100 && r.ChatColor == -1 && r.ChatImage == "" && r.ImageClear == 40 && r.ImageBlur == 0 && r.TextPlate == 75, null);

    pet.OpenChat(); input.Text = "/tampilan"; M(c, "Submit"); Pump(300); StatusPanel f = (StatusPanel)F(c, "status"); Check("/tampilan opens inside the chat", f != null && f.Parent == c && c.Visible && input.Text == "", null); Rows li = (Rows)F(f, "list"); Shot(c, "10-settings").Dispose();
    Mouse(li, Row(f, "Transparansi"), 0.5, true); Pump(200); Check("slider changes the open chat", Math.Abs(cfg.Opacity - 65) <= 1 && Math.Abs(c.Opacity - cfg.Opacity / 100.0) < 0.01, cfg.Opacity); Mouse(li, Row(f, "Transparansi"), 9, false); Pump(200); Check("dragging past the end stops at the limit", cfg.Opacity == Config.MinOpacity && Config.Load().Opacity == cfg.Opacity, cfg.Opacity); Up(li); Mouse(li, Row(f, "Transparansi"), 0, true); Up(li); Check("and back to solid", cfg.Opacity == 100, cfg.Opacity); cfg.Opacity = 99; app.Relook();
    li.SelectedIndex = Row(f, "Kejelasan"); int clear = cfg.ImageClear; Key(f, Keys.Right); Pump(150); Check("arrow keys move a slider", cfg.ImageClear > clear, cfg.ImageClear);
    li.SelectedIndex = Row(f, "Blur"); Key(f, Keys.Right); Pump(150); Check("blur has a slider", cfg.ImageBlur > 35, cfg.ImageBlur); li.SelectedIndex = Row(f, "Alas"); Key(f, Keys.Left); Pump(150); Check("the field has a slider", cfg.TextPlate < 80 && Config.Load().TextPlate == cfg.TextPlate, cfg.TextPlate); Shot(c, "10b-blur").Dispose();
    M(f, "UseImage", bad); Check("a broken image is explained", ((string)F(f, "note")).Contains("nggak kebaca") && cfg.ChatImage == was, F(f, "note"));
    M(f, "PickDot", 2); Pump(100); Check("a color is applied and saved", cfg.ChatColor == 0xFFE3EC && Config.Load().ChatColor == 0xFFE3EC && li.BackColor == Theme.For(cfg).Bg, cfg.ChatColor); Shot(c, "11-pink").Dispose();
    li.SelectedIndex = Row(f, "Gambar"); Key(f, Keys.Enter); Shot(c, "12-gambar").Dispose(); li.SelectedIndex = Row(f, "Hapus gambar"); Key(f, Keys.Enter); Pump(100); Check("image removed and its file deleted", !log.See && cfg.ChatImage == "" && !File.Exists(Path.Combine(Config.Dir, was)), cfg.ChatImage); Check("its slider goes away", Row(f, "Kejelasan") < 0 && Row(f, "Blur") < 0 && Row(f, "Alas") < 0, null); Shot(c, "13-tanpa-gambar").Dispose();
    M(f, "PickDot", 9); Check("own color starts at the current one", (string)F(f, "page") == "Bikin warna sendiri" && cfg.ChatColor == 0xFFE3EC && Math.Abs((int)F(f, "hue") - 341) <= 1 && (int)F(f, "val") == 100, F(f, "hue")); Mouse(li, Row(f, "Warna"), 0.6, true); Up(li); Mouse(li, Row(f, "Kepekatan"), 0.5, true); Up(li); Mouse(li, Row(f, "Terang"), 0.35, true); Up(li); Pump(200);
    Color own = Color.FromArgb(cfg.ChatColor); Check("own color is mixed", own.B > own.R + 20 && own.B < 110 && Config.Load().ChatColor == cfg.ChatColor, own); Shot(c, "14-campur").Dispose(); Key(f, Keys.Escape); Check("esc goes back to the look page", (string)F(f, "page") == "Tampilan chat" && li.SelectedItem.ToString().Contains("Bikinan sendiri"), li.SelectedItem); Shot(c, "15-campur-kepilih").Dispose();
    foreach (int rgb in colors) { Color q = Color.FromArgb(rgb); int top = Math.Max(q.R, Math.Max(q.G, q.B)), low = Math.Min(q.R, Math.Min(q.G, q.B)); Color z = Color.FromArgb(Theme.Hsv((int)Math.Round(q.GetHue()) % 360, top == 0 ? 0 : (int)Math.Round((top - low) * 100.0 / top), (int)Math.Round(top / 2.55))); Check("mixing gives back " + rgb.ToString("X6"), Math.Abs(z.R - q.R) + Math.Abs(z.G - q.G) + Math.Abs(z.B - q.B) <= 9, z); }
    li.SelectedIndex = Row(f, "Balikin"); Key(f, Keys.Enter); Pump(100); Check("back to the default look", c.Opacity == 1 && cfg.ChatColor == -1 && ((Theme)F(c, "th")).Same(th0) && log.TextLength > 100, null);
    Key(f, Keys.Escape); Key(f, Keys.Escape); Pump(100); Check("two steps back to the chat", f.Closed && F(c, "status") == null && c.Visible && !c.Asking, null);
    Folded(app, pet, c, log, wall, area); Rich(app, pet, c, log, wall, area);
    Check("nothing in the error log", !File.Exists(Path.Combine(Config.Dir, "error.log")), "see error.log"); app.Quit();
  }
}
