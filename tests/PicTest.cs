// Images for the AI. Run through jalan.sh: "PicTest all" (nothing is sent) or "PicTest ai" (one short question to Claude Haiku). The clipboard is shared with the user, so it is never touched: data is handed over directly.
using System; using System.Collections.Generic; using System.Drawing; using System.Drawing.Imaging; using System.IO; using System.Reflection; using System.Runtime.InteropServices; using System.Threading; using System.Windows.Forms; using Meong;
static class PicTest {
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern IntPtr GetProp(IntPtr h, string n);
  static int fails; static string dir;
  static void Check(string n, bool ok, object x) { if (!ok) fails++; Console.WriteLine((ok ? "PASS " : "FAIL ") + n + (ok ? "" : " -> " + x)); }
  static object F(object o, string n) { return o.GetType().GetField(n, BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Public).GetValue(o); }
  static object M(object o, string n, params object[] a) { return o.GetType().GetMethod(n, BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Public).Invoke(o, a); }
  static void Say(ChatForm c, string s) { ((TextBox)F(c, "input")).Text = s; M(c, "Submit"); }
  static void Shot(ChatForm c, string n) { Application.DoEvents(); using (Bitmap b = new Bitmap(c.Width, c.Height)) { c.DrawToBitmap(b, new Rectangle(0, 0, c.Width, c.Height)); b.Save(Path.Combine(dir, n + ".png")); } }
  static Bitmap Draw(int w, int h, string text) { Bitmap b = new Bitmap(w, h); using (Graphics g = Graphics.FromImage(b)) using (Font f = new Font("Arial", h / 4f)) { g.Clear(Color.SeaGreen); g.DrawString(text, f, Brushes.White, w / 10f, h / 4f); } return b; }
  static string Make(string n, int w, int h, ImageFormat k) { string p = Path.Combine(dir, n); using (Bitmap b = Draw(w, h, "KIWI 48")) b.Save(p, k); return p; }
  static DataObject Files(params string[] f) { DataObject d = new DataObject(); d.SetData(DataFormats.FileDrop, f); return d; }
  static Size Real(Pic p) { using (MemoryStream m = new MemoryStream(p.Data)) using (Image i = Image.FromStream(m)) return i.Size; }
  static int Main(string[] a) { if (a.Length < 3) return LifeTest.Relaunch(a); dir = a[0]; StreamWriter o = new StreamWriter(Path.Combine(dir, "log.txt")); o.AutoFlush = true; Console.SetOut(o);
    Thread t = new Thread(delegate() { try { if (Environment.GetEnvironmentVariable("MEONG_DIR") == null) throw new Exception("MEONG_DIR is not set"); if (a[1] == "ai") Ai(); else Run(); Check("nothing in the error log", !File.Exists(Path.Combine(Config.Dir, "error.log")), "see error.log"); } catch (Exception e) { fails++; Console.WriteLine(e); } });
    t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join(); Console.WriteLine(fails == 0 ? "ALL PASS" : fails + " FAILED"); Environment.Exit(fails); return 0; }

  static void Run() {
    string png = Make("a.png", 500, 200, ImageFormat.Png), big = Make("foto.jpg", 4000, 1000, ImageFormat.Jpeg), txt = Path.Combine(dir, "catatan.txt"), bad = Path.Combine(dir, "rusak.webp"); File.WriteAllText(txt, "x"); File.WriteAllText(bad, "bukan gambar");
    using (Pic p = Pic.Open(big)) Check("a big photo is scaled down and stays JPEG", Real(p) == new Size(2000, 500) && p.Media == "image/jpeg" && p.Name == "foto.jpg", Real(p)); using (Pic p = Pic.Open(png)) Check("a small one keeps its size", Real(p) == new Size(500, 200) && p.Media == "image/png", Real(p));
    using (Bitmap n = new Bitmap(1500, 1500, PixelFormat.Format24bppRgb)) { BitmapData l = n.LockBits(new Rectangle(0, 0, 1500, 1500), ImageLockMode.WriteOnly, n.PixelFormat); byte[] r = new byte[l.Stride * 1500]; new Random(1).NextBytes(r); Marshal.Copy(r, 0, l.Scan0, r.Length); n.UnlockBits(l); using (Pic p = new Pic(n, "x", false)) Check("a heavy one fits the limit of the AI", p.Jpeg && p.Data.Length < 3700000, p.Data.Length); }
    using (Bitmap s = new Bitmap(40, 20)) { PropertyItem it = (PropertyItem)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(PropertyItem)); it.Id = 0x112; it.Type = 3; it.Len = 2; it.Value = new byte[] { 6, 0 }; s.SetPropertyItem(it); string f = Path.Combine(dir, "miring.jpg"); s.Save(f, ImageFormat.Jpeg);
      using (Pic p = Pic.Open(f)) using (MemoryStream m = new MemoryStream(p.Data)) using (Image i = Image.FromStream(m)) Check("a sideways photo is turned, hidden data is gone", i.Size == new Size(20, 40) && Array.IndexOf(i.PropertyIdList, 0x112) < 0, i.Size); }

    CatCfg k = new CatCfg(); k.Folder = dir; List<string> two = new List<string>(new string[] { "1.png", "2.png" });
    k.Ai = "codex"; string x = string.Join("|", Session.BuildArgs(k, null, two).ToArray()); Check("codex, new chat", x.StartsWith("exec|--image|1.png|--image|2.png|--json|") && x.EndsWith("|-"), x);
    x = string.Join("|", Session.BuildArgs(k, "ID", two).ToArray()); Check("codex, running chat", x.EndsWith("|resume|--image|1.png|--image|2.png|--json|ID|-"), x); x = string.Join("|", Session.BuildArgs(k, "ID", new List<string>()).ToArray()); Check("codex without images is as before", x == string.Join("|", Session.BuildArgs(k, "ID").ToArray()), x);
    k.Ai = "opencode"; x = string.Join("|", Session.BuildArgs(k, null, two).ToArray()); Check("opencode", x.EndsWith("|--file|1.png|--file|2.png"), x);
    Check("claude without images is as before", Json.Write(Session.Message("hai", null)) == "{\"type\":\"user\",\"message\":{\"role\":\"user\",\"content\":\"hai\"}}", null);
    using (Pic p = Pic.Open(png)) { x = Json.Write(Session.Message("hai", new Pic[] { p })); Check("claude gets it inside the message", x.Contains("[{\"type\":\"image\",\"source\":{\"type\":\"base64\",\"media_type\":\"image/png\",\"data\":\"iVBOR") && x.EndsWith("{\"type\":\"text\",\"text\":\"hai\"}]}}"), x.Substring(0, 150));
      List<string> f = Pic.ToFiles(new Pic[] { p }); Check("files for the other CLIs", f.Count == 1 && File.Exists(f[0]) && f[0].EndsWith(".png"), null); Pic.Drop(f[0]); Check("and gone again", !File.Exists(f[0]), null); }

    Config cfg = Config.Load(); cfg.Cats[0].Folder = dir; App app = new App(cfg); PetForm pet = app.Pets[0]; pet.OpenChat(); ChatForm c = pet.Chat; Shots s2 = (Shots)F(c, "shots"); TextBox input = (TextBox)F(c, "input"); RichTextBox log = (RichTextBox)F(c, "log"); Application.DoEvents();
    Check("the row is hidden at first", !s2.Visible, null); Check("chat and cat accept drops", GetProp(c.Handle, "OleDropTargetInterface") != IntPtr.Zero && GetProp(pet.Handle, "OleDropTargetInterface") != IntPtr.Zero, null); Check("the conversation doesn't refuse them", GetProp(log.Handle, "OleDropTargetInterface") == IntPtr.Zero, null);
    DragEventArgs e = new DragEventArgs(Files(png), 0, 0, 0, DragDropEffects.All, DragDropEffects.None); M(c, "OnDragEnter", e); Check("the pointer shows it can be dropped", e.Effect == DragDropEffects.Copy, e.Effect); e = new DragEventArgs(new DataObject("teks"), 0, 0, 0, DragDropEffects.All, DragDropEffects.None); M(c, "OnDragEnter", e); Check("text is not taken", e.Effect == DragDropEffects.None, e.Effect);
    M(c, "OnDragDrop", new DragEventArgs(Files(png, big), 0, 0, 0, DragDropEffects.All, DragDropEffects.Copy)); Check("two files dropped on the chat", s2.Pics.Count == 2 && s2.Visible, s2.Pics.Count); Shot(c, "1-dua");
    c.Hide(); M(pet, "OnDragDrop", new DragEventArgs(Files(png), 0, 0, 0, DragDropEffects.All, DragDropEffects.Copy)); Check("dropped on the cat: chat opens with it", c.Visible && s2.Pics.Count == 3, s2.Pics.Count);
    using (Bitmap b = Draw(1920, 1080, "LAYAR")) { DataObject d = new DataObject(); d.SetData(DataFormats.Bitmap, b); Check("a screenshot is pasted", c.Give(d, true) && s2.Pics.Count == 4 && Real(s2.Pics[3]) == new Size(1920, 1080), s2.Pics.Count); d.SetData(DataFormats.UnicodeText, "sel"); Check("copied text with a picture stays text", !c.Give(d, true) && s2.Pics.Count == 4, null); }
    Check("plain text is left to the box", !c.Give(new DataObject("teks"), true), null);
    foreach (bool en in new bool[] { true, false }) { L.En = en; pet.Words(); Shot(c, en ? "2-empat-en" : "2-empat"); }
    Rectangle q = s2.Cross(1); M(s2, "OnMouseClick", new MouseEventArgs(MouseButtons.Left, 1, q.X + q.Width / 2, q.Y + q.Height / 2, 0)); Check("the cross removes that one", s2.Pics.Count == 3 && s2.Pics[1].Name == "a.png", null); q = s2.Box(0); M(s2, "OnMouseClick", new MouseEventArgs(MouseButtons.Left, 1, q.X + 5, q.Bottom - 5, 0)); Check("a click on the image doesn't", s2.Pics.Count == 3, null);
    c.Give(Files(png, png, png, png, png), false); Check("at most six, said once", s2.Pics.Count == 6 && log.Text.Split(new string[] { "Maksimal 6" }, StringSplitOptions.None).Length == 2, s2.Pics.Count); Shot(c, "3-penuh");
    while (s2.Pics.Count > 0) { q = s2.Cross(0); M(s2, "OnMouseClick", new MouseEventArgs(MouseButtons.Left, 1, q.X + 8, q.Y + 8, 0)); } Check("empty again, row gone", !s2.Visible, null);
    c.Give(Files(bad), false); Check("an unreadable image is explained", s2.Pics.Count == 0 && log.Text.Contains("rusak.webp: gambar ini nggak kebaca"), log.Text); input.Text = "baca"; input.SelectionStart = 4; c.Give(Files(txt), false); Check("another file is named in the message", input.Text == "baca \"" + txt + "\" ", input.Text);
    List<Meong.Command> cmds = (List<Meong.Command>)M(c, "Commands"); foreach (string n in new string[] { "gambar", "image", "foto" }) Check("/" + n, Slash.Find(cmds, n) != null && Slash.Find(cmds, n).Run != null, null);
    CustomCli cc = new CustomCli(); Check("a CLI the user added gets no images", !Session.Sees("custom:x") && Session.Sees("claude"), null); c.Give(Files(png), false); pet.Cfg.Ai = "custom:x"; Say(c, "hai"); Check("switched after adding: nothing is sent, nothing is lost", !pet.S.Busy && s2.Pics.Count == 1 && input.Text == "hai" && log.Text.Contains("nggak bisa terima gambar"), log.Text); pet.Cfg.Ai = "claude";
    Shot(c, "4-akhir"); app.Quit();
  }

  static void Ai() {
    string png = Make("a.png", 500, 200, ImageFormat.Png); Config cfg = Config.Load(); cfg.Cats[0].Folder = dir; cfg.Cats[0].Model = "haiku"; cfg.Cats[0].Mode = "chat"; App app = new App(cfg); PetForm pet = app.Pets[0]; pet.OpenChat(); ChatForm c = pet.Chat; RichTextBox log = (RichTextBox)F(c, "log"); Shots s = (Shots)F(c, "shots");
    c.Give(Files(png), false); Say(c, "Tulis teks yang ada di gambar, itu aja."); Check("sent, row empty", pet.S.Busy && !s.Visible && log.Text.Contains("[gambar: a.png]"), log.Text); Wait(pet); Check("the AI reads the image without any tools", log.Text.Contains("KIWI 48"), log.Text);
    c.Give(Files(png), false); int at = log.TextLength; Say(c, ""); Check("an image alone can be sent", pet.S.Busy, null); Wait(pet); Check("and is answered", log.Text.Substring(at).Trim().Length > 25 && !log.Text.Contains("CLI berhenti"), log.Text.Substring(at)); Shot(c, "ai");
    string file = File.ReadAllText(Path.Combine(Config.Dir, "chats", c.Log.Key + ".jsonl")); Check("the history names it, without the image itself", file.Contains("[gambar: a.png]") && file.Length < 20000, file.Length); app.Quit();
  }
  static void Wait(PetForm p) { DateTime e = DateTime.UtcNow.AddSeconds(45); while (p.S.Busy && DateTime.UtcNow < e) { Application.DoEvents(); Thread.Sleep(10); } }
}
