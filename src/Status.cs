using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace Meong
{
    /// <summary>A short visit to the Claude CLI next to the conversation, for questions about itself and local commands. Nothing goes to the AI, so it uses no quota.</summary>
    static class Peek
    {
        public static object Ask(string what) { return Json.Obj("type", "control_request", "request_id", what, "request", Json.Obj("subtype", what)); }

        /// <summary>Sends the first messages and hands every answer to line, which can send more; returning true ends the visit.
        /// With finish the CLI gets no further input and exits by itself, so that it can save. Blocks: never call it from the UI thread.</summary>
        public static void Talk(CatCfg c, string id, object[] first, bool finish, Func<object, Action<object>, bool> line)
        {
            string exe = Cli.Find(c.Ai); if (exe == null) throw new FileNotFoundException(Cli.Missing(c.Ai));
            if (c.Folder == Config.DefaultFolder) Directory.CreateDirectory(c.Folder);
            if (!Directory.Exists(c.Folder)) throw new DirectoryNotFoundException(L.T("The working folder doesn't exist: ", "Folder kerja nggak ada: ") + c.Folder);
            List<string> args = Session.BuildArgs(c, id); args.Add("--no-session-persistence"); // never writes to the conversation it looks at
            ProcessStartInfo si = new ProcessStartInfo(exe, Cli.Quote(args));
            si.UseShellExecute = false; si.CreateNoWindow = true; si.WorkingDirectory = c.Folder;
            si.RedirectStandardInput = si.RedirectStandardOutput = si.RedirectStandardError = true;
            si.StandardOutputEncoding = si.StandardErrorEncoding = new UTF8Encoding(false);
            Cli.Env(si, c);
            IntPtr job = Native.NewKillJob(); object gate = new object(); bool dead = false;
            try
            {
                using (Process p = Process.Start(si))
                using (new System.Threading.Timer(delegate { lock (gate) if (!dead) Native.TerminateJobObject(job, 1); }, null, 20000, Timeout.Infinite))
                {
                    if (!Native.AssignProcessToJobObject(job, p.Handle) && !p.HasExited) { p.Kill(); return; }
                    p.ErrorDataReceived += delegate { }; p.BeginErrorReadLine();
                    Action<object> send = delegate(object m) { byte[] b = new UTF8Encoding(false).GetBytes(Json.Write(m) + "\n"); p.StandardInput.BaseStream.Write(b, 0, b.Length); p.StandardInput.BaseStream.Flush(); };
                    try
                    {
                        foreach (object m in first) send(m);
                        if (finish) p.StandardInput.Close();
                        string s;
                        while ((s = p.StandardOutput.ReadLine()) != null)
                        {
                            if (s.Length == 0 || s[0] != '{') continue;
                            object o; try { o = Json.Parse(s); } catch (FormatException) { continue; }
                            if (line(o, send)) return;
                        }
                    }
                    catch (IOException) { } // the CLI quit; the caller sees that answers are missing
                }
            }
            finally { lock (gate) { dead = true; Native.CloseHandle(job); } } // closing the job ends the CLI
        }
    }

    enum Kind { Head, Pair, Bar, Act, Note, Page, Back, Opt, Slide, Dots, Tiles, Show }

    /// <summary>One line of the status panel. Act lines do something: directly, or with a value from Options. Page, Back and Opt lines lead through the settings. Slide and Dots lines are a slider and a row of colors, Show is a sample of the chat.</summary>
    sealed class Line
    {
        public Kind Kind; public string Left = "", Right = "", Small = "", Long; public double Pct; public bool Hot, Switch, On; public string Icon; public int Dot = -1;
        public bool Can { get { return Kind == Kind.Act || Kind == Kind.Page || Kind == Kind.Back || Kind == Kind.Opt || Kind == Kind.Slide || Kind == Kind.Dots || Kind == Kind.Tiles; } }
        public Func<List<Choice>> Options; public Action<string> Run;
        public int Min, Max, Per = 1; public string Unit; public string Shown { get { return (Now() / (double)Per).ToString(Per > 1 ? "0.0" : "0", L.En ? CultureInfo.InvariantCulture : CultureInfo.GetCultureInfo("id-ID")) + Unit; } } // Per: steps in one whole
         public Func<int> Now; public Action<int> Set; public Func<int, int> Ramp; // of a slider; Ramp: the color at a value, 0xRRGGBB. Long: the full text of a memory, shown with its choices
        public override string ToString() { return Kind == Kind.Slide ? Left + ": " + Shown : Left + (Right == "" ? "" : ": " + Right) + (Small == "" ? "" : ", " + Small); } // what screen readers say
    }

    /// <summary>The rows of the panel. Sliders and colors need the mouse for themselves, which a normal list would use to move its selection.</summary>
    sealed class Rows : ListBox
    {
        public Func<Point, bool> Down; public Action<Point> Drag; public Action Up; bool held;
        protected override void WndProc(ref Message m)
        {
            Point p = new Point((short)((long)m.LParam & 0xFFFF), (short)((long)m.LParam >> 16 & 0xFFFF));
            if ((m.Msg == 0x201 || m.Msg == 0x203) && Down != null && Down(p)) { held = true; Focus(); Capture = true; return; }
            if (held && m.Msg == 0x200) { Drag(p); return; }
            if (held && m.Msg == 0x202) { Capture = false; return; }
            if (held && m.Msg == 0x215) { held = false; Up(); }
            if (m.Msg == 0x14 && Items.Count > 0) // every row paints its own background; doing it twice flickers while a slider moves
            {
                int y = Math.Max(0, GetItemRectangle(Items.Count - 1).Bottom);
                if (y < ClientSize.Height) using (Graphics g = Graphics.FromHdc(m.WParam)) using (SolidBrush b = new SolidBrush(BackColor)) g.FillRectangle(b, 0, y, ClientSize.Width, ClientSize.Height - y);
                m.Result = new IntPtr(1); return;
            }
            base.WndProc(ref m);
        }
    }

    /// <summary>Account, tokens and settings. Not a window: it is a part of the chat and lies over the conversation until it is closed.</summary>
    sealed class StatusPanel : Panel
    {
        static readonly string[] Asks = { "initialize", "get_settings", "get_usage", "get_context_usage", "mcp_status" };
        static string Keys0 { get { return L.T("← → switch tab · F5 refresh · Esc close", "← → pindah tab · F5 segarkan · Esc tutup"); } }
        static string Keys2 { get { return L.T("Click to open · Esc back to the chat", "Klik buat buka · Esc balik ke chat"); } }
        static string Keys3 { get { return L.T("Click to change · Esc back", "Klik buat ubah · Esc balik"); } }
        static string Keys4 { get { return L.T("Shown and saved right away · Esc back", "Langsung kelihatan dan kesimpen · Esc balik"); } }
        static string Keys5 { get { return L.T("Rub the cat with the mouse to pet it · Esc back", "Gosok kucingnya pakai mouse buat ngelus · Esc balik"); } }
        readonly App app; readonly PetForm pet; readonly ChatForm chat; Theme th;
        readonly Rows list = new Rows(); readonly Label foot = new Label(); readonly Panel head = new Panel(); readonly Button[] tabs = new Button[3]; readonly Button again, x;
        readonly Font bold, small = new Font("Segoe UI", 8.25f), icons = new Font("Segoe MDL2 Assets", 13f), signs = new Font("Segoe MDL2 Assets", 8f);
        readonly TextBox edit = new Typing(); string page = ""; Line pick; // where the user is in the settings: a page, and the row whose choices are open
        readonly Dictionary<string, object> data = new Dictionary<string, object>(); // answers of the CLI by question
        List<Line> lines = new List<Line>(); int tab, round; bool loading, saving, hasChat; string error, note;
        public bool Closed;

        static int S(int v) { return App.S(v); }

        public StatusPanel(App a, PetForm p, ChatForm c, int open)
        {
            app = a; pet = p; chat = c;
            Font = new Font("Segoe UI", 9.5f); bold = new Font(Font, FontStyle.Bold); Bounds = c.Inner; Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right | AnchorStyles.Bottom; Inset();

            head.Dock = DockStyle.Top; head.Height = S(44); chat.Movable(head);
            for (int i = 0; i < 3; i++) { int n = i; tabs[i] = Btn("", S(8 + i * 82), S(i == 2 ? 104 : 78), delegate { Tab(n); }); head.Controls.Add(tabs[i]); }
            again = Btn("↻", S(322), S(30), delegate { note = null; Reload(); }); x = Btn("✕", S(358), S(30), Close);
            head.Controls.Add(again); head.Controls.Add(x); head.Resize += delegate { x.Left = head.Width - S(40); again.Left = head.Width - S(76); };

            foot.Dock = DockStyle.Bottom; foot.Height = S(40); foot.Font = small; foot.UseMnemonic = false; foot.AutoEllipsis = true;
            foot.TextAlign = ContentAlignment.MiddleLeft; foot.Padding = new Padding(S(10), 0, S(10), 0);

            list.Dock = DockStyle.Fill; list.BorderStyle = BorderStyle.None; list.IntegralHeight = false; list.DrawMode = DrawMode.OwnerDrawVariable;
            list.MeasureItem += Measure; list.DrawItem += Draw; list.HandleCreated += delegate { Bars(); };
            list.Down = Down; list.Drag = Drag; list.Up = delegate { if (drag == null) return; drag = null; if (!Closed) Fill(); chat.Place(); };
            list.MouseMove += delegate(object s, MouseEventArgs e) { int i = list.IndexFromPoint(e.Location); bool on = i >= 0 && i < lines.Count && lines[i].Can; list.Cursor = on ? Cursors.Hand : Cursors.Default; if (on && list.SelectedIndex != i) list.SelectedIndex = i; };
            list.MouseClick += delegate(object s, MouseEventArgs e) { int i = list.IndexFromPoint(e.Location); if (e.Button == MouseButtons.Left && i >= 0) Pick(i); };
            edit.Visible = false; edit.MaxLength = 24; edit.BorderStyle = BorderStyle.FixedSingle; edit.Leave += delegate { if (!edit.Visible) return; edit.Visible = false; if (!Closed) Fill(); }; list.Controls.Add(edit); TextMenu.On(edit, app.Cfg);
            Controls.Add(list); Controls.Add(foot); Controls.Add(head);
            wait.Interval = 60; wait.Tick += delegate { Now(); }; beat.Interval = 1000; beat.Tick += delegate { Beat(); }; beat.Start();
            Relook(); tab = open; Words(); Reload();
        }

        /// <summary>Puts the panel in the current language. Pages are known by their title, so it starts again at the first one.</summary>
        public void Words()
        {
            tabs[0].Text = "Status"; tabs[1].Text = L.T("Tokens", "Token"); tabs[2].Text = AccessibleName = L.T("Settings", "Pengaturan");
            again.AccessibleName = L.T("Refresh", "Segarkan"); x.AccessibleName = L.T("Back to the chat", "Balik ke chat"); list.AccessibleName = L.T("Contents of the settings", "Isi pengaturan"); Tab(tab);
        }

        /// <summary>On a wide chat the settings stay narrow, so a name and its value are close together.</summary>
        void Inset() { int m = ChatForm.Gutter(Width, 900); if (Padding.Left != m) Padding = new Padding(m, 0, m, 0); }
        int wide;
        protected override void OnLayout(LayoutEventArgs e)
        {
            Inset(); base.OnLayout(e); if (wide == list.Width) return;
            wide = list.Width; if (lines.Count > 0 && !Closed && !edit.Visible) Fill(); // the height of a text depends on the width
        }

        void Bars() { Native.SetWindowTheme(list.Handle, th.Dark ? "DarkMode_Explorer" : null, null); }

        /// <summary>Takes over the colors of the chat, also while the user is changing them right here.</summary>
        public void Relook()
        {
            Theme t = Theme.For(app.Cfg); if (th != null && t.Same(th)) return;
            th = t; BackColor = list.BackColor = edit.BackColor = th.Bg; list.ForeColor = edit.ForeColor = th.Text; head.BackColor = foot.BackColor = th.Panel; foot.ForeColor = th.Dim;
            foreach (Button b in new Button[] { tabs[0], tabs[1], tabs[2], again, x }) { b.BackColor = th.Panel; b.ForeColor = b == tabs[tab] ? th.Accent : th.Text; b.FlatAppearance.MouseOverBackColor = th.Border; }
            if (list.IsHandleCreated) Bars(); list.Invalidate();
        }

        /// <summary>Back to the conversation.</summary>
        public void Close()
        {
            if (Closed) return;
            Closed = true; beat.Stop(); Hide(); chat.PanelClosed();
            app.Ui.Post(delegate { if (wait.Enabled) Now(); Dispose(); }, null); // not now: one of our own rows or buttons may be what was clicked
        }
        public void Take() { if (edit.Visible) edit.Focus(); else list.Focus(); }

        Button Btn(string text, int x, int w, Action a)
        {
            Button b = new Button(); b.Text = text; b.FlatStyle = FlatStyle.Flat; b.FlatAppearance.BorderSize = 0; b.UseMnemonic = false; b.TabStop = false; b.Cursor = Cursors.Hand;
            b.SetBounds(x, S(7), w, S(30)); b.Click += delegate { a(); if (!Closed) Take(); }; return b;
        }

        protected override bool ProcessCmdKey(ref Message m, Keys k)
        {
            if (edit.Visible)
            {
                if (k == Keys.Enter) Commit(); else if (k == Keys.Escape) list.Focus(); else if (k != Keys.Tab && k != Keys.Up && k != Keys.Down) return base.ProcessCmdKey(ref m, k);
                return true;
            }
            if (k == Keys.Escape) { if (!Up()) Close(); return true; }
            Line on = tab == 2 && list.SelectedIndex >= 0 && list.SelectedIndex < lines.Count ? lines[list.SelectedIndex] : null;
            if (on != null && (k == Keys.Left || k == Keys.Right) && on.Kind == Kind.Tiles) { PickTile(TileAt + (k == Keys.Left ? -1 : 1)); return true; }
            if (on != null && (k == Keys.Left || k == Keys.Right) && (on.Kind == Kind.Slide || on.Kind == Kind.Dots))
            {
                int d = k == Keys.Left ? -1 : 1, n = DotAt + d;
                if (on.Kind == Kind.Slide) Slide(on, on.Now() + d * (on.Per > 1 ? 1 : Math.Max(1, (on.Max - on.Min) / 20))); else if (n >= 0 && n <= Presets.Length) PickDot(n);
                return true;
            }
            if ((k == Keys.Left || k == Keys.Back) && Up()) return true;
            if (k == Keys.F5) { note = null; Reload(); return true; }
            if (k == Keys.Right || k == Keys.Tab) { Tab((tab + 1) % 3); return true; }
            if (k == Keys.Left || k == (Keys.Tab | Keys.Shift)) { Tab((tab + 2) % 3); return true; }
            if (k == Keys.Enter || k == Keys.Space) { Pick(list.SelectedIndex); return true; }
            if (k == Keys.Up || k == Keys.Down)
            {
                int d = k == Keys.Up ? -1 : 1;
                if (tab != 2) { list.TopIndex = Math.Max(0, list.TopIndex + d); return true; }
                for (int i = list.SelectedIndex + d; i >= 0 && i < lines.Count; i += d) if (lines[i].Can) { list.SelectedIndex = i; if (d < 0 && i <= 1) list.TopIndex = 0; return true; }
                if (d > 0) { list.TopIndex++; return true; } // only text below, like the memories
                if (d < 0 && list.SelectedIndex <= 1) list.TopIndex = 0;
                return true;
            }
            return base.ProcessCmdKey(ref m, k);
        }

        public void Tab(int n)
        {
            tab = n; for (int i = 0; i < 3; i++) { tabs[i].Font = i == n ? bold : Font; tabs[i].ForeColor = i == n ? th.Accent : th.Text; }
            Open("", null, null);
        }

        /// <summary>Goes to a page of the settings ("" = the first one) or to the choices of one of its rows, and selects the row called at.</summary>
        public void Open(string to, Line choose, string at)
        {
            if (to == PMix && page != PMix) { Color b = Theme.Base(app.Cfg); int top = Math.Max(b.R, Math.Max(b.G, b.B)), low = Math.Min(b.R, Math.Min(b.G, b.B)); hue = (int)b.GetHue(); sat = top == 0 ? 0 : (int)Math.Round((top - low) * 100.0 / top); val = (int)Math.Round(top / 2.55); }
            edit.Visible = false; note = null; page = to; pick = choose; list.SelectedIndex = -1; Fill(); if (list.Items.Count > 0) list.TopIndex = 0;
            if (tab == 2) Mark(at);
        }
        void Mark(string at)
        {
            int i = at == null ? lines.FindIndex(delegate(Line l) { return l.Kind == Kind.Opt && l.On; }) : lines.FindIndex(delegate(Line l) { return l.Can && l.Left == at; });
            list.SelectedIndex = i >= 0 ? i : lines.FindIndex(delegate(Line l) { return l.Can && l.Kind != Kind.Back; });
        }
        /// <summary>One step back in the settings; false on the first page.</summary>
        bool Up() { if (tab != 2 || (page == "" && pick == null)) return false; if (pick != null) Open(page, null, pick.Left); else if (page == PMix) Open(PLook, null, Colors); else if (page == PBack) Open(PLook, null, PBack); else Open(page == PFacts || page == PDiary ? PCard : "", null, page); return true; }

        // ---------------------------------------------------------------- data
        /// <summary>Asks the CLI again; what is already on screen stays there until the new answers come in.</summary>
        void Reload()
        {
            int my = ++round; error = null; loading = pet.Cfg.Ai == "claude"; Fill(); if (!loading) return;
            CatCfg c = pet.S.Now(); string id = pet.S.Known;
            Thread t = new Thread(delegate()
            {
                string err = null; HashSet<string> left = new HashSet<string>(Asks);
                try { Fetch(my, c, id, left); if (left.Count == Asks.Length && id != null) Fetch(my, c, null, left); } // the CLI may have deleted the old conversation
                catch (Exception e) { App.Log(e); err = e.Message; }
                if (err == null && left.Count > 0) err = L.T("The CLI didn't answer everything. Try F5.", "Sebagian data nggak dijawab CLI. Coba F5.");
                Post(my, delegate { loading = false; error = err; Fill(); });
            }, 512 * 1024);
            t.IsBackground = true; t.Start();
        }

        void Fetch(int my, CatCfg c, string id, HashSet<string> left)
        {
            List<object> first = new List<object>(); foreach (string s in Asks) first.Add(Peek.Ask(s));
            bool connecting = false; int tries = 0;
            Peek.Talk(c, id, first.ToArray(), false, delegate(object o, Action<object> send)
            {
                string q = Json.S(o, "response", "request_id"); if (Json.S(o, "type") != "control_response" || q == null) return false;
                object r = Json.S(o, "response", "subtype") == "success" ? Json.Get(o, "response", "response") : null; left.Remove(q);
                if (q == "mcp_status") { connecting = false; foreach (object m in Json.L(r, "mcpServers")) if (Json.S(m, "status") == "pending") connecting = true; }
                CliInfo info = q == "initialize" && r != null ? CliInfo.From(r) : null;
                Post(my, delegate { data[q] = r; hasChat = id != null; if (info != null) Catalog.Put(c, info); Fill(); });
                if (left.Count > 0) return false;
                if (!connecting || ++tries > 10) return true;
                Thread.Sleep(500); send(Peek.Ask("mcp_status")); return false; // the servers are still connecting
            });
        }

        void Post(int my, Action a) { app.Ui.Post(delegate { if (!Closed && my == round) a(); }, null); }
        object Data(string q, params string[] path) { object o; return data.TryGetValue(q, out o) ? Json.Get(o, path) : null; }

        /// <summary>Changes a setting of Claude Code itself. The CLI does the writing, so it ends up in the right file and is checked.</summary>
        void Set(string key, string value)
        {
            if (saving) return;
            saving = true; note = L.T("Saving…", "Nyimpen…"); Fill(); CatCfg c = pet.Cfg.Copy();
            Thread t = new Thread(delegate()
            {
                string r = null;
                try { Peek.Talk(c, null, new object[] { Json.Obj("type", "user", "message", Json.Obj("role", "user", "content", "/config " + key + "=" + value)) }, true, delegate(object o, Action<object> send) { if (Json.S(o, "type") == "result") r = Json.S(o, "result"); return false; }); }
                catch (Exception e) { App.Log(e); r = e.Message; }
                app.Ui.Post(delegate
                {
                    saving = false; if (Closed) return;
                    note = string.IsNullOrEmpty(r) ? L.T("The CLI didn't answer, the setting may not be saved.", "CLI nggak jawab, setelannya mungkin belum kesimpen.") : r.StartsWith("Set ") ? Next : Session.Safe(r); Reload();
                }, null);
            }, 512 * 1024);
            t.IsBackground = true; t.Start();
        }

        // ---------------------------------------------------------------- content
        void Fill()
        {
            lines = new List<Line>(); if (tab == 0) About(); else if (tab == 1) Tokens(); else Settings(); if (edit.Visible) Blank();
            int sel = list.SelectedIndex, top = list.TopIndex;
            list.BeginUpdate(); list.Items.Clear(); foreach (Line l in lines) list.Items.Add(l);
            if (sel >= 0 && sel < lines.Count && lines[sel].Can) list.SelectedIndex = sel;
            if (top > 0 && top < lines.Count) list.TopIndex = top;
            list.EndUpdate();
            foot.ForeColor = error != null && note == null ? th.Error : th.Dim; foot.Text = note ?? error ?? (tab == 2 ? page == "" ? Keys2 : page == PLook || page == PMix || page == PBack ? Keys4 : page == PCard ? Keys5 : page == PDiary ? L.T("Esc back to the card", "Esc balik ke kartu") : page == PFacts ? Keys3 : loading ? L.T("One moment, reading Claude's settings…", "Sebentar, lagi baca setelan Claude…") : Keys3 : loading ? L.T("Getting data from the CLI…", "Lagi ngambil data dari CLI…") : Keys0);
        }

        Line Put(Kind k, string left, string right) { Line l = new Line(); l.Kind = k; l.Left = Flat(left); l.Right = Flat(right); lines.Add(l); return l; }
        static string Flat(string s) { return Session.Safe(s ?? "").Replace('\r', ' ').Replace('\n', ' '); }
        string Wait { get { return loading ? "…" : L.T("unreadable", "nggak kebaca"); } }

        void About()
        {
            CatCfg k = pet.Cfg; CliInfo i = Catalog.Get(k); bool cl = k.Ai == "claude";
            Put(Kind.Head, k.Name, ""); Put(Kind.Pair, "AI", Cli.Label(k.Ai) + (i != null && i.Version != null ? " · CLI " + i.Version : ""));
            if (cl)
            {
                Put(Kind.Pair, L.T("Account", "Akun"), i == null ? Wait : i.Account ?? L.T("not logged in", "belum login")); if (i != null && i.Plan != null) Put(Kind.Pair, L.T("Plan", "Paket"), i.Plan);
                string real = Data("get_settings", "applied", "model") as string, ef = Data("get_settings", "applied", "effort") as string;
                Put(Kind.Pair, "Model", chat.ModelName() + (real == null ? "" : " · " + real)); Put(Kind.Pair, "Effort", (k.Effort == "" ? "auto" : k.Effort) + (ef == null || ef == k.Effort ? "" : " · " + ef));
            }
            Put(Kind.Pair, L.T("Permissions", "Izin"), pet.ModeText); Put(Kind.Pair, "Folder", k.Folder); Put(Kind.Pair, L.T("Chat ID", "ID obrolan"), pet.S.Known ?? L.T("none yet", "belum ada"));
            if (!cl) return;
            List<string> src = new List<string>(); foreach (object s in Json.L(Data("get_settings"), "sources")) { string n = Json.S(s, "source"); src.Add(n == "userSettings" ? L.T("this Windows account", "akun Windows ini") : n == "projectSettings" ? "folder" : n == "localSettings" ? L.T("folder (local)", "folder (lokal)") : n); }
            Put(Kind.Pair, L.T("Settings files", "File setelan"), src.Count > 0 ? string.Join(", ", src.ToArray()) : data.ContainsKey("get_settings") ? L.T("all defaults", "bawaan semua") : Wait);
            List<object> mcp = Json.L(Data("mcp_status"), "mcpServers"); if (mcp.Count == 0) return;
            Put(Kind.Head, L.T("MCP servers", "Server MCP"), "");
            foreach (object m in mcp) { string s = Json.S(m, "status"); Put(Kind.Pair, Json.S(m, "name"), s == "connected" ? L.T("connected", "nyambung") : s == "needs-auth" ? L.T("needs login", "perlu login") : s == "pending" ? loading ? L.T("connecting…", "lagi nyambung…") : L.T("not connected", "belum nyambung") : s == "disabled" ? L.T("turned off", "dimatiin") : s == "failed" ? L.T("failed", "gagal") : s).Hot = s == "failed"; }
        }

        void Tokens()
        {
            if (pet.Cfg.Ai != "claude") { Put(Kind.Note, L.T("Tokens and limits can only be read for Claude so far. Not supported here yet: ", "Token dan limit baru bisa dibaca buat Claude. Di sini belum didukung: ") + Cli.Label(pet.Cfg.Ai) + ".", ""); return; }
            Toggle(L.T("Token saver", "Hemat token"), L.T("Same AI, less waste. For new chats", "AI-nya sama, borosnya dikurangi. Buat obrolan baru"), app.Cfg.Saver, delegate { note = chat.FlipSaver(); });
            Put(Kind.Head, L.T("Account limits", "Limit akun"), ""); object u = Data("get_usage"); int n = 0;
            foreach (object l in Json.L(u, "rate_limits", "limits"))
            {
                double pct = Num(l, "percent"); if (pct < 0) continue;
                string kind = Json.S(l, "kind") ?? "", scope = Json.S(l, "scope", "model", "display_name"), sev = Json.S(l, "severity");
                Meter(kind == "session" ? L.T("5-hour session", "Sesi 5 jam") : (Json.S(l, "group") == "weekly" ? L.T("Weekly", "Mingguan") : kind.Replace('_', ' ')) + (scope != null ? " · " + scope : kind == "weekly_all" ? L.T(" · all models", " · semua model") : ""), pct, Reset(Json.S(l, "resets_at")), sev != null && sev != "normal"); n++;
            }
            if (n == 0) Put(Kind.Note, u == null ? loading ? L.T("Loading…", "Lagi ngambil…") : L.T("Limits can't be read. Try F5.", "Limit nggak kebaca. Coba F5.") : L.T("This account has no limit data (for example with an API key), or the server isn't answering.", "Akun ini nggak punya data limit (misalnya pakai API key), atau servernya lagi nggak jawab."), "");
            object extra = Json.Get(u, "rate_limits", "extra_usage");
            if (Json.B(extra, "is_enabled", false)) { double x = Num(extra, "utilization"); Put(Kind.Pair, L.T("Extra credit", "Kredit ekstra"), x < 0 ? L.T("on", "nyala") : L.T("on · ", "nyala · ") + x.ToString("0") + L.T("% used", "% kepakai")); }

            Put(Kind.Head, L.T("Context of this chat", "Konteks obrolan ini"), ""); object c = Data("get_context_usage"); double total = Num(c, "totalTokens"), max = Num(c, "maxTokens");
            if (total < 0 || max <= 0) Put(Kind.Note, loading ? L.T("Loading…", "Lagi ngambil…") : L.T("Context can't be read. Try F5.", "Konteks nggak kebaca. Coba F5."), "");
            else
            {
                double limit = Num(c, "autoCompactThreshold"); bool auto = Json.B(c, "isAutoCompactEnabled", false);
                Meter(Count(total) + L.T(" of ", " dari ") + Count(max) + L.T(" tokens", " token"), total * 100 / max, auto ? limit > 0 ? L.T("Shortened automatically at ", "Diringkas otomatis di ") + Count(limit) : L.T("Shortened automatically when almost full", "Diringkas otomatis kalau hampir penuh") : L.T("Auto-compact is off", "Auto-compact mati"), total > max * 0.8);
                foreach (object g in Json.L(c, "categories")) if (Json.S(g, "kind") == "used" && Num(g, "tokens") > 0) Put(Kind.Pair, Category(Json.S(g, "id"), Json.S(g, "name")), Count(Num(g, "tokens")));
            }

            Put(Kind.Head, L.T("Total of this chat", "Total obrolan ini"), "");
            Dictionary<string, object> models = Json.Get(u, "session", "model_usage") as Dictionary<string, object>;
            if (!hasChat || models == null || models.Count == 0) Put(Kind.Note, u == null && loading ? L.T("Loading…", "Lagi ngambil…") : L.T("No tokens used yet.", "Belum ada token yang kepakai."), "");
            else
            {
                double[] sum = new double[4]; string[] keys = { "inputTokens", "outputTokens", "cacheReadInputTokens", "cacheCreationInputTokens" }, names = { "Input", "Output", L.T("Read from cache", "Dibaca dari cache"), L.T("Written to cache", "Ditulis ke cache") };
                foreach (object m in models.Values) for (int i = 0; i < 4; i++) sum[i] += Math.Max(0, Num(m, keys[i]));
                for (int i = 0; i < 4; i++) Put(Kind.Pair, names[i], Count(sum[i]));
                double usd = Num(u, "session", "total_cost_usd"); if (usd >= 0) Put(Kind.Pair, L.T("Same work at API prices", "Setara harga API"), "$" + usd.ToString("0.00", CultureInfo.InvariantCulture) + (Json.S(u, "subscription_type") != null ? L.T(" (not a bill)", " (bukan tagihan)") : ""));
            }

            List<object> by = Json.L(u, "rate_limits", "seven_day_breakdown", "rows").FindAll(delegate(object r) { return Num(r, "percent") > 0; });
            if (by.Count > 0) { Put(Kind.Head, L.T("Weekly limit used for", "Limit mingguan kepakai buat"), ""); foreach (object r in by) Put(Kind.Pair, Json.S(r, "display_name"), Num(r, "percent").ToString("0") + "%"); }
        }

        static string PAi { get { return L.T("AI & permissions", "AI & izin"); } }
        static string PCat { get { return L.T("Cat", "Kucing"); } }
        static string PApp { get { return L.T("Meong app", "Aplikasi Meong"); } }
        static string PMore { get { return L.T("Advanced", "Lanjutan"); } }
        static string PMix { get { return L.T("Mix your own color", "Bikin warna sendiri"); } }
        static string Colors { get { return L.T("Background color", "Warna background"); } }
        static string PBack { get { return L.T("Doodle or image", "Gambar atau doodle"); } }
        public static string PLook { get { return L.T("Chat look", "Tampilan chat"); } }
        public static string PCard { get { return L.T("Cat card", "Kartu kucing"); } }
        static string PFacts { get { return L.T("What it knows about you", "Yang diingat soal lo"); } }
        static string PDiary { get { return L.T("Memories", "Kenangan"); } }
        static string Teach { get { return L.T("Teach it something", "Suruh ingat sesuatu"); } }
        const string LangRow = "Language / Bahasa"; // the same in both, so it can be found by someone who does not know the current one
        void Settings()
        {
            if (pick != null) Choices(); else if (page == PAi) AiPage(); else if (page == PCat) CatPage(); else if (page == PLook) LookPage(); else if (page == PMix) MixPage(); else if (page == PBack) BackPage(); else if (page == PCard) CardPage(); else if (page == PFacts) FactsPage(); else if (page == PDiary) DiaryPage(); else if (page == PApp) AppPage(); else if (page == PMore) MorePage(); else Home();
        }

        void Home()
        {
            CatCfg k = pet.Cfg; Put(Kind.Head, L.T("What do you want to change?", "Mau atur apa?"), "");
            Page("\uE82F", PAi, Cli.Label(k.Ai), k.Ai == "claude" ? L.T("Model, permissions, folder, language, account", "Model, izin, folder kerja, bahasa, akun") : L.T("Change AI, permissions, working folder", "Ganti AI, izin, folder kerja"));
            Page("\uE70F", PCat, k.Name, L.T("Name, color, size, add, remove", "Nama, warna, ukuran, tambah, hapus"));
            Page("\uEB51", PCard, "", L.T("Hunger, mood, feeding, memories", "Lapar, senang, kasih makan, kenangan"));
            Page("\uE790", PLook, "", L.T("Font size, transparency, color, doodle or image", "Ukuran font, transparansi, warna, doodle atau gambar"));
            Page("\uE770", PApp, Ver.Now, L.T("Updates, language, start with Windows, restart", "Update, bahasa, nyala bareng Windows, restart"));
            Page("\uE90F", PMore, "", k.Ai == "claude" ? L.T("For people who know Claude Code", "Buat yang udah biasa pakai Claude Code") : L.T("Open the AI in the terminal", "Buka AI-nya di terminal"));
        }

        void AiPage()
        {
            CatCfg k = pet.Cfg; bool cl = k.Ai == "claude"; Back(PAi, app.Pets.Count > 1 ? L.T("only for ", "khusus ") + k.Name : "");
            Act(L.T("AI to use", "Pakai AI"), Cli.Label(k.Ai), L.T("Changing it starts a new chat", "Kalau diganti, mulai obrolan baru"), delegate { return app.Ais(k); }, delegate(string v) { if (k.Ai == v) return; app.SetAi(pet, v); if (Closed) return; data.Clear(); Reload(); });
            if (cl)
            {
                Act("Model", chat.ModelName(), L.T("Smarter models use up your limit faster", "Makin pintar, makin cepat habis limitnya"), delegate { return chat.Models(false); }, delegate(string v) { chat.SetModel(v); note = Next; Reload(); });
                Act(L.T("Thinking depth", "Kedalaman mikir"), EffortName(k.Effort), L.T("Deeper means slower answers", "Makin dalam, makin lama jawabnya"), delegate
                {
                    List<Choice> l = chat.Efforts(); foreach (Choice o in l) { o.Desc = o.Id == "auto" ? k.Model == Auto.Id ? o.Desc : L.T("Adjusted to the model", "Disesuaiin sama modelnya") : o.Desc == "" ? o.Id : o.Desc + " · " + o.Id; o.Label = EffortName(o.Id); } return l;
                }, delegate(string v) { chat.SetEffort(v); note = Next; Reload(); });
            }
            if (!k.Ai.StartsWith("custom:")) Act(L.T("Permissions", "Izin"), pet.ModeText, L.T("What the AI may do on your PC", "Apa yang boleh AI lakuin di PC lo"), chat.Modes, delegate(string v) { chat.SetIzin(v); note = v == "all" ? L.T("The AI won't ask again in this chat.", "AI nggak bakal nanya lagi di obrolan ini.") : Next; Fill(); });
            Act(L.T("Working folder", "Folder kerja"), "", k.Folder, null, delegate { app.PickFolder(pet); if (!Closed) Reload(); });
            if (!cl) return;
            string lang = Json.S(Data("get_settings", "effective"), "language") ?? ""; bool ready = Data("get_settings", "effective") != null;
            Act(L.T("Answer language", "Bahasa jawaban"), ready ? lang == "" ? L.T("Same as yours", "Ikut bahasa lo") : lang : Wait, L.T("Also applies to Claude in the terminal", "Berlaku juga buat Claude di terminal"), delegate
            {
                List<Choice> l = new List<Choice>(); l.Add(new Choice("default", L.T("Same as yours", "Ikut bahasa lo"), "", lang == ""));
                foreach (string v in new string[] { "Bahasa Indonesia", "English" }) l.Add(new Choice(v, v, "", lang == v));
                if (lang != "" && !l.Exists(delegate(Choice x) { return x.On; })) l.Add(new Choice(lang, lang, "", true));
                return l;
            }, ready ? delegate(string v) { Set("language", v); } : (Action<string>)null);
            CliInfo i = Catalog.Get(k); Act(L.T("Account", "Akun"), "", i == null ? L.T("Log in or switch account in the terminal", "Login atau ganti akun lewat terminal") : i.Account == null ? L.T("Not logged in. Click to log in with the terminal", "Belum login. Klik buat login lewat terminal") : i.Account + L.T(" · click to switch", " · klik buat ganti"), null, delegate { Go(delegate { chat.Login(); }); });
        }

        void CatPage()
        {
            CatCfg k = pet.Cfg; Back(PCat, k.Name);
            Act(L.T("Name", "Nama"), k.Name, L.T("Click, type a new name, then Enter", "Klik, ketik nama baru, terus Enter"), null, delegate { Type(L.T("Name", "Nama"), k.Name, 24, false, delegate(string v) { string e = app.Rename(pet, v); if (e == null) note = L.T("The name is now ", "Sekarang namanya ") + k.Name + "."; return e; }); });
            Act(L.T("Color", "Warna"), Palette.Get(k.Color).Name, "", delegate { return App.Colors(k); }, delegate(string v) { app.SetColor(pet, v); Fill(); }).Dot = Palette.Get(k.Color).C[2];
            Slider(L.T("Size (all cats)", "Ukuran (semua kucing)"), Config.MinScale * 10, Config.MaxScale * 10, "x", delegate { return (int)Math.Round(app.Cfg.Scale * 10); }, delegate(int v) { app.SetScale(v / 10.0, drag != null); }).Per = 10;
            Toggle(L.T("Stay put", "Diam di tempat"), L.T("Doesn't wander around", "Nggak jalan-jalan sendiri"), k.Stay, delegate { app.FlipStay(pet); });
            Toggle(L.T("Hide all cats", "Sembunyiin semua kucing"), L.T("Chat still works from the Meong icon by the clock", "Chat tetap bisa dari ikon Meong di dekat jam"), app.Cfg.HideCats, delegate { app.HideCats(!app.Cfg.HideCats); });
            bool all = App.Adds().Count == 0; Act(AddRow, app.Pets.Count + L.T(" of ", " dari ") + App.MaxCats, all ? L.T("All cats are here", "Semua kucing udah di sini") : L.T("Up to 5, always the same cats", "Maksimal 5, kucingnya itu-itu aja"), all ? (Func<List<Choice>>)null : App.Adds, all ? (Action<string>)null : delegate(string v)
            {
                if (v == "new") { Go(delegate { app.Add(v, pet); }); return; } note = app.Add(v, pet) ?? L.T("It's back.", "Udah balik."); Fill();
            });
            if (app.Pets.Count > 1) Act(L.T("Remove ", "Hapus ") + k.Name, "", L.T("Asks first, and it can be called back", "Ditanya dulu, dan bisa dipanggil balik"), null, delegate { app.Ui.Post(delegate { app.AskRemove(pet); }, null); }).Hot = true;
        }

        static string AddRow { get { return L.T("Add a cat", "Tambah kucing"); } }
        /// <summary>Straight to typing the name of this cat.</summary>
        public void Name1() { string n = L.T("Name", "Nama"); Open(PCat, null, n); Pick(lines.FindIndex(delegate(Line l) { return l.Left == n; })); }
        /// <summary>Straight to who can come.</summary>
        public void Add1() { Open(PCat, null, AddRow); Pick(lines.FindIndex(delegate(Line l) { return l.Left == AddRow; })); }

        // ---------------------------------------------------------------- the card of the cat: how it feels and what it remembers
        readonly System.Windows.Forms.Timer beat = new System.Windows.Forms.Timer(); string felt;
        string Feel() { Life l = pet.Life; l.Sync(); return Math.Round(l.Full) + "|" + Math.Round(l.Fun) + "|" + Math.Round(l.Love) + "|" + l.Rank + "|" + l.Days + "|" + l.KnowsFav + "|" + l.Facts.Count + "|" + l.Diary.Count + "|" + app.Pets.Count; }
        /// <summary>Keeps the card up to date while the cat eats, plays or gets hungry.</summary>
        void Beat() { if (!Closed && tab == 2 && pick == null && (page == PCard && Feel() != felt || page == PApp && News != news)) Fill(); }
        string news; static string News { get { return Updater.Title + Updater.Value + Updater.Tell; } } // the update row, while it checks and downloads

        void CardPage()
        {
            CatCfg k = pet.Cfg; Life l = pet.Life; felt = Feel(); Back(PCard, k.Name);
            Meter(L.T("Fullness", "Kenyang"), Math.Round(l.Full), "", l.Hungry); Meter(L.T("Happiness", "Senang"), Math.Round(l.Fun), "", l.Fun < 25); Meter(L.T("Affection", "Sayang"), Math.Round(l.Love), "", false);
            Put(Kind.Pair, L.T("Bond", "Hubungan"), l.RankName + L.T(" · day ", " · hari ke-") + l.Days); Put(Kind.Pair, L.T("Favorite food", "Makanan favorit"), l.KnowsFav ? l.Fav.Name : L.T("unknown, try them all", "belum ketahuan, cobain semua"));
            Act(L.T("Feed", "Kasih makan"), "", "", delegate { List<Choice> o = new List<Choice>(); foreach (Food f in Food.All) o.Add(new Choice(f.Id, Care.Label(l, f), "", false)); return o; },
                delegate(string v) { Food f = Food.Get(v); note = pet.Feed(f) ?? k.Name + L.T(" is heading for the ", " nyamperin ") + f.Name.ToLowerInvariant() + "."; Fill(); });
            Act(L.T("Throw the ball", "Lempar bola"), "", "", null, delegate { Go(delegate { app.ThrowBall(pet); }); });
            Act(L.T("Take out the feather wand", "Keluarin bulu kucing"), "", "", null, delegate { Go(delegate { app.TakeWand(pet); }); });
            if (app.Pets.Count > 1) Act(L.T("Play with another cat", "Main bareng kucing lain"), "", "", delegate { return Care.Friends(app, pet); }, delegate(string v) { Go(delegate { string e = Care.Together(app, pet, v); if (e != null) chat.Info(e); }); });
            Act(PFacts, l.Facts.Count.ToString(), "", null, delegate { Open(PFacts, null, null); }); Act(PDiary, "", "", null, delegate { Open(PDiary, null, null); });
        }

        void FactsPage()
        {
            Life l = pet.Life; Back(PFacts, l.Facts.Count + L.T(" of ", " dari ") + Life.MaxFacts);
            Act(Teach, "", L.T("Click, type, then Enter", "Klik, ketik, terus Enter"), null, delegate { Type(Teach, "", Life.MaxFact, true, delegate(string v) { string e = l.Learn(v); if (e == null) note = L.T("OK, ", "Oke, ") + pet.Cfg.Name + L.T(" will remember that.", " bakal ingat itu."); return e; }); });
            Put(Kind.Note, l.Facts.Count == 0 ? L.T("Nothing remembered yet. What you write here is also told to the AI.", "Belum ada yang diingat. Yang lo tulis di sini ikut dikasih tahu ke AI-nya.") : L.T("This is also told to the AI. Click one to read all of it or to forget it.", "Ini ikut dikasih tahu ke AI-nya. Klik satu buat baca lengkap atau ngelupain."), "");
            for (int i = l.Facts.Count - 1; i >= 0; i--)
            {
                string f = l.Facts[i]; Act(f, "", "", delegate { List<Choice> o = new List<Choice>(); o.Add(new Choice("x", L.T("Forget this", "Lupain ini"), pet.Cfg.Name + L.T(" and the AI won't remember it anymore", " dan AI-nya nggak bakal inget lagi"), false)); return o; },
                    delegate { l.Forget(l.Facts.IndexOf(f)); note = L.T("Forgotten.", "Udah dilupain."); Fill(); }).Long = f;
            }
        }

        void DiaryPage()
        {
            Life l = pet.Life; Back(PDiary, pet.Cfg.Name); Put(Kind.Note, L.T("Meals: " + l.Meals + " · ball: " + l.Balls + " · feathers: " + l.Feathers + " · petted: " + l.Pets + " · chats: " + l.Chats + " · with other cats: " + l.Plays, "Makan " + l.Meals + "x · bola " + l.Balls + "x · bulu " + l.Feathers + "x · dielus " + l.Pets + "x · ngobrol " + l.Chats + "x · main bareng kucing lain " + l.Plays + "x") + (l.Parent == "" ? "" : L.T("\nYounger sibling of ", "\nAdiknya ") + l.Parent), "");
            for (int i = l.Diary.Count - 1; i >= 0; i--) { if (i == l.Diary.Count - 1 || l.Diary[i][0] != l.Diary[i + 1][0]) Put(Kind.Head, l.Diary[i][0], ""); Put(Kind.Note, Life.Tell(l.Diary[i][1]), ""); }
        }

        // ---------------------------------------------------------------- how the chat looks
        static readonly int[] Presets = { 0xFFFFFF, 0xFFE3EC, 0xE3F0FF, 0xE2F5E4, 0x1B1F2A, 0x14342B, 0x3A1F3D, 0x000000 };
        static string[] Names { get { return L.En ? NamesEn : NamesId; } }
        static readonly string[] NamesEn = { "Same as Windows", "White", "Pink", "Light blue", "Light green", "Dark blue", "Dark green", "Dark purple", "Black", "Your own" };
        static readonly string[] NamesId = { "Ikut Windows", "Putih", "Pink", "Biru muda", "Hijau muda", "Biru gelap", "Hijau gelap", "Ungu gelap", "Hitam", "Bikinan sendiri" };
        readonly System.Windows.Forms.Timer wait = new System.Windows.Forms.Timer(); int hue, sat, val; Line drag; Rectangle dragIn; Bitmap show; string shown;

        void LookPage()
        {
            Config g = app.Cfg; bool has = g.ChatImage != "", drawn = g.ChatDoodle != ""; Back(PLook, L.T("for all cats", "buat semua kucing")); Put(Kind.Show, L.T("Sample of the chat", "Contoh chat"), "");
            Slider(L.T("Font size", "Ukuran font"), Config.MinFont, Config.MaxFont, " pt", delegate { return g.ChatFont; }, delegate(int v) { g.ChatFont = v; });
            Slider(L.T("Transparency", "Transparansi"), 0, 100 - Config.MinOpacity, "%", delegate { return 100 - g.Opacity; }, delegate(int v) { g.Opacity = 100 - v; });
            Line dots = Put(Kind.Dots, Colors, Names[DotAt]); dots.Run = delegate { Open(PMix, null, null); };
            Act(PBack, drawn ? Doodle.Name(g.ChatDoodle) : has ? L.T("image", "gambar") : L.T("none yet", "belum ada"), L.T("Ready-made doodles, or an image from your PC", "Doodle siap pakai, atau gambar dari PC lo"), null, delegate { Open(PBack, null, null); });
            if (has || drawn) Clear(drawn);
            if (has && !drawn) Slider(L.T("Image blur", "Blur gambar"), 0, 100, "%", delegate { return g.ImageBlur; }, delegate(int v) { g.ImageBlur = v; });
            if (has || drawn) Slider(L.T("Field behind the text", "Alas teks"), 0, 100, "%", delegate { return g.TextPlate; }, delegate(int v) { g.TextPlate = v; });
            Act(L.T("Reset", "Balikin ke awal"), "", L.T("Default font size, color, image and transparency", "Ukuran font, warna, gambar, dan transparansi bawaan"), null, delegate { Wallpaper.Remove(g); g.ChatDoodle = ""; g.ChatColor = -1; g.ChatFont = Config.DefaultFont; g.Opacity = 100; g.ImageClear = Config.DefaultClear; g.ImageBlur = 0; g.TextPlate = Config.DefaultPlate; Now(); Fill(); });
        }

        /// <summary>What is behind the chat: a doodle or the user's own image.</summary>
        void BackPage()
        {
            Config g = app.Cfg; bool has = g.ChatImage != "", drawn = g.ChatDoodle != ""; Back(PBack, ""); Put(Kind.Show, L.T("Sample of the chat", "Contoh chat"), "");
            Line tiles = Put(Kind.Tiles, "Doodle", Doodle.Name(g.ChatDoodle)); tiles.Run = delegate { PickTile((TileAt + 1) % (Doodle.Ids.Length + 1)); };
            if (drawn) Clear(true);
            Act(has ? L.T("Change image", "Ganti gambar") : L.T("Choose an image", "Pilih gambar"), has && drawn ? L.T("behind the doodle", "ketutup doodle") : "", has ? L.T("Choose another image from your PC", "Pilih gambar lain dari PC lo") : L.T("From your PC", "Dari PC lo"), null, delegate { PickImage(); });
            if (has) Act(L.T("Remove image", "Hapus gambar"), "", drawn ? L.T("The doodle stays", "Doodle-nya tetap ada") : L.T("Back to the background color", "Balik ke warna background"), null, delegate { Wallpaper.Remove(g); Now(); Fill(); });
        }
        void Clear(bool drawn) { Slider(drawn ? L.T("Doodle visibility", "Kejelasan doodle") : L.T("Image visibility", "Kejelasan gambar"), 10, 100, "%", delegate { return app.Cfg.ImageClear; }, delegate(int v) { app.Cfg.ImageClear = v; }); }

        void MixPage()
        {
            Back(PMix, ""); Put(Kind.Show, L.T("Sample of the chat", "Contoh chat"), ""); Action mix = delegate { app.Cfg.ChatColor = Theme.Hsv(hue, sat, val); };
            Slider(L.T("Color", "Warna"), 0, 359, null, delegate { return hue; }, delegate(int v) { hue = v; mix(); }).Ramp = delegate(int v) { return Theme.Hsv(v, 100, 100); };
            Slider(L.T("Saturation", "Kepekatan"), 0, 100, "%", delegate { return sat; }, delegate(int v) { sat = v; mix(); }).Ramp = delegate(int v) { return Theme.Hsv(hue, v, Math.Max(40, val)); };
            Slider(L.T("Brightness", "Terang"), 0, 100, "%", delegate { return val; }, delegate(int v) { val = v; mix(); }).Ramp = delegate(int v) { return Theme.Hsv(hue, sat, v); };
        }

        Line Slider(string left, int min, int max, string unit, Func<int> now, Action<int> set) { Line l = Put(Kind.Slide, left, ""); l.Min = min; l.Max = max; l.Unit = unit; l.Now = now; l.Set = set; return l; }
        /// <summary>Saves and shows the new look. Sliders fire for every step, so theirs goes through the timer.</summary>
        void Now() { wait.Stop(); app.Cfg.Save(); app.Relook(); }
        void Slide(Line l, int v)
        {
            v = Math.Max(l.Min, Math.Min(l.Max, v)); if (v == l.Now()) return;
            l.Set(v); note = null; list.Invalidate(); if (!wait.Enabled) wait.Start();
        }
        int DotAt { get { int c = app.Cfg.ChatColor, i = Array.IndexOf(Presets, c); return c < 0 ? 0 : i >= 0 ? i + 1 : Presets.Length + 1; } }
        void PickDot(int n) { if (n > Presets.Length) { Open(PMix, null, null); return; } app.Cfg.ChatColor = n == 0 ? -1 : Presets[n - 1]; Now(); Fill(); }
        int TileAt { get { return Array.IndexOf(Doodle.Ids, app.Cfg.ChatDoodle) + 1; } } // 0 = none
        void PickTile(int n) { if (n < 0 || n > Doodle.Ids.Length || n == TileAt) return; app.Cfg.ChatDoodle = n == 0 ? "" : Doodle.Ids[n - 1]; Now(); Fill(); }
        void PickImage()
        {
            string file = null;
            chat.Hold(delegate { using (OpenFileDialog d = new OpenFileDialog()) { d.Title = L.T("Choose a background image", "Pilih gambar background"); d.Filter = L.T("Images", "Gambar") + "|*.png;*.jpg;*.jpeg;*.bmp;*.gif"; if (d.ShowDialog(chat) == DialogResult.OK) file = d.FileName; } });
            if (file != null && !Closed) UseImage(file);
        }
        void UseImage(string file) { try { Wallpaper.Import(app.Cfg, file); app.Cfg.ChatDoodle = ""; note = null; Now(); } catch (Exception e) { note = e.Message; } Fill(); }

        bool Down(Point p)
        {
            int i = list.IndexFromPoint(p); if (i < 0 || i >= lines.Count) return false;
            Line l = lines[i]; Rectangle r = list.GetItemRectangle(i); if ((l.Kind != Kind.Slide && l.Kind != Kind.Dots && l.Kind != Kind.Tiles) || !r.Contains(p)) return false;
            list.SelectedIndex = i;
            if (l.Kind == Kind.Slide) { drag = l; dragIn = r; Drag(p); }
            else if (l.Kind == Kind.Tiles) { for (int n = 0; n <= Doodle.Ids.Length; n++) if (Rectangle.Inflate(Tile(r, n), S(2), S(6)).Contains(p)) { PickTile(n); break; } }
            else for (int n = 0; n < Names.Length; n++) if (Rectangle.Inflate(Dot(r, n), S(6), S(8)).Contains(p)) { PickDot(n); break; }
            return true;
        }
        void Drag(Point p) { if (drag == null) return; Rectangle t = Track(dragIn); Slide(drag, drag.Min + (int)Math.Round((p.X - t.X) * (double)(drag.Max - drag.Min) / t.Width)); }
        static Rectangle Track(Rectangle row) { return new Rectangle(row.X + S(24), row.Y + S(30), row.Width - S(48), S(6)); }
        /// <summary>The button of a doodle; 0 = none.</summary>
        public static Rectangle Tile(Rectangle row, int n) { int all = Doodle.Ids.Length + 1, w = Math.Min(S(56), (row.Width - S(28)) / all), d = Math.Min(S(42), w - S(6)); return new Rectangle(row.X + S(14) + n * w + (w - d) / 2, row.Y + S(28) + (S(42) - d) / 2, d, d); }
        static Rectangle Dot(Rectangle row, int n) { int w = (row.Width - S(28)) / Names.Length; return new Rectangle(row.X + S(14) + n * w + (w - S(24)) / 2, row.Y + S(31), S(24), S(24)); }

        void AppPage()
        {
            Back(PApp, "");
            Act(LangRow, L.En ? "English" : "Bahasa Indonesia", L.T("Menus and messages of Meong, not the AI's answers", "Menu dan pesan Meong, bukan jawaban AI-nya"), ChatForm.Langs, delegate(string v) { app.SetLang(v == "en"); Open(PApp, null, LangRow); });
            Toggle(L.T("Start with Windows", "Nyala bareng Windows"), L.T("Meong opens by itself when the PC starts", "Meong kebuka sendiri pas PC dinyalain"), App.AutoStart, delegate { App.AutoStart = !App.AutoStart; });
            Toggle(L.T("Hide during fullscreen apps", "Ngumpet pas ada app fullscreen"), L.T("So it stays out of the way of videos and games", "Biar nggak ganggu pas nonton atau main game"), app.Cfg.HideFullscreen, app.FlipFullscreen);
            Act(Updater.Title, Updater.Value, Updater.Tell, null, delegate { Updater.Click(app.Ui, app.AskUpdate); if (!Closed) Fill(); }); news = News;
            Act("Restart Meong", "", L.T("All cats close, then open again by themselves", "Semua kucing ditutup, terus kebuka lagi sendiri"), null, delegate { app.Ui.Post(delegate { app.AskRestart(); }, null); });
            Act(L.T("Close Meong", "Tutup Meong"), "", L.T("All cats close too", "Semua kucing ikut ketutup"), null, delegate { app.Ui.Post(delegate { app.AskQuit(); }, null); });
            Put(Kind.Pair, L.T("Meong version", "Versi Meong"), Ver.Now);
        }

        void MorePage()
        {
            CatCfg k = pet.Cfg; Back(PMore, "");
            if (k.Ai == "claude")
            {
                object s = Data("get_settings", "effective"); bool ready = s != null; CliInfo i = Catalog.Get(k); string style = Json.S(s, "outputStyle") ?? "default";
                bool auto = Json.B(Data("get_context_usage"), "isAutoCompactEnabled", Json.B(s, "autoCompactEnabled", true));
                Toggle(L.T("Sync to the Claude app", "Sinkron ke app Claude"), L.T("Claude chats also at claude.ai/code", "Obrolan Claude juga ada di claude.ai/code"), app.Cfg.Sync, delegate { note = chat.FlipSync(); });
                if (ready) Toggle(L.T("Shorten long chats", "Ringkas obrolan panjang"), L.T("Auto-compact. Also applies in the terminal", "Auto-compact. Berlaku juga di terminal"), auto, delegate { Set("autoCompact", auto ? "false" : "true"); });
                else Act(L.T("Shorten long chats", "Ringkas obrolan panjang"), Wait, L.T("Auto-compact. Also applies in the terminal", "Auto-compact. Berlaku juga di terminal"), null, null);
                Act(L.T("Answer style", "Gaya jawaban"), ready ? style : Wait, L.T("Output style, only for this working folder", "Output style, khusus folder kerja ini"), delegate
                {
                    List<Choice> l = new List<Choice>(); foreach (string v in i != null && i.Styles.Count > 0 ? i.Styles : new List<string>(new string[] { "default" })) l.Add(new Choice(v, v, "", v == style)); return l;
                }, ready ? delegate(string v) { Set("outputStyle", v); } : (Action<string>)null);
            }
            Act(L.T("Open in the terminal", "Buka di terminal"), "", pet.S.Id != null ? L.T("Continue this chat there", "Lanjutin obrolan ini di sana") : L.T("To log in or use the AI directly", "Buat login atau pakai AI-nya langsung"), null, delegate { Go(delegate { chat.Terminal(pet.S.Id); }); });
        }

        /// <summary>The choices of one row, in the panel itself so that there is room to explain them.</summary>
        void Choices()
        {
            Line from = pick; Back(from.Long != null ? L.T("This memory", "Ingatan ini") : from.Left, ""); if (from.Long != null || from.Small != "") Put(Kind.Note, from.Long ?? from.Small + ".", "");
            foreach (Choice c0 in from.Options())
            {
                Choice c = c0; Line l = Put(Kind.Opt, c.Label.Length > 0 ? char.ToUpper(c.Label[0]) + c.Label.Substring(1) : c.Id, c.On ? L.T("selected", "dipilih") : ""); l.Small = Flat(c.Desc); l.On = c.On; l.Dot = c.Dot; l.Hot = c.Id == "all";
                if (!c.Off) l.Run = delegate { Open(page, null, from.Left); Do(from, c.Id); if (!Closed) Mark(from.Left); };
            }
        }

        static string Next { get { return L.T("Saved. Used from the next message on.", "Kesimpen. Kepakai mulai pesan berikutnya."); } }
        static string EffortName(string e) { return e == "" || e == "auto" ? L.T("Automatic", "Otomatis") : e == "low" ? L.T("Light", "Ringan") : e == "medium" ? L.T("Medium", "Sedang") : e == "high" ? L.T("Deep", "Dalam") : e == "xhigh" ? L.T("Deeper", "Lebih dalam") : e == "max" ? L.T("Maximum", "Maksimal") : e; }

        Func<string, string> typed;
        /// <summary>Types a value right in its row. save returns null when it worked, otherwise what is wrong.</summary>
        void Type(string row, string text, int max, bool wide, Func<string, string> save)
        {
            int i = lines.FindIndex(delegate(Line l) { return l.Left == row; }); if (i < 0) return;
            Rectangle r = list.GetItemRectangle(i); int w = wide ? r.Width - S(28) : S(180); typed = save; edit.MaxLength = max; edit.Text = text; edit.AccessibleName = row; edit.SetBounds(r.Right - S(14) - w, r.Y + (r.Height - edit.Height) / 2, w, edit.Height);
            wideEdit = wide; Blank(); list.Invalidate(r);
            edit.Visible = true; edit.Focus(); edit.SelectAll(); foot.ForeColor = th.Dim; foot.Text = L.T("Enter saves · Esc cancels", "Enter simpan · Esc batal");
        }
        bool wideEdit;
        /// <summary>The box takes the place of what was in its row, also when the page is filled again while the user types.</summary>
        void Blank() { Line l = lines.Find(delegate(Line x) { return x.Left == edit.AccessibleName; }); if (l == null) return; l.Right = ""; if (wideEdit) l.Left = l.Small = ""; }
        void Commit() { string e = typed(edit.Text); if (e != null) { foot.ForeColor = th.Error; foot.Text = e; return; } list.Focus(); Fill(); }

        Line Page(string icon, string left, string right, string small) { Line l = Put(Kind.Page, left, right); l.Icon = icon; l.Small = small; l.Run = delegate { Open(left, null, null); }; return l; }
        void Back(string title, string right) { Line l = Put(Kind.Back, title, right); l.Small = L.T("back", "balik"); l.Run = delegate { Up(); }; }
        Line Act(string left, string right, string small, Func<List<Choice>> options, Action<string> run) { Line l = Put(Kind.Act, left, right); l.Small = Flat(small); l.Options = options; l.Run = run; return l; }
        void Toggle(string left, string small, bool on, Action flip) { Line l = Act(left, OnOff(on), small, null, delegate { flip(); if (!Closed) Fill(); }); l.Switch = true; l.On = on; }
        void Meter(string left, double pct, string small, bool hot) { Line l = Put(Kind.Bar, left, pct.ToString(pct > 0 && pct < 1 ? "0.0" : "0", CultureInfo.InvariantCulture) + "%"); l.Pct = pct; l.Small = small; l.Hot = hot; }
        void Go(Action a) { Close(); app.Ui.Post(delegate { if (!chat.IsDisposed) a(); }, null); } // for what needs the conversation itself

        static string OnOff(bool on) { return on ? L.T("on", "nyala") : L.T("off", "mati"); }
        public static double Num(object o, params string[] path) { JNum v = Json.Get(o, path) as JNum; double d; return v != null && double.TryParse(v.Raw, NumberStyles.Float, CultureInfo.InvariantCulture, out d) ? d : -1; }
        public static string Count(double n) { return n.ToString("#,0", CultureInfo.InvariantCulture).Replace(',', L.En ? ',' : '.'); }
        static string Category(string id, string name)
        {
            return id == "system_prompt" ? L.T("System prompt", "Prompt sistem") : id == "system_tools" ? L.T("Built-in tools", "Tool bawaan") : id == "mcp_tools" ? L.T("MCP tools", "Tool MCP") : id == "memory_files" ? L.T("Memory files", "File memori") : id == "messages" ? L.T("Messages", "Isi obrolan") : id == "skills" ? L.T("Skills", "Skill") : name ?? id;
        }
        public static string Reset(string iso)
        {
            DateTime at; if (!DateTime.TryParse(iso, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out at)) return "";
            TimeSpan t = at - DateTime.UtcNow; DateTime w = at.ToLocalTime(); if (t.TotalMinutes < 1) return L.T("Resets any moment", "Reset sebentar lagi");
            if (L.En) return "Resets " + (w.Date == DateTime.Today ? "" : w.ToString("ddd ", CultureInfo.InvariantCulture)) + w.ToString("HH:mm", CultureInfo.InvariantCulture)
                + " (in " + (t.TotalDays >= 1 ? (int)t.TotalDays + "d " + t.Hours + "h" : t.TotalHours >= 1 ? (int)t.TotalHours + "h " + t.Minutes + "m" : (int)t.TotalMinutes + "m") + ")";
            string[] day = { "Minggu", "Senin", "Selasa", "Rabu", "Kamis", "Jumat", "Sabtu" };
            return "Reset " + (w.Date == DateTime.Today ? "" : day[(int)w.DayOfWeek] + " ") + w.ToString("HH.mm", CultureInfo.InvariantCulture)
                + " (" + (t.TotalDays >= 1 ? (int)t.TotalDays + " hari " + t.Hours + " jam" : t.TotalHours >= 1 ? (int)t.TotalHours + " jam " + t.Minutes + " mnt" : (int)t.TotalMinutes + " mnt") + " lagi)";
        }

        void Pick(int i)
        {
            edit.Visible = false; if (i < 0 || i >= lines.Count || !lines[i].Can || lines[i].Run == null) return;
            Line l = lines[i]; if (l.Options != null) { Open(page, l, null); return; }
            note = null; Do(l, null);
        }
        void Do(Line l, string v) { try { l.Run(v); } catch (Exception e) { App.Log(e); note = e.Message; if (!Closed) Fill(); } }

        // ---------------------------------------------------------------- drawing
        const TextFormatFlags Wrap = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.PreserveGraphicsTranslateTransform; // the off-screen buffer is shifted, and text would not follow without this
        void Measure(object s, MeasureItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= lines.Count) return; Line l = lines[e.Index];
            e.ItemHeight = l.Kind == Kind.Head ? S(34) : l.Kind == Kind.Bar ? S(l.Small == "" ? 36 : 56) : l.Kind == Kind.Page ? S(56) : l.Kind == Kind.Act ? S(l.Small == "" ? 34 : 46) : l.Kind == Kind.Back ? S(40) : l.Kind == Kind.Slide ? S(48) : l.Kind == Kind.Dots ? S(64) : l.Kind == Kind.Tiles ? S(78) : l.Kind == Kind.Show ? S(82) : l.Kind == Kind.Opt ? S(l.Small == "" ? 34 : 46)
                : l.Kind == Kind.Note ? Math.Min(250, TextRenderer.MeasureText(e.Graphics, l.Left, Font, new Size(list.Width - S(46), 1000), Wrap).Height + S(6)) : S(23);
        }

        const TextFormatFlags One = TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter | TextFormatFlags.PreserveGraphicsTranslateTransform;
        void Draw(object s, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= lines.Count || e.Bounds.Width <= 0 || e.Bounds.Height <= 0) return;
            Line l = lines[e.Index]; bool sel = l.Can && (e.State & DrawItemState.Selected) != 0;
            using (BufferedGraphics b = BufferedGraphicsManager.Current.Allocate(e.Graphics, e.Bounds)) // in one go, or the highlight flickers under the mouse
            {
                using (SolidBrush back = new SolidBrush(th.Bg)) b.Graphics.FillRectangle(back, e.Bounds);
                if (l.Kind == Kind.Slide) DrawSlide(b.Graphics, e.Bounds, l, sel); else if (l.Kind == Kind.Dots) DrawDots(b.Graphics, e.Bounds, l, sel); else if (l.Kind == Kind.Tiles) DrawTiles(b.Graphics, e.Bounds, l, sel); else if (l.Kind == Kind.Show) DrawShow(b.Graphics, e.Bounds);
                else if (l.Can) DrawAct(b.Graphics, e.Bounds, l, sel); else DrawInfo(b.Graphics, e.Bounds, l);
                b.Render();
            }
        }

        static GraphicsPath Round(Rectangle r, int d)
        {
            GraphicsPath p = new GraphicsPath(); p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure(); return p;
        }
        public static void Pill(Graphics g, Rectangle r, int d, Color c, bool fill)
        {
            using (GraphicsPath p = Round(r, d))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                if (fill) using (SolidBrush b = new SolidBrush(c)) g.FillPath(b, p); else using (Pen n = new Pen(c, Math.Max(1f, S(3) / 2f))) g.DrawPath(n, p);
                g.SmoothingMode = SmoothingMode.Default;
            }
        }

        static Color Rgb(int v) { return Color.FromArgb(255, Color.FromArgb(v)); }
        void Caption(Graphics g, Rectangle b, string left, string right, bool sel)
        {
            if (sel) Pill(g, new Rectangle(b.X + S(5), b.Y + S(1), b.Width - S(10), b.Height - S(3)), S(10), th.Border, true);
            Rectangle r = new Rectangle(b.X + S(14), b.Y + S(4), b.Width - S(28), S(20));
            TextRenderer.DrawText(g, left, Font, r, th.Text, One); TextRenderer.DrawText(g, right, Font, r, th.Accent, One | TextFormatFlags.Right);
        }

        void DrawSlide(Graphics g, Rectangle b, Line l, bool sel)
        {
            int v = l.Now(); Caption(g, b, l.Left, l.Unit == null ? "" : l.Shown, sel); Rectangle t = Track(b); int x = t.X + (int)Math.Round((v - l.Min) * (double)t.Width / (l.Max - l.Min));
            if (l.Ramp == null) { Pill(g, t, t.Height, sel ? th.Bg : th.Border, true); if (x - t.X > t.Height) Pill(g, new Rectangle(t.X, t.Y, x - t.X, t.Height), t.Height, th.Accent, true); }
            else
            {
                t.Inflate(0, S(1)); ColorBlend c = new ColorBlend(13); for (int i = 0; i < 13; i++) { c.Positions[i] = i / 12f; c.Colors[i] = Rgb(l.Ramp(l.Min + (l.Max - l.Min) * i / 12)); }
                using (LinearGradientBrush n = new LinearGradientBrush(Rectangle.Inflate(t, 1, 1), Color.Black, Color.White, 0f)) using (GraphicsPath p = Round(t, t.Height)) { n.InterpolationColors = c; g.SmoothingMode = SmoothingMode.AntiAlias; g.FillPath(n, p); g.SmoothingMode = SmoothingMode.Default; }
                Pill(g, t, t.Height, th.Dim, false);
            }
            Rectangle k = new Rectangle(x - S(8), t.Y + t.Height / 2 - S(8), S(16), S(16)); Pill(g, k, k.Width, th.Text, true); k.Inflate(-S(3), -S(3)); Pill(g, k, k.Width, l.Ramp == null ? th.Accent : Rgb(l.Ramp(v)), true);
        }

        void DrawDots(Graphics g, Rectangle b, Line l, bool sel)
        {
            Caption(g, b, l.Left, l.Right, sel); int at = DotAt;
            for (int n = 0; n < Names.Length; n++)
            {
                Rectangle r = Dot(b, n); bool own = n == Names.Length - 1; int rgb = n == 0 ? 0xFFFBF5 : own ? app.Cfg.ChatColor : Presets[n - 1];
                Pill(g, r, r.Width, own && at != n ? th.Panel : Rgb(rgb), true); g.SmoothingMode = SmoothingMode.AntiAlias;
                if (n == 0) using (SolidBrush d = new SolidBrush(Rgb(0x211D20))) g.FillPie(d, r, -45, 180); // light and dark
                g.SmoothingMode = SmoothingMode.Default; Pill(g, r, r.Width, th.Dim, false);
                if (own && at != n) TextRenderer.DrawText(g, "\uE710", signs, r, th.Text, One | TextFormatFlags.HorizontalCenter);
                if (n == at) { r.Inflate(S(3), S(3)); Pill(g, r, r.Width, th.Accent, false); }
            }
        }

        void DrawTiles(Graphics g, Rectangle b, Line l, bool sel)
        {
            Caption(g, b, l.Left, l.Right, sel); int at = TileAt;
            for (int n = 0; n <= Doodle.Ids.Length; n++)
            {
                Rectangle r = Tile(b, n); Pill(g, r, S(12), th.Panel, true); Pill(g, r, S(12), n == at ? th.Accent : th.Border, false);
                if (n == at) { Rectangle o = Rectangle.Inflate(r, -1, -1); Pill(g, o, S(12), th.Accent, false); }
                if (n == 0) TextRenderer.DrawText(g, "\uE711", signs, r, th.Dim, One | TextFormatFlags.HorizontalCenter); else { int d = r.Width / 6; Doodle.Icon(g, Doodle.Ids[n - 1], Rectangle.Inflate(r, -d, -d), n == at ? th.Accent : th.Text); }
            }
        }

        /// <summary>A small sample of the chat, because the real one is covered while its look is being set.</summary>
        Fonts sample;
        void DrawShow(Graphics g, Rectangle b)
        {
            Config c = app.Cfg; Theme t = Theme.For(c); Rectangle r = new Rectangle(b.X + S(14), b.Y + S(3), b.Width - S(28), b.Height - S(9)); Bitmap img = Wallpaper.Get(c);
            using (GraphicsPath p = Round(r, S(12)))
            {
                g.SetClip(p); using (SolidBrush n = new SolidBrush(t.Bg)) g.FillRectangle(n, r);
                if (img != null)
                {
                    string key = c.ChatDoodle + Theme.Base(c).ToArgb() + "|" + c.ChatImage + c.ImageClear + "|" + c.ImageBlur + "|" + c.ChatColor; if (key != shown) { if (show != null) show.Dispose(); show = Wallpaper.Behind(c, img, r.Size); shown = key; }
                    g.DrawImage(show, r);
                }
                g.ResetClip();
            }
            Pill(g, r, S(12), t.Border, false); if (sample == null || sample.Pt != c.ChatFont) sample = new Fonts(c.ChatFont);
            Font[] f = { sample.Bold, sample.Text, sample.Small }; string[] s = { L.T("Meong, can you help me?", "Meong, bantuin gw dong"), L.T("Sure! What do you need?", "Siap! Mau dibantu apa?"), L.T("A sample of how your chat will look", "Contoh, nanti chat lo kelihatannya gini") }; Color[] k = { t.Accent, t.Text, t.Dim };
            int rows = 1, y = f[0].Height; while (rows < 3 && y + f[rows].Height <= r.Height - S(4)) y += f[rows++].Height; // a big font shows fewer lines
            int tall = y; y = r.Y + (r.Height - y) / 2; if (img != null && c.TextPlate > 0) Pill(g, new Rectangle(r.X + S(5), y - S(2), r.Width - S(10), tall + S(4)), S(8), t.Plate(c.TextPlate), true);
            for (int i = 0; i < rows; i++) { TextRenderer.DrawText(g, s[i], f[i], new Rectangle(r.X + S(10), y, r.Width - S(20), f[i].Height), k[i], One); y += f[i].Height; }
        }

        /// <summary>A row that can be clicked: name and value on top, the explanation below, and a sign for what a click does.</summary>
        void DrawAct(Graphics g, Rectangle b, Line l, bool sel)
        {
            if (sel) Pill(g, new Rectangle(b.X + S(5), b.Y + S(1), b.Width - S(10), b.Height - S(3)), S(10), th.Border, true);
            Rectangle r = new Rectangle(b.X + S(14), b.Y, b.Width - S(28), b.Height); Color dim = sel ? th.Text : th.Dim;
            if (l.Kind == Kind.Back)
            {
                TextRenderer.DrawText(g, "\uE72B", signs, new Rectangle(r.X, r.Y, S(20), r.Height), th.Accent, One);
                TextRenderer.DrawText(g, l.Left, bold, new Rectangle(r.X + S(22), r.Y, r.Width / 2 + S(20), r.Height), th.Accent, One);
                TextRenderer.DrawText(g, l.Right, small, new Rectangle(r.X + r.Width / 2 + S(42), r.Y, r.Width / 2 - S(42), r.Height), dim, One | TextFormatFlags.Right); return;
            }
            if (l.Icon != null) { TextRenderer.DrawText(g, l.Icon, icons, new Rectangle(r.X, r.Y, S(30), r.Height), th.Accent, One | TextFormatFlags.HorizontalCenter); r.X += S(40); r.Width -= S(40); }
            if (l.Kind == Kind.Opt && l.Dot >= 0) { Swatch(g, new Rectangle(r.X + S(2), r.Y + (r.Height - S(16)) / 2, S(16), S(16)), l.Dot); r.X += S(26); r.Width -= S(26); }

            Rectangle end = new Rectangle(r.Right - S(36), r.Y + (r.Height - S(18)) / 2, S(34), S(18)); int keep = S(24);
            if (l.Switch)
            {
                keep = S(46); Pill(g, end, end.Height, l.On ? th.Accent : th.Dim, l.On); int k = end.Height - S(8);
                Pill(g, new Rectangle(l.On ? end.Right - k - S(4) : end.X + S(4), end.Y + S(4), k, k), k, l.On ? th.Bg : th.Dim, true);
            }
            else if (l.Kind == Kind.Opt) { if (l.On) TextRenderer.DrawText(g, "\uE73E", icons, new Rectangle(r.Right - S(28), r.Y, S(28), r.Height), th.Accent, One | TextFormatFlags.Right); keep = S(32); }
            else if (l.Run != null) TextRenderer.DrawText(g, "\uE76C", signs, new Rectangle(r.Right - S(18), r.Y, S(18), r.Height), dim, One | TextFormatFlags.Right);
            r.Width -= keep;

            int mid = r.Y + r.Height / 2; bool two = l.Small != ""; Rectangle top = two ? new Rectangle(r.X, mid - S(19), r.Width, S(20)) : r; Font f = l.Icon != null || (l.Kind == Kind.Opt && l.On) ? bold : Font;
            int w = Math.Min(top.Width, TextRenderer.MeasureText(g, l.Left, f, new Size(int.MaxValue, top.Height), One & ~TextFormatFlags.EndEllipsis).Width + S(6));
            TextRenderer.DrawText(g, l.Left, f, new Rectangle(top.X, top.Y, w, top.Height), l.Hot ? th.Error : l.Kind == Kind.Opt && l.Run == null ? th.Dim : th.Text, One);
            if (two) TextRenderer.DrawText(g, l.Small, small, new Rectangle(r.X, mid + S(1), r.Width, S(17)), dim, One | (l.Small.IndexOf(":\\") == 1 ? TextFormatFlags.PathEllipsis : 0));
            if (l.Switch || l.Kind == Kind.Opt || l.Right == "") return;
            Rectangle val = new Rectangle(top.X + w, top.Y, top.Width - w, top.Height); TextRenderer.DrawText(g, l.Right, Font, val, l.Run == null ? th.Dim : th.Accent, One | TextFormatFlags.Right);
            if (l.Dot >= 0) { int vw = Math.Min(val.Width, TextRenderer.MeasureText(g, l.Right, Font, val.Size, One).Width); Swatch(g, new Rectangle(val.Right - vw - S(16), val.Y + (val.Height - S(12)) / 2, S(12), S(12)), l.Dot); }
        }
        void Swatch(Graphics g, Rectangle r, int rgb) { Pill(g, r, r.Height, Color.FromArgb(255, Color.FromArgb(rgb)), true); Pill(g, r, r.Height, th.Dim, false); }

        void DrawInfo(Graphics g, Rectangle b, Line l)
        {
            Rectangle r = new Rectangle(b.X + S(14), b.Y, b.Width - S(28), b.Height);
            if (l.Kind == Kind.Head) { TextRenderer.DrawText(g, l.Left, bold, new Rectangle(r.X, r.Y + S(8), r.Width, r.Height - S(8)), th.Accent, One); return; }
            if (l.Kind == Kind.Note) { TextRenderer.DrawText(g, l.Left, Font, r, th.Dim, Wrap); return; }
            Rectangle row = l.Kind == Kind.Bar ? new Rectangle(r.X, r.Y + S(3), r.Width, S(20)) : r;
            int need = TextRenderer.MeasureText(g, l.Left, Font, new Size(int.MaxValue, row.Height), One & ~TextFormatFlags.EndEllipsis).Width + S(8), w = Math.Min(need, row.Width * 2 / 3);
            TextRenderer.DrawText(g, l.Left, Font, new Rectangle(row.X, row.Y, w, row.Height), l.Kind == Kind.Pair ? th.Dim : th.Text, One);
            TextRenderer.DrawText(g, l.Right, l.Kind == Kind.Bar ? bold : Font, new Rectangle(row.X + w, row.Y, row.Width - w, row.Height), l.Hot ? th.Error : th.Text, One | TextFormatFlags.Right | (l.Right.IndexOf(":\\") == 1 ? TextFormatFlags.PathEllipsis : 0));
            if (l.Kind != Kind.Bar) return;
            Rectangle bar = new Rectangle(r.X + S(3), r.Y + S(25), r.Width - S(6), S(7)); int full = (int)Math.Round(bar.Width * Math.Max(0, Math.Min(100, l.Pct)) / 100);
            using (SolidBrush n = new SolidBrush(th.Border)) g.FillRectangle(n, bar);
            if (l.Pct > 0) using (SolidBrush n = new SolidBrush(l.Hot ? th.Error : th.Accent)) g.FillRectangle(n, bar.X, bar.Y, Math.Max(S(2), full), bar.Height);
            TextRenderer.DrawText(g, l.Small, small, new Rectangle(r.X, r.Y + S(34), r.Width, S(17)), th.Dim, One);
        }

        protected override void Dispose(bool d) { if (d) { wait.Dispose(); beat.Dispose(); if (show != null) show.Dispose(); bold.Dispose(); small.Dispose(); icons.Dispose(); signs.Dispose(); } base.Dispose(d); }
    }
}
