// Updates from GitHub. Run through jalan.sh: "UpdateTest all" (made-up releases, nothing leaves the PC) | "UpdateTest real" (downloads the latest release into the test folder).
using System; using System.Collections.Generic; using System.IO; using System.Reflection; using System.Security.Cryptography; using System.Text; using System.Threading; using System.Windows.Forms; using Meong;
static class UpdateTest {
  static int fails, ready;
  static void Check(string n, bool ok, object x) { if (!ok) fails++; Console.WriteLine((ok ? "PASS " : "FAIL ") + n + (ok ? "" : " -> " + x)); }
  static object F(object o, string n) { return o.GetType().GetField(n, BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Public).GetValue(o); }
  static void Pump(int ms, Func<bool> until) { DateTime e = DateTime.UtcNow.AddMilliseconds(ms); while (DateTime.UtcNow < e && (until == null || !until())) { Application.DoEvents(); Thread.Sleep(10); } }
  static int Main(string[] a) { if (a.Length < 3) return LifeTest.Relaunch(a); StreamWriter o = new StreamWriter(Path.Combine(a[0], "log.txt")); o.AutoFlush = true; Console.SetOut(o); Thread t = new Thread(delegate() { try { Run(a[0], a[1] == "real"); } catch (Exception e) { fails++; Console.WriteLine(e); } }); t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join(); Console.WriteLine(fails == 0 ? "ALL PASS" : fails + " FAILED"); Environment.Exit(fails); return 0; }

  static string Sum(byte[] b) { using (SHA256 h = SHA256.Create()) return "sha256:" + BitConverter.ToString(h.ComputeHash(b)).Replace("-", "").ToLowerInvariant(); }
  /// <summary>This exe with another version number of the same length in its properties.</summary>
  static byte[] Versioned(string v) { byte[] b = File.ReadAllBytes(Application.ExecutablePath), f = Encoding.Unicode.GetBytes(Ver.Now + ".0"), t = Encoding.Unicode.GetBytes(v + ".0"); if (f.Length != t.Length) throw new Exception("length"); for (int i = 0; i + f.Length <= b.Length; i++) { int k = 0; while (k < f.Length && b[i + k] == f[k]) k++; if (k == f.Length) Array.Copy(t, 0, b, i, t.Length); } return b; }
  static string Json1(string tag, string url, string sum) { return Json.Write(Json.Obj("tag_name", tag, "assets", new object[] { Json.Obj("name", "Meong-Setup.exe", "browser_download_url", "x"), Json.Obj("name", "Meong.exe", "browser_download_url", url, "digest", sum) })); }
  static void Click() { Updater.Click(SynchronizationContext.Current, delegate { ready++; }); Pump(60000, delegate { return Updater.State != Updater.Is.Checking && Updater.State != Updater.Is.Loading; }); }

  static void Run(string dir, bool real) {
    if (Environment.GetEnvironmentVariable("MEONG_DIR") == null) throw new Exception("MEONG_DIR is not set"); L.En = false; SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
    string exe = Updater.Exe = Path.Combine(dir, "Meong.exe"); File.WriteAllText(exe, "old one");
    if (real) {
      Updater.Mine = new Version(1, 0, 0); Click(); Check("GitHub has a newer version", Updater.State == Updater.Is.Found, Updater.State + Updater.Tell); Console.WriteLine("PASS found " + Updater.Value);
      Click(); Check("downloaded and checked", Updater.State == Updater.Is.Ready && ready == 1, Updater.State + Updater.Tell); Check("in place", Updater.Swap() == null && Sum(File.ReadAllBytes(exe)) == Updater.New.Sum, null);
      Updater.State = Updater.Is.Idle; Updater.Mine = Updater.New.Ver; Click(); Check("then it is the latest", Updater.State == Updater.Is.Latest, Updater.State); return;
    }
    string at = "https://github.com/loudyowen027/Meong/releases/download/v9.9.9/Meong.exe"; byte[] good = Versioned("9.9.9"), file = good; string json = Json1("v" + Ver.Now, at, null); bool off = false; int asked = 0;
    Updater.Source = delegate(string u) { asked++; if (off) throw new System.Net.WebException("off"); return u == at ? file : Encoding.UTF8.GetBytes(json); };
    Click(); Check("same version: the latest", Updater.State == Updater.Is.Latest, Updater.State); json = Json1("v1.0.0", at, null); Click(); Check("older release: no way back", Updater.State == Updater.Is.Latest, Updater.State);
    off = true; Click(); Check("offline", Updater.State == Updater.Is.Failed && Updater.Tell.Contains("GitHub nggak kebuka"), Updater.Tell); off = false;
    json = Json1("v9.9.9", at, null); Click(); Check("without a checksum: refused", Updater.State == Updater.Is.Failed, Updater.State); json = Json1("v9.9.9", "https://example.com/Meong.exe", Sum(good)); Click(); Check("from another place: refused", Updater.State == Updater.Is.Failed, Updater.State); json = "<html>"; Click(); Check("not an answer: refused", Updater.State == Updater.Is.Failed, Updater.State);
    json = Json1("v9.9.9", at, Sum(good)); Click(); Check("found", Updater.State == Updater.Is.Found && Updater.Value == "9.9.9", Updater.State); file = Versioned("9.9.8"); Click(); Check("damaged download: refused, nothing written", Updater.State == Updater.Is.Failed && !File.Exists(exe + ".new"), Updater.State);
    json = Json1("v9.9.9", at, Sum(file)); Click(); Click(); Check("wrong version inside: refused and removed", Updater.State == Updater.Is.Failed && !File.Exists(exe + ".new") && ready == 0, Updater.State);
    Check("the old one is untouched", File.ReadAllText(exe) == "old one", null); try { File.Delete(Path.Combine(Config.Dir, "error.log")); } catch (Exception) { }

    // the same through the settings
    file = good; json = Json1("v9.9.9", at, Sum(good)); Updater.State = Updater.Is.Idle; Config cfg = new Config(); CatCfg k = new CatCfg(); k.Folder = dir; cfg.Cats.Add(k); App app = new App(cfg); PetForm p = app.Pets[0]; app.OpenSettings(p); Pump(300, null); StatusPanel f = (StatusPanel)F(p.Chat, "status"); asked = 0;
    f.Open("Aplikasi Meong", null, null); Pump(1500, null); Check("nothing is asked before a click", asked == 0, asked); Func<string, Line> row = delegate(string s) { return ((List<Line>)F(f, "lines")).Find(delegate(Line l) { return l.Left == s; }); };
    row("Cek update").Run(null); Pump(5000, delegate { return row("Update Meong") != null; }); Line u1 = row("Update Meong"); Check("the row offers it by itself", u1 != null && u1.Right == "9.9.9", null);
    u1.Run(null); Pump(8000, delegate { return App.Again; }); Check("one click: new one in place, old one kept, restart asked for", App.Again && Sum(File.ReadAllBytes(exe)) == Sum(good) && File.ReadAllText(exe + ".old") == "old one" && !File.Exists(exe + ".new"), App.Again);
    Updater.Clean(); Pump(3000, delegate { return !File.Exists(exe + ".old"); }); Check("the old one is cleaned up", !File.Exists(exe + ".old") && File.Exists(exe), null);
    using (FileStream lockd = File.Open(exe, FileMode.Open, FileAccess.Read, FileShare.None)) Check("exe locked: says so", Updater.Swap() != null && Updater.State == Updater.Is.Failed, null); Check("and stays whole", Sum(File.ReadAllBytes(exe)) == Sum(good), null);
    Check("download missing: put back", Updater.Swap() != null && File.Exists(exe) && !File.Exists(exe + ".old"), null);
  }
}
