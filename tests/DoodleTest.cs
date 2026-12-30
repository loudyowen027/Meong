// Ready-made patterns behind the chat. Runs on its own hidden desktop, see tests/jalan.sh. Usage: <output folder> doodle (the name of its desktop; suites on the same one take each other's focus)
using System; using System.Collections.Generic; using System.Drawing; using System.Drawing.Imaging; using System.IO; using System.Reflection; using System.Windows.Forms; using Meong;
static class DoodleTest {
  [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetWindowDC(IntPtr h);
  [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr d, int x, int y, int w, int h, IntPtr s, int sx, int sy, int op);
  static int fails; static string dir;
  static void Check(string n, bool ok, object x) { if (!ok) fails++; Console.WriteLine((ok ? "PASS " : "FAIL ") + n + (ok ? "" : " -> " + x)); }
  static object F(object o, string n) { return o.GetType().GetField(n, BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public).GetValue(o); }
  static object M(object o, string n, params object[] a) { return o.GetType().GetMethod(n, BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public).Invoke(o, a); }
  static void Pump(int ms) { DateTime e = DateTime.UtcNow.AddMilliseconds(ms); while (DateTime.UtcNow < e) { Application.DoEvents(); System.Threading.Thread.Sleep(10); } }
  static void Shot(Form f, string n) { Pump(150); using (Bitmap b = new Bitmap(f.Width, f.Height)) { using (Graphics g = Graphics.FromImage(b)) { IntPtr dc = g.GetHdc(); BitBlt(dc, 0, 0, b.Width, b.Height, GetWindowDC(f.Handle), 0, 0, 0xCC0020); g.ReleaseHdc(dc); } b.Save(Path.Combine(dir, n + ".png"), ImageFormat.Png); } }
  static void Key(Control f, Keys k) { M(f, "ProcessCmdKey", new Message(), k); }
  static int Row(StatusPanel f, string left) { return ((List<Line>)F(f, "lines")).FindIndex(delegate(Line l) { return l.Can && l.Left.StartsWith(left); }); }
  static void Tap(ListBox li, int row, int n) { Rectangle r = StatusPanel.Tile(li.GetItemRectangle(row), n); IntPtr at = new IntPtr((r.Y + r.Height / 2) << 16 | (r.X + r.Width / 2)); Native.SendMessage(li.Handle, 0x201, new IntPtr(1), at); Native.SendMessage(li.Handle, 0x202, IntPtr.Zero, at); Pump(100); }
  static int Main(string[] a) { if (a.Length < 3) return LifeTest.Relaunch(a); dir = a[0]; StreamWriter o = new StreamWriter(Path.Combine(dir, "log.txt")); o.AutoFlush = true; Console.SetOut(o); System.Threading.Thread t = new System.Threading.Thread(delegate() { try { Run(); } catch (Exception e) { fails++; Console.WriteLine(e); } }); t.SetApartmentState(System.Threading.ApartmentState.STA); t.Start(); t.Join(); Console.WriteLine(fails == 0 ? "ALL PASS" : fails + " FAILED"); Environment.Exit(fails); return 0; }
  static void Run() {
    Check("config is a sandbox", Environment.GetEnvironmentVariable("MEONG_DIR") != null, Config.Dir);
    Config cfg = new Config(); CatCfg k = new CatCfg(); k.Folder = dir; cfg.Cats.Add(k);
    foreach (string id in Doodle.Ids) foreach (int rgb in new int[] { 0xFFFBF5, 0x211D20, 0xFF0000, 0x808080 }) {
      Color u = Color.FromArgb(255, Color.FromArgb(rgb)); int drawn = 0, all = 0; double low = 99; cfg.ChatColor = rgb; cfg.ChatDoodle = id; Theme t = Theme.For(cfg);
      using (Bitmap b = Doodle.Draw(id, new Size(700, 500), u, 100)) { if (rgb == 0xFFFBF5 || rgb == 0x211D20) using (Bitmap q = Doodle.Draw(id, new Size(700, 500), u, 40)) q.Save(Path.Combine(dir, "p-" + id + (rgb == 0x211D20 ? "-dark" : "") + ".png"), ImageFormat.Png);
        for (int y = 0; y < 500; y += 2) for (int x = 0; x < 700; x += 2) { Color p = b.GetPixel(x, y); all++; if (p.ToArgb() != u.ToArgb()) drawn++; low = Math.Min(low, Theme.Contrast(t.Text, p)); } }
      double part = drawn * 100.0 / all; Check(id + " on " + rgb.ToString("X6") + " is drawn and quiet", part > 4 && part < 45, part); double plain = Theme.Contrast(t.Text, t.Bg); Check(id + " on " + rgb.ToString("X6") + ": text stays readable on the lines", low >= Math.Min(3, plain * 0.5), low + " of " + plain); }
    // seams: the row and column over the edge of a piece are as alike as any other two next to each other
    foreach (string id in Doodle.Ids) { Bitmap t = Doodle.Tile(id, Color.White, 100); int w = t.Width; double edge = 0, mid = 0; for (int i = 0; i < w; i++) { edge += Math.Abs(t.GetPixel(w - 1, i).A - t.GetPixel(0, i).A) + Math.Abs(t.GetPixel(i, w - 1).A - t.GetPixel(i, 0).A); for (int j = 1; j < w; j += 10) mid += (Math.Abs(t.GetPixel(j - 1, i).A - t.GetPixel(j, i).A) + Math.Abs(t.GetPixel(i, j - 1).A - t.GetPixel(i, j).A)) / Math.Ceiling((w - 1) / 10.0); } Check(id + " has no seam", edge < mid * 2.5, edge + " / " + mid); }
    cfg.ChatColor = -1; cfg.ChatDoodle = ""; cfg.Opacity = 99; App app = new App(cfg); PetForm pet = app.Pets[0]; pet.OpenChat(); ChatForm c = pet.Chat; Transcript log = (Transcript)F(c, "log");
    ChatLog l = new ChatLog(); l.Add("u", "Halo, besok ada acara apa?"); l.Add("a", "Besok **dua** hal:\n- rapat jam 9\n- makan siang bareng"); l.Id = "x"; c.Reopen(l); Pump(200); Theme plain0 = (Theme)F(c, "th"); string text = log.Text;
    string pic = Path.Combine(dir, "foto.png"); using (Bitmap b = new Bitmap(300, 200)) { using (Graphics g = Graphics.FromImage(b)) g.Clear(Color.SeaGreen); b.Save(pic, ImageFormat.Png); }
    TextBox input = (TextBox)F(c, "input"); input.Text = "/tampilan"; M(c, "Submit"); Pump(300); StatusPanel f = (StatusPanel)F(c, "status"); ListBox li = (ListBox)F(f, "list");
    Check("no doodle, no sliders", Row(f, "Kejelasan") < 0 && Row(f, "Alas") < 0, null); li.SelectedIndex = Row(f, "Gambar"); Key(f, Keys.Enter); Pump(100); Check("the page with the doodles opens", Row(f, "Doodle") > 0 && Row(f, "Pilih gambar") > 0 && Row(f, "Hapus") < 0, null);
    Tap(li, Row(f, "Doodle"), 1); Check("a click picks the cats", cfg.ChatDoodle == "cats" && Config.Load().ChatDoodle == "cats" && log.See, cfg.ChatDoodle);
    Check("colors stay those of Windows", ((Theme)F(c, "th")).Same(plain0), null); Check("visibility is right there", Row(f, "Kejelasan") > 0, null); Shot(c, "1-setelan"); Key(f, Keys.Escape); Pump(100); Check("look page: visibility and field, no blur", li.SelectedIndex == Row(f, "Gambar") && Row(f, "Kejelasan") > 0 && Row(f, "Alas") > 0 && Row(f, "Blur") < 0, null); Shot(c, "1b-tampilan"); Key(f, Keys.Enter); Pump(100);
    li.SelectedIndex = Row(f, "Doodle"); Key(f, Keys.Right); Pump(100); Check("the arrow key picks the next", cfg.ChatDoodle == "paws" && li.SelectedIndex == Row(f, "Doodle"), cfg.ChatDoodle); for (int i = 0; i < 9; i++) Key(f, Keys.Right); Check("and stops at the last", cfg.ChatDoodle == "snacks", cfg.ChatDoodle); for (int i = 0; i < 9; i++) Key(f, Keys.Left); Check("back to none", cfg.ChatDoodle == "" && !log.See, cfg.ChatDoodle);
    M(f, "UseImage", pic); string own = cfg.ChatImage; Tap(li, Row(f, "Doodle"), 2); Check("the user's image is kept under a doodle", cfg.ChatDoodle == "paws" && cfg.ChatImage == own && File.Exists(Path.Combine(Config.Dir, own)) && Wallpaper.Get(cfg) == Doodle.Tile("paws", Theme.Base(cfg), cfg.ImageClear), null);
    Tap(li, Row(f, "Doodle"), 0); Check("without the doodle the image is back", cfg.ChatDoodle == "" && Wallpaper.Get(cfg) != null && log.See, null);
    Tap(li, Row(f, "Doodle"), 2); M(f, "UseImage", pic); Check("a new image replaces the doodle", cfg.ChatDoodle == "" && cfg.ChatImage != "" && cfg.ChatImage != own, cfg.ChatDoodle);
    li.SelectedIndex = Row(f, "Doodle"); Key(f, Keys.Right); int hi = 0; for (int i = 0; i < li.Items.Count; i++) hi += li.GetItemHeight(i); Check("everything fits without scrolling", hi <= li.ClientSize.Height && Row(f, "Hapus") > 0, hi + " > " + li.ClientSize.Height); Shot(c, "1c-semua"); Key(f, Keys.Escape); Pump(100); li.SelectedIndex = Row(f, "Balikin"); Key(f, Keys.Enter); Pump(100); Check("reset takes it all away", cfg.ChatDoodle == "" && cfg.ChatImage == "" && !log.See, cfg.ChatDoodle);
    File.WriteAllText(Config.FilePath, "{\"chatDoodle\":\"..\\\\x\"}"); Check("an unknown doodle is ignored", Config.Load().ChatDoodle == "", null);
    Key(f, Keys.Escape); Key(f, Keys.Escape); Pump(100); cfg.Opacity = 99;
    foreach (string id in Doodle.Ids) { cfg.ChatDoodle = id; cfg.ChatColor = id == "space" ? 0x1B1F2A : id == "garden" ? 0xE2F5E4 : -1; app.Relook(); Shot(c, "2-" + id); }
    Check("text is untouched", log.Text == text, log.Text); L.En = true; cfg.ChatDoodle = "paws"; Check("English names", Doodle.Name("paws") == "Paw prints" && Doodle.Name("") == "none", null); L.En = false;
    Check("nothing in the error log", !File.Exists(Path.Combine(Config.Dir, "error.log")), "see error.log"); app.Quit();
  }
}
