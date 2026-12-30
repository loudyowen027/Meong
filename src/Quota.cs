using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace Meong
{
    /// <summary>One limit of the Claude account, and when it runs out if the user goes on like this.</summary>
    sealed class Limit
    {
        public bool Week, Warn; public double Pct; public DateTime At, Reset; // UTC. At: when Pct was read
        public TimeSpan Length { get { return Week ? TimeSpan.FromDays(7) : TimeSpan.FromHours(5); } }
        public bool Known { get { return Reset != DateTime.MinValue; } }
        public bool Over(DateTime now) { return Known && now >= Reset; } // a new period began, the number is from the one before
        public int Left { get { return (int)Math.Round(Math.Max(0, 100 - Pct)); } }

        /// <summary>From the average since the period began. Null: nothing used, or too early to tell. It can lie after the reset, then the limit is enough.</summary>
        public DateTime? Empty
        {
            get
            {
                if (!Known || Pct <= 0) return null; if (Pct >= 100) return At;
                double ran = (At - (Reset - Length)).TotalMinutes; if (ran < Length.TotalMinutes / 30) return null; // the first 10 minutes, or 6 hours
                return At.AddMinutes(Math.Min(1e6, (100 - Pct) * ran / Pct));
            }
        }
        /// <summary>Runs out before it is refilled.</summary>
        public bool Short { get { DateTime? e = Empty; return e != null && e.Value < Reset; } }

        public string Name { get { return Week ? L.T("Weekly", "Mingguan") : L.T("5 hours", "5 jam"); } }
        public string Rest(DateTime now) { return Over(now) ? "…" : Left + L.T("% left", "% sisa"); }
        public string Tell(DateTime now)
        {
            if (Over(now)) return L.T("Just reset", "Baru aja reset"); if (!Known) return Pct > 0 ? "" : L.T("Not used yet", "Belum kepakai");
            string r = "reset " + When(Reset, now); if (Pct >= 100) return L.T("Used up · ", "Habis · ") + r;
            DateTime? e = Empty; if (e == null) return "R" + r.Substring(1);
            return !Short ? L.T("Lasts until ", "Cukup sampai ") + r : (e.Value <= now ? L.T("Almost used up", "Hampir habis") : L.T("Runs out ~", "Habis ±") + When(e.Value, now)) + " · " + r;
        }
        static readonly string[] Days = { "Min", "Sen", "Sel", "Rab", "Kam", "Jum", "Sab" };
        static string When(DateTime utc, DateTime now)
        {
            DateTime w = utc.ToLocalTime(); string day = w.Date == now.ToLocalTime().Date ? "" : (L.En ? w.ToString("ddd", CultureInfo.InvariantCulture) : Days[(int)w.DayOfWeek]) + " ";
            return day + w.ToString(L.En ? "HH:mm" : "HH.mm", CultureInfo.InvariantCulture);
        }
    }

    /// <summary>The limits of the account, the same for all cats. Reading them sends nothing to the AI. UI thread only, except Read.</summary>
    static class Quota
    {
        public static List<Limit> All; // null: not read yet. Empty: this account has none, for example with an API key
        static DateTime tried; static bool busy, used;
        public static Func<CatCfg, List<Limit>> Source = Fetch; // the tests put their own numbers here

        /// <summary>A turn ended, so the numbers changed.</summary>
        public static void Used() { used = true; }

        /// <summary>Reads again in the background when it is time: every five minutes, sooner after an answer or a reset.</summary>
        public static void Load(CatCfg cfg, SynchronizationContext ui)
        {
            DateTime now = DateTime.UtcNow; double age = Math.Abs((now - tried).TotalMinutes);
            bool soon = used || All != null && All.Exists(delegate(Limit l) { return l.Over(now); });
            if (busy || cfg.Ai != "claude" || age < (soon ? 1 : 5)) return;
            busy = true; used = false; tried = now; CatCfg c = cfg.Copy(); c.Mode = "chat"; // without tools and MCP servers it starts faster
            Thread t = new Thread(delegate()
            {
                List<Limit> got = null; try { got = Source(c); } catch (Exception e) { App.Log(e); }
                ui.Post(delegate { busy = false; if (got != null && (got.Count > 0 || All == null)) All = got; }, null); // no answer: the last numbers stay
            }, 512 * 1024);
            t.IsBackground = true; t.Start();
        }

        static List<Limit> Fetch(CatCfg c)
        {
            if (Cli.Find(c.Ai) == null || !Directory.Exists(c.Folder)) return null;
            List<Limit> got = null;
            Peek.Talk(c, null, new object[] { Peek.Ask("get_usage") }, false, delegate(object o, Action<object> send)
            {
                if (Json.S(o, "type") != "control_response") return false;
                if (Json.S(o, "response", "subtype") == "success") got = Read(Json.Get(o, "response", "response"), DateTime.UtcNow); return true;
            });
            return got;
        }

        public static List<Limit> Read(object usage, DateTime now)
        {
            List<Limit> all = new List<Limit>();
            foreach (object l in Json.L(usage, "rate_limits", "limits"))
            {
                string kind = Json.S(l, "kind"); if (kind != "session" && kind != "weekly_all") continue;
                double p = StatusPanel.Num(l, "percent_precise"); if (p < 0) p = StatusPanel.Num(l, "percent"); if (p < 0) continue;
                Limit x = new Limit(); x.Week = kind == "weekly_all"; x.Pct = p; x.At = now; string sev = Json.S(l, "severity"); x.Warn = sev != null && sev != "normal" || p >= 90;
                DateTime r; if (DateTime.TryParse(Json.S(l, "resets_at"), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out r)) x.Reset = r;
                all.Add(x);
            }
            return all;
        }
    }

    /// <summary>The line below the title of the big chat with what is left of both limits. A click opens the details.</summary>
    sealed class Gauge : Control
    {
        public Theme Look; public int Inset; readonly Font bold = new Font("Segoe UI", 8.25f, FontStyle.Bold); int over = -1; readonly ToolTip tip = new ToolTip();
        static int S(int v) { return App.S(v); }
        public Gauge()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); SetStyle(ControlStyles.Selectable, false);
            Font = new Font("Segoe UI", 8.25f); Height = S(48); Cursor = Cursors.Hand; TabStop = false; Words();
        }
        public void Words()
        {
            AccessibleName = L.T("Claude limits", "Limit Claude"); Invalidate();
            tip.SetToolTip(this, L.T("The time it runs out is an estimate, from your average use since the last reset.\nClick for details.", "Jam habisnya perkiraan, dari rata-rata pemakaian lo sejak reset terakhir.\nKlik buat lihat detailnya."));
        }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); over = 1; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); over = -1; Invalidate(); }

        const TextFormatFlags One = TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; Theme th = Look; g.Clear(th.Panel); DateTime now = DateTime.UtcNow; List<Limit> all = Quota.All;
            using (Pen p = new Pen(th.Border)) g.DrawLine(p, 0, Height - 1, Width, Height - 1);
            Rectangle r = new Rectangle(Inset + S(12), S(2), Width - 2 * Inset - S(24), Height - S(4));
            if (all == null) { TextRenderer.DrawText(g, L.T("Reading your limits…", "Lagi baca limit lo…"), Font, r, th.Dim, One); return; }
            int gap = S(18), w = (r.Width - gap * (all.Count - 1)) / Math.Max(1, all.Count);
            for (int i = 0; i < all.Count; i++)
            {
                Limit l = all[i]; bool old = l.Over(now), hot = !old && (l.Warn || l.Pct >= 100); int x = r.X + i * (w + gap), half = w / 2;
                TextRenderer.DrawText(g, l.Name, bold, new Rectangle(x, S(4), half, S(15)), over > 0 ? th.Accent : th.Text, One);
                TextRenderer.DrawText(g, l.Rest(now), bold, new Rectangle(x + half, S(4), w - half, S(15)), hot ? th.Error : th.Text, One | TextFormatFlags.Right);
                Rectangle bar = new Rectangle(x, S(21), w, S(5)); StatusPanel.Pill(g, bar, bar.Height, th.Border, true);
                int full = old ? 0 : (int)Math.Round(w * Math.Min(100, l.Pct) / 100); if (full > 0) StatusPanel.Pill(g, new Rectangle(x, bar.Y, Math.Max(bar.Height + 1, full), bar.Height), bar.Height, hot ? th.Error : th.Accent, true);
                TextRenderer.DrawText(g, l.Tell(now), Font, new Rectangle(x, S(28), w, S(16)), !old && l.Short ? th.Text : th.Dim, One);
            }
        }
        protected override void Dispose(bool d) { if (d) { bold.Dispose(); tip.Dispose(); } base.Dispose(d); }
    }
}
