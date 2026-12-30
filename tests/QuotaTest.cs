// The limits in the big chat: the estimate with made-up numbers, how it looks, and one real reading by the CLI. Sends nothing to an AI. Run through jalan.sh: "QuotaTest all".
using System; using System.Collections.Generic; using System.Drawing; using System.IO; using System.Reflection; using System.Threading; using System.Windows.Forms; using Meong;
static class QuotaTest {
  static int fails;
  static void Check(string n, bool ok, object x) { if (!ok) fails++; Console.WriteLine((ok ? "PASS " : "FAIL ") + n + (ok ? "" : " -> " + x)); }
  static object F(object o, string n) { return o.GetType().GetField(n, BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Public).GetValue(o); }
  static void Pump(int ms, Func<bool> until) { DateTime e = DateTime.UtcNow.AddMilliseconds(ms); while (DateTime.UtcNow < e && (until == null || !until())) { Application.DoEvents(); Thread.Sleep(10); } }
  static int Main(string[] a) { if (a.Length < 3) return LifeTest.Relaunch(a); StreamWriter o = new StreamWriter(Path.Combine(a[0], "log.txt")); o.AutoFlush = true; Console.SetOut(o); Thread t = new Thread(delegate() { try { Run(a[0]); } catch (Exception e) { fails++; Console.WriteLine(e); } }); t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join(); Console.WriteLine(fails == 0 ? "ALL PASS" : fails + " FAILED"); Environment.Exit(fails); return 0; }
  static Limit Make(bool week, double pct, DateTime now, double hoursLeft) { Limit l = new Limit(); l.Week = week; l.Pct = pct; l.At = now; l.Reset = now.AddHours(hoursLeft); l.Warn = pct >= 90; return l; }
  static void Shot(Form c, string f) { c.Refresh(); using (Bitmap b = new Bitmap(c.Width, c.Height)) { c.DrawToBitmap(b, new Rectangle(0, 0, c.Width, c.Height)); b.Save(f); } }

  static void Run(string dir) {
    if (Environment.GetEnvironmentVariable("MEONG_DIR") == null) throw new Exception("MEONG_DIR is not set"); L.En = false;
    DateTime now = new DateTime(2026, 12, 30, 12, 0, 0, DateTimeKind.Local).ToUniversalTime();
    Limit l = Make(false, 80, now, 3); Check("80% in 2 hours: empty in half an hour", l.Short && Math.Abs((l.Empty.Value - now).TotalMinutes - 30) < 0.01 && l.Tell(now) == "Habis ±12.30 · reset 15.00" && l.Rest(now) == "20% sisa", l.Tell(now));
    l = Make(false, 20, now, 3); Check("20% in 2 hours: enough", !l.Short && l.Tell(now) == "Cukup sampai reset 15.00", l.Tell(now));
    l = Make(true, 80, now, 72); Check("weekly: 80% in 4 days, empty in one", l.Short && Math.Abs((l.Empty.Value - now).TotalHours - 24) < 0.01 && l.Tell(now) == "Habis ±Kam 12.00 · reset Sab 12.00", l.Tell(now));
    L.En = true; Check("english", l.Tell(now) == "Runs out ~Thu 12:00 · reset Sat 12:00" && l.Rest(now) == "20% left", l.Tell(now)); L.En = false;
    l = Make(false, 3, now, 4.95); Check("too early for an estimate", l.Empty == null && l.Tell(now).StartsWith("Reset "), l.Tell(now));
    l = Make(false, 100, now, 1); Check("used up", l.Tell(now) == "Habis · reset 13.00" && l.Left == 0, l.Tell(now)); l = Make(false, 0, now, 4); Check("nothing used", l.Empty == null && l.Tell(now) == "Reset 16.00", l.Tell(now));
    l = Make(false, 90, now, 1); Check("after the reset the old number is not shown", l.Rest(now.AddHours(2)) == "…" && l.Tell(now.AddHours(2)) == "Baru aja reset", null);
    l = Make(false, 80, now, 3); Check("an estimate that has passed", l.Tell(now.AddHours(1)).StartsWith("Hampir habis"), l.Tell(now.AddHours(1)));
    Check("no reset time", new Limit().Tell(now) == "Belum kepakai", null);
    List<Limit> r = Quota.Read(Json.Parse("{\"rate_limits\":{\"limits\":[{\"kind\":\"session\",\"percent\":22,\"resets_at\":\"2026-12-30T12:30:00+00:00\",\"severity\":\"normal\"},{\"kind\":\"weekly_all\",\"percent\":68,\"percent_precise\":67.9,\"resets_at\":null,\"severity\":\"warning\"},{\"kind\":\"weekly_scoped\",\"percent\":5}]}}"), now);
    Check("answer of the CLI", r.Count == 2 && !r[0].Week && r[0].Pct == 22 && r[0].Reset == new DateTime(2026, 12, 30, 12, 30, 0) && !r[0].Warn && r[1].Week && r[1].Pct == 67.9 && r[1].Warn && !r[1].Known, r.Count); Check("no limits at all", Quota.Read(null, now).Count == 0, null);

    Func<CatCfg, List<Limit>> real = Quota.Source; int asked = 0; DateTime t = DateTime.UtcNow; List<Limit> two = new List<Limit>(new Limit[] { Make(false, 80, t, 3), Make(true, 92, t, 40) }); Quota.Source = delegate { asked++; return two; };
    Config cfg = new Config(); foreach (string n in new string[] { "claude", "codex" }) { CatCfg k = new CatCfg(); k.Ai = n; k.Name = n; k.Folder = dir; cfg.Cats.Add(k); }
    App app = new App(cfg); PetForm p = app.Pets[0]; p.OpenChat(); ChatForm c = p.Chat; Control g = (Control)F(c, "gauge"); Pump(300, null); Check("small chat: not there, nothing asked", !g.Visible && asked == 0, asked);
    app.Maximize(p); Pump(3000, delegate { return Quota.All != null; }); Pump(2500, null); Check("full screen: there, asked once", g.Visible && asked == 1, asked); Shot(c, Path.Combine(dir, "full.png"));
    app.Unfill(); Pump(300, null); Control head = (Control)F(c, "head"); Check("window: right below the title", app.Windowed && g.Visible && g.Top == head.Bottom && g.Width == head.Width, g.Bounds); Shot(c, Path.Combine(dir, "window.png"));
    app.Stretch(new Rectangle(100, 100, 10, 10)); app.Stretched(); Pump(200, null); Shot(c, Path.Combine(dir, "small.png")); L.En = true; p.Words(); Shot(c, Path.Combine(dir, "small-en.png")); L.En = false; p.Words();
    typeof(Control).GetMethod("OnClick", BindingFlags.NonPublic|BindingFlags.Instance).Invoke(g, new object[] { EventArgs.Empty }); StatusPanel f = (StatusPanel)F(c, "status"); Check("a click opens the tokens", f != null && (int)F(f, "tab") == 1, null); if (f != null) f.Close(); Pump(200, null);
    app.Maximize(app.Pets[1]); Pump(300, null); Check("another AI: not there", !((Control)F(app.Pets[1].Chat, "gauge")).Visible, null); app.Maximize(p); Pump(300, null); Check("back to Claude", g.Visible && asked == 1, asked);
    app.Restore(); Pump(300, null); Check("small again: gone", !g.Visible && !((System.Windows.Forms.Timer)F(c, "watch")).Enabled, null);
    CatCfg q = cfg.Cats[0].Copy(); List<Limit> got = real(q); Check("the real CLI answers", got != null, null); if (got != null) foreach (Limit x in got) Console.WriteLine("PASS real: " + x.Name + " | " + x.Rest(DateTime.UtcNow) + " | " + x.Tell(DateTime.UtcNow));
    Check("nothing in the error log", !File.Exists(Path.Combine(Config.Dir, "error.log")), "see error.log"); app.Quit();
  }
}
