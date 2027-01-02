using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace Meong
{
    /// <summary>The small chat box. Hides itself as soon as it loses focus, unless it is pinned.</summary>
    sealed class ChatForm : Form
    {
        readonly App app; readonly PetForm pet; Theme th;
        readonly Transcript log = new Transcript(); readonly Wall wall; readonly Panel box = new Panel(); readonly Typing input = new Typing(); readonly Shots shots = new Shots();
        readonly Label title = new Caption(), sub = new Caption();
        readonly Button send, more, fresh, past, pin, big, low, roam;
        readonly Panel head = new Panel(), foot = new Panel(), perm = new Panel();
        readonly Label permTitle = new Label(); readonly TextBox permBox = new TextBox(); readonly Button yes, no, all;
        readonly Timer arm = new Timer();
        readonly ListBox menu = new ListBox(); readonly Label hint = new Label(); List<Row> rows = new List<Row>(); bool quiet;
        static string Hint0 { get { return L.T("Enter sends · Shift+Enter new line · / menu · Ctrl+V image", "Enter kirim · Shift+Enter baris baru · / menu · Ctrl+V gambar"); } }
        static string Hint1 { get { return L.T("↑↓ choose · Enter runs · Tab completes · Esc closes the menu", "↑↓ pilih · Enter jalanin · Tab lengkapi · Esc tutup menu"); } }
        readonly ToolTip tips = new ToolTip();
        readonly Font mono = new Font("Consolas", 9.5f), bold, small = new Font("Segoe UI", 8.25f), icons = new Font("Segoe MDL2 Assets", 10.5f);
        readonly List<string> history = new List<string>(); int histAt;
        PermReq asking; StatusPanel status; int streamAt = -1; readonly StringBuilder stream = new StringBuilder(); bool closing;
        Fonts ty; readonly Timer refit = new Timer(), watch = new Timer(); readonly Gauge gauge = new Gauge(); // ty: the fonts of the conversation, everything around it keeps its own size
        public ChatLog Log = new ChatLog(); public bool Asking; string draft = "";

        static int S(int v) { return App.S(v); }

        public ChatForm(App a, PetForm p)
        {
            app = a; pet = p; th = Theme.For(a.Cfg); wall = new Wall(a.Cfg);
            Font = new Font("Segoe UI", 10f); bold = new Font(Font, FontStyle.Bold); ty = new Fonts(a.Cfg.ChatFont);
            AutoScaleMode = AutoScaleMode.None; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; KeyPreview = true;
            StartPosition = FormStartPosition.Manual; MinimumSize = new Size(S(MinW), S(MinH)); ClientSize = Fitting(Area.WorkingArea); Text = "Meong chat"; Padding = new Padding(1);

            head.Dock = DockStyle.Top; head.Height = S(48);
            title.SetBounds(S(12), S(6), S(168), S(20)); title.Font = bold; title.AutoEllipsis = true; title.UseMnemonic = false;
            sub.SetBounds(S(12), S(26), S(168), S(16)); sub.Font = small; sub.AutoEllipsis = true; sub.UseMnemonic = false;
            past = Btn("\uE81C", 0); fresh = Btn("\uE710", 0); more = Btn("\uE712", 0); pin = Btn("\uE840", 0); past.Font = fresh.Font = more.Font = pin.Font = icons;
            low = Btn("\uE921", 0); big = Btn("\uE922", 0); low.Font = big.Font = icons;
            roam = Btn("", 0); roam.Paint += Paw; roam.Click += delegate { Hide(); };
            low.Click += delegate { WindowState = FormWindowState.Minimized; }; big.Click += delegate { FlipBig(); };
            fresh.Click += delegate { pet.NewChat(); input.Focus(); }; past.Click += delegate { History(); }; more.Click += delegate { Tools(); };
            pin.Click += delegate { SetPin(!Pinned); };
            foreach (Control c in new Control[] { head, title, sub }) Movable(c);
            Movable(this); DoubleClick += delegate { if (OnRim()) FlipBig(); };
            head.Controls.AddRange(new Control[] { title, sub, pin, past, fresh, more, roam, low, big });
            head.Paint += delegate(object s, PaintEventArgs e) { if (Big) using (Pen n = new Pen(th.Border)) e.Graphics.DrawLine(n, line, S(14), line, S(34)); };
            foreach (Control c in new Control[] { head, title, sub }) c.DoubleClick += delegate { FlipBig(); };

            log.Dock = DockStyle.Fill; log.ReadOnly = true; log.BorderStyle = BorderStyle.None; log.Font = input.Font = ty.Text; log.Zoom = delegate(int d) { SetFont(ty.Pt + d); }; wall.Wheel = log;
            refit.Interval = 150; refit.Tick += delegate { refit.Stop(); Refit(); };
            log.ScrollBars = RichTextBoxScrollBars.Vertical; log.DetectUrls = true; log.TabStop = false;
            log.LinkClicked += OnLink; log.Hot = delegate(Point at) { return Head(at) != null; }; wall.Under = Bubbles;
            log.MouseUp += delegate(object s, MouseEventArgs e) { Block b = e.Button == MouseButtons.Left && log.SelectionLength == 0 ? Head(e.Location) : null; if (b != null) Flip(b); };
            wall.Dock = DockStyle.Fill; wall.Padding = new Padding(S(12), S(8), S(4), S(4)); wall.Controls.Add(log);

            foot.Dock = DockStyle.Bottom; foot.Height = S(84);
            input.Multiline = true; input.AcceptsReturn = true; input.BorderStyle = BorderStyle.None; input.MaxLength = 200000;
            input.ScrollBars = ScrollBars.None;
            box.SetBounds(S(10), S(9), S(300), S(50)); input.SetBounds(S(8), S(6), S(286), S(40)); box.Controls.Add(input);
            box.Click += delegate { input.Focus(); };
            send = Btn("", 0); send.SetBounds(S(318), S(9), S(70), S(50)); send.Font = bold;
            send.Click += delegate { if (pet.S.Busy) pet.S.Stop(); else Submit(); };
            hint.Font = small; hint.SetBounds(S(10), S(63), S(380), S(16));
            foot.Controls.AddRange(new Control[] { box, send, hint });

            shots.Dock = DockStyle.Bottom; shots.Font = small; input.Other = Paste;
            TextMenu.On(input, app.Cfg); TextMenu.On(permBox, app.Cfg); TextMenu.On(log, app.Cfg, CopyItems, delegate { if (status == null) input.Focus(); });
            AllowDrop = true; DragEnter += Offer; DragDrop += delegate(object s, DragEventArgs e) { Give(e.Data, false); };

            perm.Dock = DockStyle.Bottom; perm.Height = S(170); perm.Visible = false;
            permTitle.SetBounds(S(12), S(8), S(376), S(20)); permTitle.Font = bold; permTitle.AutoEllipsis = true; permTitle.UseMnemonic = false;
            permBox.Multiline = true; permBox.ReadOnly = true; permBox.ScrollBars = ScrollBars.Vertical; permBox.BorderStyle = BorderStyle.None; permBox.Font = mono; permBox.TabStop = false;
            permBox.SetBounds(S(12), S(32), S(376), S(94)); permBox.MaxLength = 0;
            no = Btn("", 0); no.SetBounds(S(200), S(134), S(90), S(28));
            yes = Btn("", 0); yes.SetBounds(S(298), S(134), S(90), S(28)); yes.Font = bold;
            all = Btn("", 0); all.SetBounds(S(12), S(134), S(180), S(28));
            all.Click += delegate { if (asking == null) return; AllowNote(); pet.SetMode("all"); };
            no.Click += delegate { Answer(false); }; yes.Click += delegate { Answer(true); };
            perm.Controls.AddRange(new Control[] { permTitle, permBox, all, no, yes });
            arm.Interval = 600; arm.Tick += delegate { arm.Stop(); yes.Enabled = no.Enabled = all.Enabled = true; }; // no accidental click on a prompt that just popped up

            gauge.Dock = DockStyle.Top; gauge.Visible = false; gauge.Click += delegate { ShowStatus(1, null); }; watch.Interval = 2000; watch.Tick += delegate { Limits(); };
            menu.Dock = DockStyle.Bottom; menu.Visible = false; menu.TabStop = false; menu.BorderStyle = BorderStyle.None; menu.IntegralHeight = false; menu.DrawMode = DrawMode.OwnerDrawFixed; menu.ItemHeight = S(26);
            menu.Font = Font; menu.DrawItem += DrawRow;
            menu.MouseClick += delegate(object s, MouseEventArgs e) { int i = menu.IndexFromPoint(e.Location); input.Focus(); if (i >= 0 && i < rows.Count) Accept(rows[i], true); };

            Controls.Add(wall); Controls.Add(menu); Controls.Add(perm); Controls.Add(shots); Controls.Add(foot); Controls.Add(gauge); Controls.Add(head);
            input.KeyDown += OnKey; input.TextChanged += delegate { Suggest(); };
            foreach (Control c in new Control[] { log, permBox, menu }) c.HandleCreated += delegate(object s, EventArgs e) { Bars((Control)s); };
            bool image = Wallpaper.Get(app.Cfg) != null; log.SetSee(image); wall.Reload(image); Dress(); Links(); Opacity = app.Cfg.Opacity / 100.0;
            Words(); Edged(this); Fit(); SizeLook();
        }

        /// <summary>Everything that stays on screen, in the current language. What was already said stays as it is.</summary>
        public void Words()
        {
            Tip(past, L.T("Chat history", "Riwayat obrolan")); Tip(pin, L.T("Unpin this chat", "Lepas pin chat ini"));
            SizeLook(); Tip(low, L.T("Minimize", "Kecilin ke taskbar")); Tip(roam, L.T("Let the cats roam (Meong keeps working)", "Balik jadi kucing jalan-jalan (kerjaan tetap lanjut)"));
            Tip(fresh, L.T("New chat", "Obrolan baru")); Tip(more, L.T("Menu: settings, look, font size, and more", "Menu: pengaturan, tampilan, ukuran font, dan lainnya")); tips.SetToolTip(all, L.T("Doesn't ask again until this chat ends. Turn off: /permissions", "Nggak nanya lagi sampai obrolan ini selesai. Matiin: /permissions"));
            log.AccessibleName = L.T("Conversation", "Isi obrolan"); input.AccessibleName = L.T("Message", "Pesan"); menu.AccessibleName = L.T("Command menu", "Menu perintah");
            no.Text = L.T("Deny", "Tolak"); yes.Text = L.T("Allow", "Izinkan"); all.Text = L.T("Allow all in this chat", "Izinkan semua obrolan ini"); hint.Text = menu.Visible ? Hint1 : Hint0;
            gauge.Words(); Header(); SendState(); AskTitle(); if (status != null) status.Words(); if (setup != null) setup.Words();
            if (Log.Items.Count == 0 && !pet.S.Busy) { Wipe(); Welcome(); }
        }
        void Tip(Button b, string s) { b.AccessibleName = s; tips.SetToolTip(b, s); }
        void AskTitle()
        {
            if (asking == null) return; bool up = asking.Up; all.Visible = !up;
            permTitle.Text = pet.Cfg.Name + (up ? L.T(" would like to use ", " mau pakai ") : L.T(" asks for permission: ", " minta izin: ")) + Session.Safe(asking.Tool ?? "?").Replace("\n", " ") + (up ? "?" : "");
            no.Text = up ? L.T("No", "Nggak") : L.T("Deny", "Tolak"); yes.Text = up ? L.T("Yes", "Boleh") : L.T("Allow", "Izinkan");
            if (up) permBox.Text = (asking.Why == "" ? "" : L.T("Why: ", "Alasannya: ") + Session.Safe(asking.Why) + "\r\n\r\n") + L.T("It is smarter, but uses up your limit a lot faster. With No it goes on with ", "Lebih pintar, tapi limit lo jauh lebih cepat habis. Kalau Nggak, dia lanjut pakai ") + Auto.Name(Auto.Top) + ".";
        }

        void Bars(Control c) { Native.SetWindowTheme(c.Handle, th.Dark ? "DarkMode_Explorer" : null, null); }

        /// <summary>Puts the current theme on every control. The text in the transcript carries its own colors.</summary>
        void Dress()
        {
            BackColor = th.Border; ForeColor = th.Text;
            foreach (Control c in new Control[] { head, foot, perm, menu, shots }) c.BackColor = th.Panel;
            shots.Look = gauge.Look = th; shots.Invalidate(); gauge.Invalidate();
            foreach (Control c in new Control[] { wall, log, box, input }) c.BackColor = th.Bg;
            foreach (Control c in new Control[] { log, input, permBox, menu }) c.ForeColor = th.Text;
            foreach (Control c in new Control[] { sub, hint }) c.ForeColor = th.Dim;
            foreach (Button b in new Button[] { pin, past, fresh, more, roam, low, big, no, all }) { b.BackColor = b == no || b == all ? th.Bg : th.Panel; b.ForeColor = th.Text; b.FlatAppearance.MouseOverBackColor = th.Border; }
            foreach (Button b in new Button[] { send, yes }) { b.BackColor = th.Accent; b.ForeColor = th.Bg; b.FlatAppearance.MouseOverBackColor = ControlPaint.Light(th.Accent, 0.2f); }
            PinLook(); permBox.BackColor = th.Code; permTitle.ForeColor = th.Accent;
            foreach (Control c in new Control[] { log, permBox, menu }) if (c.IsHandleCreated) Bars(c);
        }

        /// <summary>Windows picks the color of links by the background color of the text control, which is not painted itself when there is an image.</summary>
        void Links() { log.BackColor = log.See && app.Cfg.TextPlate > 0 && !th.Dark ? Color.White : th.Bg; }

        /// <summary>Applies changed appearance settings to an open chat, including what is already written in it.</summary>
        public void Relook()
        {
            Theme was = th, now = Theme.For(app.Cfg); bool image = Wallpaper.Get(app.Cfg) != null, size = app.Cfg.ChatFont != ty.Pt;
            if (size || !now.Same(was) || image != log.See)
            {
                bool end = AtEnd; int top = log.GetCharIndexFromPosition(new Point(1, 1)); string rtf = Theme.Recolor(log.Rtf, was, now); th = now; log.SetSee(image);
                if (size) { rtf = Fonts.Resize(rtf, ty.Pt, app.Cfg.ChatFont); ty = new Fonts(app.Cfg.ChatFont); log.Font = input.Font = ty.Text; Fit(); }
                Dress(); log.Rtf = rtf; if (streamAt > log.TextLength) streamAt = log.TextLength;
                if (size) { foreach (Block b in blocks) b.Wide = 0; Refit(); }
                if (end || !size) ToEnd(); else ScrollTo(top);
            }
            Links(); wall.Reload(image); Opacity = app.Cfg.Opacity / 100.0; if (status != null) status.Relook(); if (setup != null) setup.Relook();
        }

        /// <summary>Keeps the chat open while a window of Windows itself, like the file picker, has the focus.</summary>
        public void Hold(Action a)
        {
            bool was = Asking; Asking = true;
            try { a(); } finally { Asking = was; }
            if (!closing && !IsDisposed && Visible) { Activate(); Take(); }
        }
        /// <summary>The keyboard goes to the settings when they are open, otherwise to the message box.</summary>
        void Take() { if (status != null) status.Take(); else if (setup != null) setup.Focus(); else input.Focus(); }

        protected override CreateParams CreateParams { get { CreateParams p = base.CreateParams; p.ExStyle |= asApp ? 0x40000 : 0x80; if (asApp) p.Style |= 0x20000; p.ClassStyle |= 0x20000; return p; } }
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Corners(); }
        bool asApp; /// <summary>The taskbar only takes app windows, not tool windows.</summary>
        public void AsApp(bool on) { asApp = on; if (IsHandleCreated) UpdateStyles(); }
        void Corners() { int round = Big ? 1 : 2; if (Big && Icon != app.Face) Icon = app.Face; Native.DwmSetWindowAttribute(Handle, 33, ref round, 4); }
        protected override void OnDeactivate(EventArgs e) { base.OnDeactivate(e); if (!closing && !Asking && !Pinned && app.Max == null) Hide(); } // filling the screen: see App.Yield; while switching cats Maximize hides the old chat, hiding it here could hand the focus to another app
        protected override void OnFormClosing(FormClosingEventArgs e) { if (!closing && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; if (app.Parked && Big) app.Restore(); Hide(); } base.OnFormClosing(e); }
        protected override void OnVisibleChanged(EventArgs e) { base.OnVisibleChanged(e); if (!Visible && status != null) status.Close(); Limits(); app.Wake(); }
        /// <summary>Only after the window is really hidden the screen goes back to normal: changing its styles while it is hiding leaves a dead picture of the chat on the screen.</summary>
        protected override void SetVisibleCore(bool v) { base.SetVisibleCore(v); if (!v && !closing && Big) app.Restore(); }
        protected override bool ProcessCmdKey(ref Message m, Keys k) { if (menu.Visible && k == Keys.Escape) { CloseMenu(); Undraft(); return true; } if (menu.Visible && k == Keys.Tab) { Accept(rows[Math.Max(0, menu.SelectedIndex)], false); return true; } if (k == Keys.F11) { FlipBig(); return true; } if (FontKey(k)) return true; if (k == Keys.Escape) { if (Big) app.Restore(); else Hide(); return true; } if ((k == (Keys.Control | Keys.V) || k == (Keys.Shift | Keys.Insert)) && status == null && Paste()) return true; return base.ProcessCmdKey(ref m, k); }
        public void ForceClose() { closing = true; arm.Dispose(); refit.Dispose(); watch.Dispose(); Close(); Dispose(); }

        Button Btn(string text, int x)
        {
            Button b = new Button(); b.Text = text; b.FlatStyle = FlatStyle.Flat; b.FlatAppearance.BorderSize = 0; b.UseMnemonic = false; b.TabStop = false;
            b.SetBounds(x, S(9), S(30), S(30)); b.Cursor = Cursors.Hand;
            return b;
        }

        public void Header()
        {
            title.Text = pet.Cfg.Name + " · " + Cli.Label(pet.Cfg.Ai);
            sub.Text = pet.ModeText + " · " + pet.Cfg.Folder; Limits();
        }

        // ---------------------------------------------------------------- size
        const int DefW = 400, DefH = 460; public const int MinW = 400, MinH = 300; bool sizing;
        public bool Big { get { return app.Max == pet; } }
        public bool Custom { get { return pet.Cfg.ChatW > 0; } }
        /// <summary>Inside of the thin border.</summary>
        public Rectangle Inner { get { return new Rectangle(1, 1, ClientSize.Width - 2, ClientSize.Height - 2); } }
        /// <summary>The screen the chat is on, or will open on.</summary>
        public Screen Area { get { return Visible ? Screen.FromRectangle(Bounds) : Pinned ? Screen.FromPoint(new Point(pet.Cfg.PinX, pet.Cfg.PinY)) : pet.Off ? Screen.PrimaryScreen : Screen.FromPoint(new Point(pet.Nest.X, pet.Nest.Y - 5)); } }
        /// <summary>The size of this chat, never larger than the screen.</summary>
        Size Fitting(Rectangle wa) { CatCfg k = pet.Cfg; return new Size(Math.Min(wa.Width - S(8), S(Custom ? Math.Max(MinW, k.ChatW) : DefW)), Math.Min(wa.Height - S(8), S(Custom ? Math.Max(MinH, k.ChatH) : DefH))); }
        public void FlipBig() { if (Big && !app.Windowed) app.Unfill(); else app.Fill(pet); }
        public void DefaultSize() { pet.Cfg.ChatW = pet.Cfg.ChatH = 0; app.Cfg.Save(); if (Big) app.Restore(); else Resized(); }
        /// <summary>Another chat takes over the screen.</summary>
        public void Shrink() { if (!Pinned) Hide(); Resized(); }
        /// <summary>Takes the size it should have now.</summary>
        public void Resized() { if (closing || IsDisposed || Folded) return; Corners(); SizeLook(); Place(); Fit(); ToEnd(); }
        void SizeLook()
        {
            bool all = Big && !app.Windowed; big.Text = all ? "\uE923" : "\uE922"; Tip(big, all ? L.T("Make it a window (F11)", "Jadiin window (F11)") : L.T("Fill the screen, cats on the left (F11)", "Satu layar penuh, kucing di kiri (F11)"));
            low.Visible = roam.Visible = Big; pin.Visible = Pinned; Heads(); head.Invalidate(); Limits();
        }
        List<Limit> seen; int minute;
        /// <summary>What is left of the limits of the account, only in the big chat and only for Claude. Reads and repaints when it is time.</summary>
        void Limits()
        {
            if (closing) return; bool on = Big && pet.Cfg.Ai == "claude" && (Quota.All == null || Quota.All.Count > 0);
            if (on != gauge.Visible && (Visible || !on)) { bool end = AtEnd; gauge.Visible = on; if (end) ToEnd(); }
            bool run = Big && Visible && pet.Cfg.Ai == "claude"; if (watch.Enabled != run) watch.Enabled = run; if (!run || Folded) return;
            Quota.Load(pet.Cfg, app.Ui); int m = DateTime.Now.Minute; if (seen == Quota.All && m == minute) return; seen = Quota.All; minute = m; gauge.Invalidate();
        }
        int line;
        void Heads()
        {
            int x = head.Width - S(38), step = S(35), left = head.Width;
            foreach (Button b in new Button[] { big, low, roam, more, fresh, past, pin })
            {
                if ((b == low || b == roam) && !Big || b == pin && !Pinned) continue;
                if (b == more && Big) { line = x + S(26); x -= S(9); } // the buttons of the window stand apart
                b.Left = left = x; x -= step;
            }
            title.Width = sub.Width = Math.Max(S(40), left - S(16));
        }
        /// <summary>The margin on both sides of a chat this wide. The chat uses the room there is; only on very wide screens it stops growing.</summary>
        public static int Gutter(int width) { return Gutter(width, 1800); }
        /// <summary>The same for something that gets no wider than this.</summary>
        public static int Gutter(int width, int most) { return Math.Max(0, Math.Max(Math.Min(S(48), (width - S(760)) / 2), (width - S(most)) / 2)); }
        /// <summary>Everything that doesn't follow the size by itself. Wide chats leave a margin beside the text.</summary>
        void Fit()
        {
            if (low == null || foot.Width == 0) return;
            int w = Inner.Width, m = Gutter(w), col = w - 2 * m, tall = (Big && Inner.Height >= S(500) ? S(50) : 0) + Math.Max(0, 2 * ty.Text.Height - S(40)); Heads();
            wall.Padding = new Padding(m + S(12), S(8), S(4), S(4)); log.RightMargin = m > 0 ? col - S(16) - SystemInformation.VerticalScrollBarWidth : 0; if (blocks.Exists(delegate(Block b) { return b.Grid != null && b.Wide != Column; })) { refit.Stop(); refit.Start(); } shots.Inset = gauge.Inset = m; shots.Invalidate(); gauge.Invalidate();
            foot.Height = S(84) + tall; box.SetBounds(m + S(10), S(9), col - S(98), S(50) + tall); input.SetBounds(S(8), S(6), box.Width - S(14), S(40) + tall);
            send.SetBounds(m + col - S(80), S(9), S(70), S(50) + tall); hint.SetBounds(m + S(10), S(63) + tall, col - S(18), S(16));
            permTitle.SetBounds(m + S(12), S(8), col - S(22), S(20)); permBox.SetBounds(m + S(12), S(32), col - S(22), S(94));
            all.Left = m + S(12); yes.Left = m + col - S(100); no.Left = yes.Left - S(98);
        }
        protected override void OnResize(EventArgs e) { base.OnResize(e); if (Folded) return; Fit(); if (sizing && Big) app.StretchChat(Bounds); }
        protected override void OnActivated(EventArgs e) { base.OnActivated(e); if (Big) app.Front(); }
        protected override void OnResizeBegin(EventArgs e) { base.OnResizeBegin(e); sizing = true; }
        protected override void OnResizeEnd(EventArgs e)
        {
            base.OnResizeEnd(e); if (!sizing) return; sizing = false; if (Big) { app.Stretched(); return; }
            CatCfg k = pet.Cfg; if (Size != Fitting(Screen.FromRectangle(Bounds).WorkingArea)) { k.ChatW = (int)Math.Round(Width / App.Dpi); k.ChatH = (int)Math.Round(Height / App.Dpi); }
            if (Pinned) { k.PinX = Left; k.PinY = Top; } app.Cfg.Save(); Resized();
        }

        /// <summary>Which edge or corner is at this spot of the screen, as Windows numbers them; 0 = none.</summary>
        int EdgeAt(Point p)
        {
            if (Big && !app.Windowed) return 0; int e = S(5), c = S(14); Rectangle b = Bounds; if (!b.Contains(p)) return 0;
            int l = Big && app.Strip ? 9999 : p.X - b.Left, r = b.Right - 1 - p.X, t = p.Y - b.Top, d = b.Bottom - 1 - p.Y; if (Math.Min(Math.Min(l, r), Math.Min(t, d)) >= e) return 0;
            bool L0 = l < c, R0 = r < c, T0 = t < c, B0 = d < c;
            if (T0 && L0) return 13; if (T0 && R0) return 14; if (B0 && L0) return 16; if (B0 && R0) return 17;
            return l < e ? 10 : r < e ? 11 : t < e ? 12 : 15;
        }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x84 && low != null) { int v = unchecked((int)m.LParam.ToInt64()), e = EdgeAt(new Point((short)v, (short)(v >> 16))); if (e != 0) { m.Result = new IntPtr(e); return; } }
            if (m.Msg == 0x214 && Big && app.Strip) // the strip can get wider or narrower with the height: the chat starts where it ends, never over the cats
            {
                Native.RECT r = (Native.RECT)Marshal.PtrToStructure(m.LParam, typeof(Native.RECT)); app.StretchChat(r.ToRect()); r.L = app.Room.Left; r.R = Math.Max(r.R, r.L + S(MinW));
                Marshal.StructureToPtr(r, m.LParam, false); m.Result = new IntPtr(1); return;
            }
            base.WndProc(ref m);
            if (m.Msg == 5 && Big) { if (m.WParam.ToInt64() == 1) app.Park(); else if (app.Parked) BeginInvoke(new Action(app.Unpark)); } // minimized, and back
        }
        bool Folded { get { return IsHandleCreated && Native.IsIconic(Handle); } }
        /// <summary>The thin border above the title bar of a chat that fills the screen: that is where the mouse ends up at the very top.</summary>
        bool OnRim() { return Big && !app.Windowed && PointToClient(Cursor.Position).Y <= Padding.Top; }
        public void Unfold() { if (Folded) WindowState = FormWindowState.Normal; }
        /// <summary>From minimized to closed, without showing up in between.</summary>
        public void FoldAway() { Opacity = 0; Unfold(); if (!Pinned) Hide(); Opacity = app.Cfg.Opacity / 100.0; }
        static void Paw(object s, PaintEventArgs e)
        {
            Control c = (Control)s; Graphics g = e.Graphics; g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; float k = App.Dpi, x = c.Width / 2f, y = c.Height / 2f;
            using (SolidBrush b = new SolidBrush(c.ForeColor))
            {
                g.FillEllipse(b, x - 4 * k, y - 0.5f * k, 8 * k, 6.5f * k);
                g.FillEllipse(b, x - 7.5f * k, y - 3 * k, 3.2f * k, 4.2f * k); g.FillEllipse(b, x - 3.8f * k, y - 6.5f * k, 3.2f * k, 4.6f * k);
                g.FillEllipse(b, x + 0.6f * k, y - 6.5f * k, 3.2f * k, 4.6f * k); g.FillEllipse(b, x + 4.3f * k, y - 3 * k, 3.2f * k, 4.2f * k);
            }
        }
        /// <summary>The chat has no frame, and what is in it covers its edges. So everything in it lets the mouse through there.</summary>
        void Edged(Control c) { foreach (Control k in c.Controls) { new Rim(this, k); Edged(k); } c.ControlAdded += delegate(object s, ControlEventArgs e) { new Rim(this, e.Control); Edged(e.Control); }; }
        sealed class Rim : NativeWindow
        {
            readonly ChatForm chat;
            public Rim(ChatForm f, Control c) { chat = f; if (c.IsHandleCreated) AssignHandle(c.Handle); c.HandleCreated += delegate { AssignHandle(c.Handle); }; c.HandleDestroyed += delegate { ReleaseHandle(); }; }
            protected override void WndProc(ref Message m)
            {
                if (m.Msg == 0x84) { int v = unchecked((int)m.LParam.ToInt64()); if (chat.EdgeAt(new Point((short)v, (short)(v >> 16))) != 0) { m.Result = new IntPtr(-1); return; } }
                base.WndProc(ref m);
            }
        }

        // ---------------------------------------------------------------- pin
        public bool Pinned { get { return pet.Cfg.Pin; } }
        bool dragging; Size grab;

        /// <summary>Pinned: the chat stays where it is, on top, while the user works in other apps. Unpinned: it goes back to the cat.</summary>
        public void SetPin(bool on)
        {
            if (on == Pinned) return; if (Big && !app.Windowed) app.Restore();
            if (on && !Visible) pet.OpenChat();
            pet.Cfg.Pin = on; pet.Cfg.PinX = Left; pet.Cfg.PinY = Top; app.Cfg.Save(); dragging = false; PinLook(); Place(); if (Big) app.Restack();
            if (Visible) { Activate(); Take(); }
            app.Wake();
        }
        void PinLook()
        {
            pin.ForeColor = th.Accent; pin.Visible = Pinned; Heads();
            foreach (Control c in new Control[] { head, title, sub }) c.Cursor = Pinned ? Cursors.SizeAll : Cursors.Default;
        }
        // a pinned chat is moved by its title bar, and so is a big one
        public void Movable(Control c)
        {
            c.MouseDown += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left && (c != this || OnRim())) Grab(Cursor.Position); };
            c.MouseMove += delegate { if (MouseButtons == MouseButtons.None) Drop(); else Drag(Cursor.Position); }; c.MouseUp += delegate { Drop(); };
        }
        public void Grab(Point at) { if (Big) { app.Grab(at); return; } if (!Pinned) return; dragging = true; grab = new Size(at.X - Left, at.Y - Top); }
        public void Drag(Point at) { if (Big) { app.Drag(at); return; } if (!dragging) return; Location = Inside(at - grab); pet.Cfg.PinX = Left; pet.Cfg.PinY = Top; }
        public void Drop() { if (Big) app.Drop(); if (!dragging) return; dragging = false; app.Cfg.Save(); }
        /// <summary>The nearest spot where the whole chat is on a screen, also after a monitor was unplugged.</summary>
        Point Inside(Point p)
        {
            Rectangle wa = Screen.FromRectangle(new Rectangle(p, Size)).WorkingArea;
            return new Point(Math.Max(wa.Left, Math.Min(wa.Right - Width, p.X)), Math.Max(wa.Top, Math.Min(wa.Bottom - Height, p.Y)));
        }
        public void Raise() { if (Visible && !Asking) Native.SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x13); }

        public void Place()
        {
            if (sizing || Folded) return; if (Big) { Bounds = app.Room; return; }
            Size = Fitting(Area.WorkingArea);
            if (Pinned) { Location = Inside(new Point(pet.Cfg.PinX, pet.Cfg.PinY)); return; }
            if (pet.Off) { Rectangle a = Screen.PrimaryScreen.WorkingArea; Location = new Point(a.Right - Width - S(12), a.Bottom - Height - S(12)); return; }
            Rectangle wa = Screen.FromPoint(new Point(pet.Nest.X, pet.Nest.Y - 5)).WorkingArea; Size = Fitting(wa); Point at = pet.Nest;
            int px = at.X - Width / 2, py = pet.NestTop - Height - S(6);
            if (py < wa.Top + S(4))
            {
                // no room above: sit beside the cat instead
                py = Math.Max(wa.Top + S(4), Math.Min(wa.Bottom - Height - S(4), at.Y - Height / 2));
                int off = Sprites.Px(22, app.Cfg.Scale);
                px = at.X + off + Width < wa.Right ? at.X + off : at.X - off - Width;
            }
            Location = new Point(Math.Max(wa.Left + S(4), Math.Min(wa.Right - Width - S(4), px)), py);
        }

        public void Open() { Header(); Corners(); SizeLook(); Place(); Fit(); Show(); Activate(); Take(); ToEnd(); Gated(); }

        // ---------------------------------------------------------------- no AI yet
        SetupPanel setup;
        /// <summary>Checks once whether the AI of this cat can answer, and opens the setup when it surely can't.</summary>
        void Gated()
        {
            string ai = pet.Cfg.Ai; if (ai.StartsWith("custom:") || setup != null || status != null) return; // the settings stay; PanelClosed comes back here
            if (Gate.Known(ai) == Ready.Unknown) Gate.Check(ai, app.Ui, delegate { if (!closing && !IsDisposed && Visible && status == null && pet.Cfg.Ai == ai && Gate.Shut(ai)) Setup(); });
            else if (Gate.Shut(ai)) Setup();
        }
        public void Setup()
        {
            if (setup != null || closing || Asking || asking != null || pet.S.Busy) return;
            if (status != null) status.Close(); CloseMenu(); Rectangle r = Inner; setup = new SetupPanel(app, pet, this); setup.Bounds = new Rectangle(r.X, r.Y + head.Height, r.Width, r.Height - head.Height);
            Controls.Add(setup); setup.BringToFront();
        }
        public void SetupClosed() { setup = null; if (!closing && !IsDisposed && Visible) { input.Focus(); ToEnd(); } }

        void OnKey(object s, KeyEventArgs e)
        {
            if (menu.Visible && !e.Shift && !e.Control && (e.KeyCode == Keys.Up || e.KeyCode == Keys.Down)) { menu.SelectedIndex = (menu.SelectedIndex + (e.KeyCode == Keys.Up ? rows.Count - 1 : 1)) % rows.Count; e.SuppressKeyPress = true; }
            else if (menu.Visible && e.KeyCode == Keys.Enter && !e.Shift) { e.SuppressKeyPress = true; Accept(rows[Math.Max(0, menu.SelectedIndex)], true); }
            else if (e.KeyCode == Keys.Enter && !e.Shift) { e.SuppressKeyPress = true; Submit(); }
            else if (e.KeyCode == Keys.A && e.Control) { input.SelectAll(); e.SuppressKeyPress = true; }
            else if ((e.KeyCode == Keys.Up || e.KeyCode == Keys.Down) && history.Count > 0 && input.Text.IndexOf('\n') < 0 && (input.TextLength == 0 || histAt < history.Count))
            {
                histAt = Math.Max(0, Math.Min(history.Count, histAt + (e.KeyCode == Keys.Up ? -1 : 1)));
                quiet = true; input.Text = histAt < history.Count ? history[histAt] : ""; quiet = false; CloseMenu(); input.SelectionStart = input.TextLength; e.SuppressKeyPress = true;
            }
        }

        void Submit()
        {
            string s = input.Text.Trim(), said = s; if (s.Length == 0 && shots.Pics.Count == 0) return;
            if (Local(s) || pet.S.Busy) return;
            if (!pet.Cfg.Ai.StartsWith("custom:") && Gate.Shut(pet.Cfg.Ai)) { Setup(); return; } // the text stays where it is
            if (shots.Pics.Count > 0 && Blind()) return;
            input.Clear();
            if (s.Length > 0) { history.Add(s); if (history.Count > 50) history.RemoveAt(0); histAt = history.Count; }
            List<Pic> pics = shots.Take(); if (s.Length == 0) said = L.T("Look at this image.", "Lihat gambar ini.");
            foreach (Pic p in pics) { s += (s.Length > 0 ? "\n" : "") + "[" + L.T("image: ", "gambar: ") + Session.Safe(p.Name) + "]"; p.Dispose(); } // only the small preview goes, the image itself is still being sent
            Mine(s); pet.Submit(said, pics); Keep(); SendState();
        }
        /// <summary>A message typed in the Claude app or on the web, null when the AI starts by itself.</summary>
        public void Remote(string s) { if (!string.IsNullOrEmpty(s)) { StreamEnd(); Mine(Session.Safe(s)); Keep(); ToEnd(); } SendState(); }
        void Mine(string s)
        {
            You(s);
            if (Log.Title == "") Log.Title = Session.Safe(s).Replace('\r', ' ').Replace('\n', ' ');
            if (Log.Title.Length > 200) Log.Title = Log.Title.Substring(0, 200);
            Log.Ai = pet.Cfg.Ai; Log.Folder = pet.Cfg.Folder; Log.Cat = pet.Cfg.Name; Log.Add("u", s);
        }

        // ---------------------------------------------------------------- images
        bool Blind()
        {
            if (Session.Sees(pet.Cfg.Ai)) return false;
            Info(L.T("\n" + Cli.Label(pet.Cfg.Ai) + " can't receive images here, only text.", "\n" + Cli.Label(pet.Cfg.Ai) + " nggak bisa terima gambar di sini, cuma teks.")); ToEnd(); return true;
        }
        public static void Offer(object s, DragEventArgs e) { e.Effect = e.Data.GetDataPresent(DataFormats.FileDrop) || e.Data.GetDataPresent(DataFormats.Bitmap) ? DragDropEffects.Copy & e.AllowedEffect : DragDropEffects.None; }
        bool Paste()
        {
            try { IDataObject d = Clipboard.GetDataObject(); return d != null && Give(d, true); }
            catch (System.Runtime.InteropServices.ExternalException) { return false; } // another app is using the clipboard
        }
        /// <summary>Takes images that were pasted or dropped. Other files are named in the message, so the AI can open them. False = nothing for us in there.</summary>
        public bool Give(IDataObject d, bool paste)
        {
            string[] files = d.GetDataPresent(DataFormats.FileDrop) ? d.GetData(DataFormats.FileDrop) as string[] : null;
            if (files != null && files.Length > 0) { Attach(files); return true; }
            if (paste && d.GetDataPresent(DataFormats.UnicodeText)) return false; // Word and Excel add a picture of the copied text
            if (!d.GetDataPresent(DataFormats.Bitmap) && !d.GetDataPresent("PNG")) return false;
            if (Blind()) return true;
            try { Pic p = Pic.From(d); if (p == null) return false; Hang(p); }
            catch (Exception e) { App.Log(e); Info(e.Message); }
            ToEnd(); Take(); return true;
        }
        void Attach(string[] files)
        {
            bool told = false;
            foreach (string f in files)
                if (!Pic.Is(f) || System.IO.Directory.Exists(f)) { string gap = input.SelectionStart > 0 && !char.IsWhiteSpace(input.Text[input.SelectionStart - 1]) ? " " : ""; input.Paste(gap + "\"" + f + "\" "); }
                else if (told) continue;
                else if (Blind()) told = true;
                else try { if (!Hang(Pic.Open(f))) told = true; } catch (Exception e) { Info("\n" + e.Message); }
            ToEnd(); Take();
        }
        bool Hang(Pic p)
        {
            if (shots.Pics.Count < Shots.Max) { shots.Add(p); return true; }
            p.Dispose(); Info(L.T("\nAt most " + Shots.Max + " images per message.", "\nMaksimal " + Shots.Max + " gambar tiap pesan.")); return false;
        }
        void PickImages()
        {
            string[] f = null; if (Blind()) return;
            Hold(delegate { using (OpenFileDialog d = new OpenFileDialog()) { d.Title = L.T("Choose images for the AI", "Pilih gambar buat AI"); d.Multiselect = true; d.Filter = L.T("Images", "Gambar") + "|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff"; if (d.ShowDialog(this) == DialogResult.OK) f = d.FileNames; } });
            if (f != null && !closing) Attach(f);
        }

        // ---------------------------------------------------------------- "/" menu
        List<Command> Commands()
        {
            List<Command> l = new List<Command>(); bool cl = pet.Cfg.Ai == "claude"; CatCfg k = pet.Cfg;
            if (cl)
            {
                l.Add(Cmd("model", L.T("Change the AI model", "Ganti model AI"), delegate { return Models(true); }, SetModel));
                l.Add(Cmd("effort", L.T("How deeply the AI thinks", "Seberapa dalam AI mikir"), Efforts, SetEffort));
            }
            l.Add(Cmd(L.T("image", "gambar"), L.T("Send an image to the AI (or Ctrl+V, or drop it on the cat)", "Kirim gambar ke AI (atau Ctrl+V, atau tarik ke kucing)"), null, delegate { app.Ui.Post(delegate { if (!closing) PickImages(); }, null); }, "image", "gambar", "foto", "photo"));
            l.Add(Cmd("settings", L.T("Set up the AI, the cat and the Meong app", "Atur AI, kucing, dan aplikasi Meong"), null, delegate { Later(2, null); }, "setting", "setelan", "pengaturan", "config"));
            l.Add(Cmd(L.T("look", "tampilan"), L.T("Transparency, color, background image", "Transparansi, warna, dan gambar background chat"), null, delegate { app.Ui.Post(delegate { if (!closing) ShowStatus(2, StatusPanel.PLook); }, null); }, "look", "tampilan", "background", "latar", "transparan"));
            l.Add(Cmd("pin", Pinned ? L.T("Unpin, the chat goes back to the cat", "Lepas pin, chat balik ke kucing") : L.T("Chat stays visible while you use other apps", "Chat tetap kelihatan walau buka app lain"), null, delegate { SetPin(!Pinned); }, "unpin", "tempel"));
            l.Add(Cmd(L.T("size", "ukuran"), L.T("Size of this chat, or fill the screen", "Ukuran chat ini, atau satu layar penuh"), Sizes, SetSize, "size", "ukuran", "maximize", "fullscreen"));
            l.Add(Cmd("font", L.T("Font size of the chat (Ctrl + and Ctrl -)", "Ukuran font chat (Ctrl + dan Ctrl -)"), FontSizes, delegate(string v) { SetFont(int.Parse(v)); }, "huruf", "zoom"));
            if (!k.Ai.StartsWith("custom:")) l.Add(Cmd("permissions", L.T("Set what the AI may do", "Atur izin AI"), Modes, SetIzin, "izin"));
            l.Add(Cmd("status", L.T("Account, model and MCP servers", "Akun, model, dan server MCP"), null, delegate { Later(0, null); }));
            l.Add(Cmd("token", L.T("Tokens of this chat, limits left", "Token obrolan ini dan sisa limit"), null, delegate { Later(1, null); }, "limit"));
            if (cl) l.Add(Cmd(L.T("saver", "hemat"), app.Cfg.Saver ? L.T("Turn the token saver off", "Matiin hemat token") : L.T("Use fewer tokens in new chats", "Hemat token di obrolan baru"), null, delegate { Info(FlipSaver()); }, "saver", "hemat"));
            if (cl) l.Add(Cmd("sync", app.Cfg.Sync ? L.T("Stop showing chats in the Claude app", "Berhenti nampilin obrolan di app Claude") : L.T("Chats also in the Claude app and on the web", "Obrolan juga ada di app Claude dan web"), null, delegate { Info(FlipSync()); }, "sinkron"));
            l.Add(Cmd("new", L.T("Start a new chat", "Mulai obrolan baru"), null, delegate { pet.NewChat(); }, "clear"));
            l.Add(Cmd("history", L.T("Open an earlier chat", "Buka lagi obrolan lama"), Chats, delegate(string v) { ChatLog c = ChatStore.All().Find(delegate(ChatLog x) { return x.Key == v; }); if (c != null) pet.Resume(c); }, "riwayat", "resume"));
            if (pet.S.Busy) l.Add(Cmd("stop", L.T("Stop the current answer", "Hentikan jawaban yang lagi jalan"), null, delegate { pet.S.Stop(); }));
            l.Add(Cmd("folder", L.T("Change the working folder", "Ganti folder kerja"), null, delegate { app.PickFolder(pet); }));
            l.Add(Cmd("terminal", L.T("Continue this chat in the terminal", "Lanjutin obrolan ini di terminal"), null, delegate { Terminal(pet.S.Id); }));
            l.Add(Cmd("login", L.T("Log in or switch account in the terminal", "Login / ganti akun lewat terminal"), null, delegate { Login(); }));
            Care.Commands(l, app, pet);
            l.Add(Cmd("language", L.T("Language of Meong's menus and messages", "Bahasa menu dan pesan Meong"), Langs, delegate(string v) { app.SetLang(v == "en"); Info(L.T("Meong now uses English.", "Meong sekarang pakai bahasa Indonesia.")); }, "bahasa", "lang"));
            l.Add(Cmd(L.T("cats", "kucing"), L.T("Hide or show the cats", "Sembunyiin atau munculin kucing"), delegate
            {
                List<Choice> o = new List<Choice>(new Choice[] { new Choice(L.T("hide", "sembunyi"), L.T("hide", "sembunyi"), L.T("Cats are gone, chat still works from the tray icon", "Kucing hilang, chat tetap bisa dari ikon tray"), app.Cfg.HideCats), new Choice(L.T("show", "muncul"), L.T("show", "muncul"), L.T("Cats come back", "Kucing balik lagi"), !app.Cfg.HideCats) }); o[0].Find = "hide\nsembunyi"; o[1].Find = "show\nmuncul"; return o;
            }, delegate(string v) { app.HideCats(v == L.T("hide", "sembunyi")); }, "cats", "kucing"));
            l.Add(Cmd(L.T("remove", "hapus"), L.T("Remove this cat", "Hapus kucing ini"), null, delegate { app.Ui.Post(delegate { if (!closing) app.AskRemove(pet); }, null); }, "remove", "hapus"));
            l.Add(Cmd(L.T("quit", "keluar"), L.T("Close Meong (all cats)", "Tutup Meong (semua kucing)"), null, delegate { app.Ui.Post(delegate { app.AskQuit(); }, null); }, "exit", "quit", "keluar"));
            CliInfo i = Catalog.Get(k);
            if (i != null) foreach (Command c in i.Cmds) if (Slash.Find(l, c.Name) == null) l.Add(c);
            return l;
        }
        static Command Cmd(string name, string desc, Func<List<Choice>> options, Action<string> run, params string[] alias)
        {
            Command c = new Command(); c.Name = name; c.Desc = desc; c.Options = options; c.Run = run; c.Alias = alias; return c;
        }

        List<Choice> Sizes()
        {
            List<Choice> l = new List<Choice>(new Choice[] { new Choice("full", L.T("full", "penuh"), L.T("Fills the screen, the cats sit on the left (F11)", "Satu layar, kucing pindah ke kiri (F11)"), Big && !app.Windowed), new Choice("default", L.T("default", "bawaan"), L.T("The size it came with", "Ukuran awal"), !Big && !Custom) });
            if (Custom) l.Add(new Choice("own", L.T("own", "sendiri"), L.T("The size you gave it", "Ukuran yang lo atur"), !Big)); l[0].Find = "full\npenuh\nmax"; l[1].Find = "default\nbawaan"; return l;
        }
        static List<Choice> FontSizes(int now) { List<Choice> l = new List<Choice>(); foreach (int n in new int[] { 8, 9, 10, 11, 12, 13, 14, 16, 18, 20, 24 }) l.Add(new Choice(n.ToString(), n + " pt", n == Config.DefaultFont ? L.T("default", "bawaan") : "", n == now)); return l; }
        List<Choice> FontSizes() { return FontSizes(app.Cfg.ChatFont); }
        public void SetFont(int pt) { pt = Math.Max(Config.MinFont, Math.Min(Config.MaxFont, pt)); if (pt == app.Cfg.ChatFont) return; app.Cfg.ChatFont = pt; app.Cfg.Save(); app.Relook(); }
        bool FontKey(Keys k)
        {
            if ((k & Keys.Modifiers & ~Keys.Shift) != Keys.Control) return false; Keys c = k & Keys.KeyCode;
            if (c == Keys.Oemplus || c == Keys.Add) SetFont(ty.Pt + 1); else if (c == Keys.OemMinus || c == Keys.Subtract) SetFont(ty.Pt - 1); else if (c == Keys.D0 || c == Keys.NumPad0) SetFont(Config.DefaultFont); else return false;
            return true;
        }

        // ---------------------------------------------------------------- the menu at the top: everything that isn't needed all the time, by name
        int shut = Environment.TickCount - 1000;
        void Tools()
        {
            if (Environment.TickCount - shut < 250) return; // this click just closed the menu
            ContextMenuStrip m = new ContextMenuStrip(); ToolItems(m.Items); MenuLook.On(m, app.Cfg);
            m.Closed += delegate { shut = Environment.TickCount; app.Ui.Post(delegate { m.Dispose(); }, null); };
            m.Show(more, new Point(more.Width, more.Height + S(2)), ToolStripDropDownDirection.BelowLeft);
        }
        void ToolItems(ToolStripItemCollection c)
        {
            App.Item(c, L.T("Settings…", "Pengaturan…"), false, delegate { ShowStatus(2, null); });
            App.Item(c, L.T("Chat look…", "Tampilan chat…"), false, delegate { ShowStatus(2, StatusPanel.PLook); });
            ToolStripMenuItem f = App.Item(c, L.T("Font size", "Ukuran font") + " (" + ty.Pt + ")", false, null); ToolStripItemCollection s = f.DropDownItems;
            Keyed(App.Item(s, L.T("Bigger", "Gedein"), false, delegate { SetFont(ty.Pt + 1); }), "Ctrl +").Enabled = ty.Pt < Config.MaxFont; Keyed(App.Item(s, L.T("Smaller", "Kecilin"), false, delegate { SetFont(ty.Pt - 1); }), "Ctrl -").Enabled = ty.Pt > Config.MinFont;
            Keyed(App.Item(s, L.T("Default", "Bawaan"), false, delegate { SetFont(Config.DefaultFont); }), "Ctrl 0").Enabled = ty.Pt != Config.DefaultFont; s.Add("-");
            foreach (Choice o in FontSizes()) { int n = int.Parse(o.Id); App.Item(s, o.Label, o.On, delegate { SetFont(n); }); }
            c.Add("-");
            App.Item(c, L.T("Pin: stays on top of other apps", "Pin: tetap kelihatan di atas app lain"), Pinned, delegate { SetPin(!Pinned); });
            if (Custom && !Big) App.Item(c, L.T("Back to the default size", "Balik ke ukuran bawaan"), false, DefaultSize);
            c.Add("-");
            App.Item(c, L.T("Add a cat…", "Tambah kucing…"), false, AddCat);
            App.Item(c, L.T("Remove ", "Hapus ") + pet.Cfg.Name + "…", false, delegate { app.AskRemove(pet); });
        }
        static ToolStripMenuItem Keyed(ToolStripMenuItem m, string keys) { m.ShortcutKeyDisplayString = keys; return m; }
        void AddCat() { if (App.Adds().Count == 0) Info(L.T("All cats are already here.", "Semua kucing udah di sini.")); else CatRow(delegate(StatusPanel s) { s.Add1(); }); }
        void SetSize(string v) { app.Ui.Post(delegate { if (closing) return; if (v == "full") app.Fill(pet); else if (v == "default") DefaultSize(); else app.Restore(); }, null); }
        public static List<Choice> Langs() { return new List<Choice>(new Choice[] { new Choice("en", "English", "", L.En), new Choice("id", "Bahasa Indonesia", "", !L.En) }); }
        public List<Choice> Models(bool old)
        {
            List<Choice> l = new List<Choice>(); CliInfo i = Catalog.Get(pet.Cfg); string now = pet.Cfg.Model == "" ? "default" : pet.Cfg.Model;
            if (pet.Cfg.Ai == "claude") l.Add(new Choice(Auto.Id, "Auto", L.T("Starts on Sonnet medium, moves up by itself when it gets heavy, up to Opus medium", "Mulai dari Sonnet medium, naik sendiri kalau berat, maksimal Opus medium"), now == Auto.Id));
            if (i != null && i.Models.Count > 0) { foreach (ModelInfo m in i.Models) if (old || !m.Old || m.Value == now) l.Add(new Choice(m.Value, m.Label, m.Desc, m.Value == now)); }
            else foreach (string v in new string[] { "default", "opus", "sonnet", "haiku" }) l.Add(new Choice(v, v, "", v == now));
            return l;
        }
        public void SetModel(string v)
        {
            pet.Cfg.Model = v == "default" ? "" : v; if (v == Auto.Id) pet.Cfg.Effort = ""; pet.S.Picked(); app.Cfg.Save(); pet.Refreshed(); Info("Model: " + ModelName() + L.T(". Used from the next message on.", ". Kepakai mulai pesan berikutnya.")); ToEnd();
        }
        public string ModelName()
        {
            if (Auto.On(pet.Cfg)) return "Auto (" + Auto.Name(pet.S.Rung) + ")";
            CliInfo i = Catalog.Get(pet.Cfg); ModelInfo m = i == null ? null : i.Model(pet.Cfg.Model);
            if (m == null) return pet.Cfg.Model == "" ? "default" : pet.Cfg.Model;
            return m.Value == "default" ? "default (" + m.Desc.Split('·')[0].Trim() + ")" : m.Label;
        }
        public List<Choice> Efforts()
        {
            bool au = Auto.On(pet.Cfg); CliInfo i = Catalog.Get(pet.Cfg); ModelInfo m = i == null ? null : i.Model(au ? Auto.Model(pet.S.Rung) : pet.Cfg.Model);
            List<Choice> l = new List<Choice>(); l.Add(new Choice("auto", "auto", au ? L.T("Chosen by Auto. Pick another and Auto turns off", "Diatur mode Auto. Pilih yang lain, Auto mati") : L.T("The default of the CLI", "Ikut bawaan CLI"), pet.Cfg.Effort == ""));
            foreach (string e in Config.Efforts) if (m == null || m.Efforts.Contains(e)) l.Add(new Choice(e, e, e == "low" ? L.T("Fastest", "Paling cepat") : e == "max" ? L.T("Deepest, uses the most", "Paling dalam, paling boros") : "", pet.Cfg.Effort == e));
            return l;
        }
        public List<Choice> Modes()
        {
            string ai = pet.Cfg.Ai, now = pet.S.AllowAll ? "all" : pet.Cfg.Mode; List<Choice> l = new List<Choice>();
            if (ai != "codex") l.Add(new Choice("chat", L.T("chat only", "chat aja"), L.T("No access to files or commands", "Tanpa akses file & command"), now == "chat"));
            l.Add(new Choice("ask", ai == "claude" ? L.T("ask first", "tanya dulu") : L.T("read only", "baca aja"), ai == "claude" ? L.T("Asks before changing files or running commands", "Nanya sebelum ubah file / jalanin command") : L.T("Can't change files", "Nggak bisa ubah file"), now == "ask" || (ai == "codex" && now == "chat") || (ai == "opencode" && now == "edit")));
            if (ai != "opencode") l.Add(new Choice("edit", "auto edit", ai == "claude" ? L.T("Edits files by itself, still asks for commands", "Edit file otomatis, command tetap nanya") : L.T("Edits and commands in a sandbox, without asking", "Edit & command di sandbox, tanpa nanya"), now == "edit"));
            if (ai == "claude") l.Add(new Choice("all", L.T("allow all", "izinkan semua"), L.T("Never asks, only in this chat", "Nggak nanya sama sekali, cuma obrolan ini"), now == "all"));
            return l;
        }
        /// <summary>Opens the panel inside the chat: 0 = status, 1 = tokens, 2 = settings, there with a page.</summary>
        void ShowStatus(int tab, string page)
        {
            if (Asking || asking != null || !Visible) return; if (setup != null) setup.Drop();
            if (status != null) status.Tab(tab); else { CloseMenu(); status = new StatusPanel(app, pet, this, tab); Controls.Add(status); status.BringToFront(); }
            if (page != null) status.Open(page, null, null);
            status.Take();
        }
        public void PanelClosed() { status = null; if (!closing && !IsDisposed && Visible) { input.Focus(); ToEnd(); app.Ui.Post(delegate { if (!closing && !IsDisposed && Visible) Gated(); }, null); } }
        public void Later(int tab, string page) { app.Ui.Post(delegate { if (!closing) ShowStatus(tab, page); }, null); }
        public void CatRow(Action<StatusPanel> a) { app.Ui.Post(delegate { if (closing) return; ShowStatus(2, null); if (status != null) a(status); }, null); }
        public void SetEffort(string v)
        {
            bool off = v != "auto" && Auto.On(pet.Cfg); if (off) { pet.Cfg.Model = Auto.Model(pet.S.Rung); pet.S.Picked(); }
            pet.Cfg.Effort = v == "auto" ? "" : v; app.Cfg.Save(); if (off) { pet.Refreshed(); Info(L.T("Auto is off. Model: ", "Auto mati. Model: ") + ModelName()); }
            Info("Effort: " + v + L.T(". Used from the next message on.", ". Kepakai mulai pesan berikutnya.")); ToEnd(); }
        /// <summary>Turns the token saver on or off and tells what that means for the chat that is open.</summary>
        public string FlipSaver()
        {
            app.Cfg.Saver = !app.Cfg.Saver; app.Cfg.Save(); string s = app.Cfg.Saver ? L.T("Token saver is on", "Hemat token nyala") : L.T("Token saver is off", "Hemat token mati");
            return s + (pet.S.Known == null && !pet.S.Busy ? "." : L.T(", from the next new chat on.", ", mulai obrolan baru berikutnya."));
        }
        /// <summary>Turns showing chats in the Claude app on or off, for all cats.</summary>
        public string FlipSync()
        {
            app.Cfg.Sync = !app.Cfg.Sync; app.Cfg.Save();
            if (!app.Cfg.Sync) { foreach (PetForm p in app.Pets) p.S.Unsync(); return L.T("Sync is off. What was already synced stays in your Claude account until you delete it there.", "Sinkron mati. Yang udah kesinkron tetap ada di akun Claude lo sampai dihapus di sana."); }
            return L.T("Sync is on, from your next message. Find the chat at claude.ai/code or in the Code tab of the Claude app. Replying from there works while this PC and Meong are on.", "Sinkron nyala, mulai pesan berikutnya. Obrolannya ada di claude.ai/code atau tab Code di app Claude. Balas dari sana bisa selama PC dan Meong nyala.");
        }
        bool told;
        /// <summary>Every step of the AI reads the whole chat again, so an old topic makes a new one expensive. Said once per chat.</summary>
        void LongChat()
        {
            if (told || !app.Cfg.Saver || pet.S.Length < Saver.Long) return;
            told = true; Info(L.T("\nThis chat is getting long (" + StatusPanel.Count(pet.S.Length) + " tokens), and the AI reads all of it again at every step. New topic? A new chat is cheaper: /new", "\nObrolan ini udah panjang (" + StatusPanel.Count(pet.S.Length) + " token), dan AI-nya baca ulang semuanya di tiap langkah. Ganti topik? Lebih hemat di obrolan baru: /new"));
        }
        public void SetIzin(string v) { if (v == "all") AllowNote(); pet.SetMode(v); if (v != "all") Info(L.T("Permissions: ", "Izin: ") + pet.ModeText + L.T(". Used from the next message on.", ". Kepakai mulai pesan berikutnya.")); ToEnd(); }
        public void Login()
        {
            string ai = pet.Cfg.Ai, c = Gate.Login(ai); if (Gate.Ais[2] != ai && !ai.StartsWith("custom:") && c == null) { Gate.Forget(ai); Gated(); return; }
            if (c == null) { Terminal(null); return; }
            try { Gate.Window(c, "Login " + Cli.Label(ai), app.Ui, delegate { Gate.Forget(ai); if (!closing && !IsDisposed && Visible) Gated(); }); } catch (Exception e) { Info(e.Message); }
        }
        public void Terminal(string session) { if (session != null) pet.S.Unsync(); try { Cli.OpenTerminal(pet.Cfg, session); } catch (Exception e) { Info(e.Message); } }

        void Suggest()
        {
            if (quiet) return;
            string t = input.Text; if (t.Length == 0 || t[0] != '/' || asking != null) { CloseMenu(); return; }
            Catalog.Load(pet.Cfg, app.Ui, delegate { if (!closing && !IsDisposed) Suggest(); });
            Command was = menu.Visible && menu.SelectedIndex > 0 ? rows[menu.SelectedIndex].Cmd : null; bool sub = t.IndexOf(' ') >= 0;
            rows = Slash.Rows(t, Commands()); if (rows.Count == 0) { CloseMenu(); return; }
            int at = 0; for (int i = 0; i < rows.Count; i++) if (sub ? t.EndsWith(" ") && rows[i].Pick != null && rows[i].Pick.On : was != null && rows[i].Cmd.Name == was.Name) { at = i; break; }
            menu.BeginUpdate(); menu.Items.Clear(); foreach (Row r in rows) menu.Items.Add(Caption(r)); menu.SelectedIndex = at; menu.EndUpdate();
            menu.Height = Math.Min(8, rows.Count) * menu.ItemHeight; menu.Visible = true; ToEnd();
            hint.Text = Catalog.Loading(pet.Cfg) && Catalog.Get(pet.Cfg) == null ? L.T("Getting the list of commands from the CLI…", "Lagi ngambil daftar perintah dari CLI…") : Hint1;
        }
        void CloseMenu() { menu.Visible = false; hint.Text = Hint0; }
        static string Caption(Row r) { return r.Pick != null ? r.Pick.Label : "/" + r.Cmd.Name; }

        void DrawRow(object s, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= rows.Count) return;
            Row r = rows[e.Index]; bool sel = (e.State & DrawItemState.Selected) != 0; Rectangle b = e.Bounds;
            using (SolidBrush br = new SolidBrush(sel ? th.Border : th.Panel)) e.Graphics.FillRectangle(br, b);
            TextFormatFlags f = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
            string left = Caption(r), right = r.Pick != null ? r.Pick.Desc : r.Cmd.Desc; if (r.Pick != null) left = (r.Pick.On ? "✓ " : "    ") + left;
            int w = Math.Min(b.Width - S(24), Math.Max(S(120), TextRenderer.MeasureText(e.Graphics, left, bold, new Size(int.MaxValue, b.Height), f & ~TextFormatFlags.EndEllipsis).Width + S(6)));
            TextRenderer.DrawText(e.Graphics, left, bold, new Rectangle(b.X + S(10), b.Y, w, b.Height), sel ? th.Accent : th.Text, f);
            TextRenderer.DrawText(e.Graphics, right, small, new Rectangle(b.X + S(10) + w, b.Y, Math.Max(0, b.Width - w - S(16)), b.Height), th.Dim, f);
        }

        void Fill(string s) { input.Text = s; input.SelectionStart = input.TextLength; input.Focus(); }

        /// <summary>Enter or click runs the row, Tab only completes it. Commands that need a value open their own list first.</summary>
        void Accept(Row r, bool run)
        {
            if (r.Pick != null) { if (run) { input.Clear(); Do(r.Cmd, r.Pick.Id); } else Fill("/" + r.Cmd.Name + " " + r.Pick.Id); return; }
            if (r.Cmd.Options != null || !run || r.Cmd.Hint.StartsWith("<")) { Fill("/" + r.Cmd.Name + " "); return; }
            if (r.Cmd.Run != null) { input.Clear(); Do(r.Cmd, null); return; }
            quiet = true; input.Text = "/" + r.Cmd.Name; quiet = false; CloseMenu(); input.SelectionStart = input.TextLength; Submit();
        }
        void Do(Command c, string v) { try { c.Run(v); } catch (Exception e) { App.Log(e); Info(e.Message); } if (!closing && !IsDisposed) ToEnd(); }

        /// <summary>Runs a typed command that Meong handles itself; anything else goes to the CLI.</summary>
        bool Local(string s)
        {
            string name, arg; if (!Slash.Split(s, out name, out arg)) return false;
            Command c = Slash.Find(Commands(), name); if (c == null || c.Run == null) return false;
            if (c.Options == null) { bool text = c.Hint.StartsWith("<"); if (arg.Length > 0 != text) { if (text) Fill("/" + c.Name + " "); return text; } input.Clear(); Do(c, text ? arg : null); return true; }
            if (arg.Length == 0) { Fill("/" + c.Name + " "); return true; }
            Choice p = Slash.Pick(c, arg); if (p == null) { Info(L.T("\"" + arg + "\" is not a choice of /" + c.Name + ".", "Pilihan \"" + arg + "\" nggak ada di /" + c.Name + ".")); ToEnd(); return true; }
            input.Clear(); Do(c, p.Id); return true;
        }

        void SendState() { send.Text = pet.S.Busy ? "Stop" : L.T("Send", "Kirim"); }

        // ---------------------------------------------------------------- transcript
        void Welcome() { string ai = Cli.Label(pet.Cfg.Ai); Info(L.T("Meow! How can I help?\nThis uses the account already set up in the " + ai + " CLI.", "Meong! Mau dibantu apa?\nLogin-nya ikut akun yang udah kepasang di CLI " + ai + ".")); }
        public void Restart()
        {
            bool had = Log.Items.Count > 0; Log = new ChatLog(); told = false; Wipe(); Welcome(); if (Visible) Gated();
            if (had) Info(L.T("Your last chat is saved. To go back: the history button above, or /history.", "Obrolan tadi kesimpen. Buat balik: tombol riwayat di atas, atau /history."));
            Header(); SendState(); Permission();
        }

        /// <summary>Writes the conversation to disk, including an answer that is still coming in.</summary>
        public void Keep()
        {
            if (Log.Items.Count == 0) return;
            Log.Id = pet.S.Known; Log.Cut = pet.S.Busy; Log.Saver = pet.S.Saver; Log.AllowAll = pet.S.AllowAll;
            string part = stream.ToString().TrimEnd(); if (part.Length > 0) { Log.Add("a", part); stream.Length = 0; } // only when leaving mid-answer: StreamEnd empties it first
            ChatStore.Save(Log);
        }

        /// <summary>Shows a conversation from the history; the session itself is switched by PetForm.Resume.</summary>
        public void Reopen(ChatLog c)
        {
            Log = c; told = false; Wipe();
            Native.SendMessage(log.Handle, 0xB, IntPtr.Zero, IntPtr.Zero);
            try
            {
                foreach (string[] i in c.Items)
                    if (i[0] == "u") You(i[1]);
                    else if (i[0] == "a") { Add("\n", th.Text, ty.Text, th.Bg); Markdown(i[1]); }
                    else if (i[0] == "t") Step(i[1]);
                    else if (i[0] == "i" && (i[1] == "allowed" || i[1] == "diizinkan") && Group() != null) Step(" " + i[1]);
                    else Add((i[0] == "e" ? "\n" : "  ") + i[1] + "\n", i[0] == "e" ? th.Error : th.Dim, i[0] == "e" ? ty.Text : ty.Small, th.Bg);
            }
            finally { Native.SendMessage(log.Handle, 0xB, new IntPtr(1), IntPtr.Zero); log.Repaint(); }
            Info(c.Id == null ? L.T("\nThe CLI didn't get to save this chat, so you can only read it. Your next message starts from scratch.", "\nCLI-nya nggak sempat nyimpen obrolan ini, jadi isinya cuma bisa dibaca. Pesan berikutnya mulai dari nol.")
                : c.Cut ? L.T("\nThis chat was cut off while still working. Type \"continue\" to go on.", "\nObrolan ini kepotong pas masih kerja. Ketik \"lanjut\" buat nerusin.") : L.T("\nChat reopened, just carry on.", "\nObrolan dibuka lagi, tinggal lanjutin."));
            Header(); SendState(); Permission(); ToEnd(); Undraft();
        }

        public void History()
        {
            if (asking != null) { Info(L.T("\nAnswer the permission question first, then open the history.", "\nJawab izinnya dulu, baru buka riwayat.")); ToEnd(); return; }
            if (Chats().Count == 0) { Info(L.T("\nNo other chats in the history yet.", "\nBelum ada obrolan lain di riwayat.")); ToEnd(); return; }
            if (input.TextLength > 0 && input.Text[0] != '/') draft = input.Text;
            Fill("/history ");
        }
        /// <summary>Puts back what was being typed before the history list took over the input box.</summary>
        void Undraft() { if (draft.Length == 0) return; string d = draft; draft = ""; Fill(d); }

        List<Choice> Chats()
        {
            List<Choice> l = new List<Choice>();
            foreach (ChatLog c in ChatStore.All())
            {
                if (c == Log) continue;
                string t = c.Title.Length > 30 ? c.Title.Substring(0, 29).TrimEnd() + "…" : c.Title;
                Choice o = new Choice(c.Key, t, c.Ago() + " · " + c.Cat + (c.Cut ? L.T(" · cut off", " · kepotong") : ""), false); o.Find = c.Title; l.Add(o);
            }
            return l;
        }

        /// <summary>Yes/no question on top of the chat, without the chat hiding itself.</summary>
        public bool Ask(string s)
        {
            bool yes = false; Hold(delegate { yes = Prompt.Yes(app.Cfg, this, s); }); return yes;
        }
        public void Info(string s) { Block b = new Block(); b.Note = true; b.At = log.TextLength; Add(s + "\n", th.Dim, ty.Small, th.Bg); b.Len = log.TextLength - b.At; blocks.Add(b); }

        void Add(string s, Color c, Font f, Color back)
        {
            log.Select(log.TextLength, 0); Put(s, c, f, back);
        }
        /// <summary>Writes at the caret, which ends up behind the text.</summary>
        void Put(string s, Color c, Font f, Color back)
        {
            log.SelectionColor = c; log.SelectionFont = f;
            if (back == th.Bg) log.NoFill(); else log.SelectionBackColor = back; // no fill keeps a background image visible
            log.SelectedText = s;
        }
        /// <summary>The end of the conversation is on screen.</summary>
        bool AtEnd { get { return log.GetCharIndexFromPosition(new Point(1, log.ClientSize.Height - 1)) >= log.TextLength - 2; } }
        void ScrollTo(int at) { Point p = log.Scrolled; p.Y = Math.Max(0, p.Y + log.GetPositionFromCharIndex(at).Y); log.Scrolled = p; }
        /// <summary>How wide a line of the conversation can be.</summary>
        int Column { get { return log.RightMargin > 0 ? log.RightMargin : log.Width - SystemInformation.VerticalScrollBarWidth; } }
        public void ToEnd() { if (Visible) { log.Select(log.TextLength, 0); log.ScrollToCaret(); } }

        // ---------------------------------------------------------------- your messages (on a colored field) and the steps of the AI (folded)
        /// <summary>A part of the transcript that is more than text: a message of the user, steps, a note of Meong itself, or something inside an answer (Code, Quote, Rule, Grid).</summary>
        sealed class Block { public int At, Len, Head, Wide; public List<string> Steps; public bool Open, Note, Code, Quote, Rule; public Grid Grid; public bool Inside { get { return Code || Quote || Rule || Grid != null; } } }
        readonly List<Block> blocks = new List<Block>();

        void Wipe() { blocks.Clear(); streamAt = -1; stream.Length = 0; log.Clear(); }

        void You(string s)
        {
            Add("\n", th.Text, ty.Text, th.Bg); Block b = new Block(); b.At = log.TextLength;
            log.SelectionIndent = S(12); log.SelectionRightIndent = S(18); Add(s.Replace("\r\n", "\n") + "\n", th.Text, ty.Text, th.Bg); b.Len = log.TextLength - b.At; blocks.Add(b);
            log.SelectionIndent = log.SelectionRightIndent = 0; Add("\n", th.Dim, ty.Gap, th.Bg);
        }

        /// <summary>Paints the fields behind the user's messages and code, and the lines of quotes and rules. Positions are asked from the transcript, so they follow scrolling and wrapping.</summary>
        void Bubbles(Graphics g)
        {
            if (!log.IsHandleCreated) return;
            g.SetClip(new Rectangle(0, log.Top, wall.Width, log.Height)); g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            if (log.See && app.Cfg.TextPlate > 0) Plates(g);
            using (SolidBrush bar = new SolidBrush(th.Accent), soft = new SolidBrush(th.Border))
                foreach (Block b in blocks)
                {
                    if (b.Steps != null || b.Note || b.Grid != null) continue; int last = (b.Code ? ty.Mono : b.Rule ? ty.Gap : ty.Text).Height;
                    int y = log.GetPositionFromCharIndex(b.At).Y, end = log.GetPositionFromCharIndex(b.At + b.Len - 1).Y + last; if (end < -S(8) || y > log.Height + S(8)) continue;
                    Rectangle r = new Rectangle(log.Left, log.Top + y - S(5), Column - S(6), end - y + S(10));
                    if (b.Rule) g.FillRectangle(soft, r.X, log.Top + (y + end) / 2, r.Width, Math.Max(1, S(1)));
                    else if (b.Quote) g.FillRectangle(soft, r.X + S(2), log.Top + y, S(3), end - y);
                    else if (b.Code) StatusPanel.Pill(g, r, S(10), th.Code, true);
                    else { StatusPanel.Pill(g, r, S(12), th.Bubble, true); g.FillRectangle(bar, r.X, r.Y + S(6), S(3), r.Height - S(12)); }
                }
            g.ResetClip(); g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.Default;
        }

        /// <summary>With a background image: a field behind everything between the user's messages, so the text stays readable on any part of the image.</summary>
        void Plates(Graphics g)
        {
            Color c = th.Plate(app.Cfg.TextPlate); int from = 0, floor = int.MinValue;
            foreach (Block b in blocks)
            {
                if (b.Steps != null || b.Note || b.Inside) continue;
                Plate(g, c, from, b.At, floor); from = b.At + b.Len; floor = log.GetPositionFromCharIndex(from - 1).Y + ty.Text.Height + S(8); // below the field of that message
            }
            Plate(g, c, from, log.TextLength, floor);
        }
        void Plate(Graphics g, Color c, int from, int to, int floor)
        {
            if (to <= from || log.GetPositionFromCharIndex(from).Y > log.Height || log.GetPositionFromCharIndex(to).Y < -S(40)) return;
            while (from < to && log.Part(from, from + 1) == "\n") from++; // empty lines around the text stay free
            while (to > from && log.Part(to - 1, to) == "\n") to--;
            if (to <= from) return;
            int y = Math.Max(floor, log.GetPositionFromCharIndex(from).Y - S(4)), last = log.GetPositionFromCharIndex(to - 1).Y, end = to + 1 <= log.TextLength ? log.GetPositionFromCharIndex(to + 1).Y : 0; // where the next line starts
            if (end <= last) end = last + ty.Text.Height;
            y = Math.Max(y, -S(40)); end = Math.Min(end + S(4), log.Height + S(40)); if (end <= y) return;
            StatusPanel.Pill(g, new Rectangle(log.Left - S(8), log.Top + y, Column + S(8), end - y), S(12), c, true);
        }

        /// <summary>The steps at the very end of the transcript; null when something else was written after them.</summary>
        Block Group() { Block b = blocks.Count > 0 ? blocks[blocks.Count - 1] : null; return b != null && b.Steps != null && b.At + b.Len == log.TextLength ? b : null; }
        /// <summary>Adds a step to the group at the end, or starts a new group. A step that starts with a space is a note and is not counted.</summary>
        void Step(string s)
        {
            Block b = Group(); if (b == null) { b = new Block(); b.At = log.TextLength; b.Steps = new List<string>(); blocks.Add(b); }
            b.Steps.Add(s); Draw(b);
        }
        void Draw(Block b)
        {
            int was = b.Len; log.Select(b.At, b.Len); log.ReadOnly = false; if (was > 0) log.SelectedText = "";
            Put((b.Open ? "▼ " : "► ") + Steps.Sum(b.Steps) + "\n", th.Dim, ty.Small, th.Bg); b.Head = log.SelectionStart - b.At;
            if (b.Open) { log.SelectionIndent = S(16); foreach (string s in b.Steps) Put(s + "\n", th.Dim, ty.Small, th.Bg); log.SelectionIndent = 0; }
            log.ReadOnly = true; Moved(b, was);
        }
        /// <summary>A part was written again: what is behind it moves along.</summary>
        void Moved(Block b, int was)
        {
            b.Len = log.SelectionStart - b.At; int d = b.Len - was;
            foreach (Block o in blocks) if (o.At > b.At) o.At += d;
            if (streamAt > b.At) streamAt += d;
        }
        void Draw(Block b, Grid g)
        {
            int was = b.Len; log.Select(b.At, b.Len); log.ReadOnly = false; if (was > 0) log.SelectedText = "";
            b.Wide = Column; log.SelectedRtf = g.Rtf(ty, th, b.Wide - S(16)); log.ReadOnly = true; Moved(b, was);
        }
        /// <summary>The columns of the tables follow the width of the chat.</summary>
        void Refit()
        {
            List<Block> l = blocks.FindAll(delegate(Block b) { return b.Grid != null && b.Wide != Column; }); if (closing || l.Count == 0) return;
            bool end = AtEnd; int top = log.GetCharIndexFromPosition(new Point(1, 1));
            Frozen(delegate { foreach (Block b in l) Draw(b, b.Grid); if (!end) ScrollTo(top); }); if (end) ToEnd();
        }
        void Flip(Block b) { Point at = log.Scrolled; b.Open = !b.Open; Frozen(delegate { Draw(b); log.Scrolled = at; }); if (status == null) input.Focus(); }
        void Frozen(Action a)
        {
            Native.SendMessage(log.Handle, 0xB, IntPtr.Zero, IntPtr.Zero);
            try { a(); } finally { Native.SendMessage(log.Handle, 0xB, new IntPtr(1), IntPtr.Zero); log.Repaint(); }
        }
        /// <summary>The group whose summary line is at this point.</summary>
        Block Head(Point p)
        {
            foreach (Block b in blocks)
                if (b.Steps != null && p.Y >= log.GetPositionFromCharIndex(b.At).Y && p.Y < log.GetPositionFromCharIndex(b.At + b.Head - 1).Y + ty.Small.Height) return b;
            return null;
        }

        void CopyItems(ToolStripItemCollection c, Point at)
        {
            string one = Said(at), whole = log.Text.Trim(); Action back = delegate { if (status == null) input.Focus(); };
            int i = log.GetCharIndexFromPosition(at); Block k = blocks.Find(delegate(Block b) { return (b.Code || b.Grid != null) && i >= b.At && i < b.At + b.Len; });
            if (k != null) { string part = log.Part(k.At, k.At + k.Len).TrimEnd(); App.Item(c, k.Code ? L.T("Copy this code", "Salin kode ini") : L.T("Copy this table", "Salin tabel ini"), false, delegate { TextMenu.Copy(part); back(); }); }
            App.Item(c, L.T("Copy this message", "Salin pesan ini"), false, delegate { TextMenu.Copy(one); back(); }).Enabled = one.Length > 0;
            App.Item(c, L.T("Copy the whole chat", "Salin semua obrolan"), false, delegate { TextMenu.Copy(whole); back(); }).Enabled = whole.Length > 0;
        }
        /// <summary>The message at this point: one of the user, the steps under a summary line, or the part of the answer between those.</summary>
        string Said(Point p)
        {
            int i = log.GetCharIndexFromPosition(p), from = 0, to = log.TextLength;
            foreach (Block b in blocks)
            {
                if (b.Inside) continue;
                if (i >= b.At + b.Len) from = Math.Max(from, b.At + b.Len);
                else if (i < b.At) to = Math.Min(to, b.At);
                else if (b.Steps != null) return string.Join("\n", b.Steps.ToArray());
                else { from = b.At; to = b.At + b.Len; break; }
            }
            return log.Part(from, to).Trim();
        }

        public void Stream(string s)
        {
            if (streamAt < 0) { Add("\n", th.Text, ty.Text, th.Bg); streamAt = log.TextLength; stream.Length = 0; }
            stream.Append(s); Add(s, th.Text, ty.Text, th.Bg); ToEnd();
        }

        /// <summary>A block is complete: replace the raw text with a lightly formatted version.</summary>
        public void StreamEnd()
        {
            if (streamAt < 0) return;
            string text = stream.ToString().TrimEnd();
            Native.SendMessage(log.Handle, 0xB, IntPtr.Zero, IntPtr.Zero);
            try
            {
                log.Select(streamAt, log.TextLength - streamAt); log.ReadOnly = false; log.SelectedText = ""; log.ReadOnly = true; blocks.RemoveAll(delegate(Block b) { return b.Note && b.At >= streamAt; });
                Markdown(text); streamAt = -1; stream.Length = 0;
                if (log.TextLength > 300000)
                {
                    int cut = 100000; foreach (Block b in blocks) if (b.At < cut && b.At + b.Len > cut) cut = b.At + b.Len; // never through the middle of a table
                    log.Select(0, cut); log.ReadOnly = false; log.SelectedText = ""; log.ReadOnly = true; blocks.RemoveAll(delegate(Block b) { return b.At < cut; }); foreach (Block b in blocks) b.At -= cut;
                }
            }
            finally { Native.SendMessage(log.Handle, 0xB, new IntPtr(1), IntPtr.Zero); log.Repaint(); }
            if (text.Length > 0) { Log.Add("a", text); Keep(); }
            ToEnd();
        }

        static readonly Regex Fence = new Regex("^\\s*(```+|~~~+)"), Heading = new Regex("^#{1,6}\\s+(.*?)\\s*#*$"), Line3 = new Regex("^\\s*([-*_])(\\s*\\1){2,}\\s*$"), Bullet = new Regex("^(\\s*)([-*+]|\\d{1,4}[.)])\\s+(.*)$"), Quoted = new Regex("^\\s*>\\s?(.*)$");
        const double Airy = 1.12; // distance between the lines of an answer

        /// <summary>Writes an answer: headings, lists, quotes, code and tables look like what they are.</summary>
        void Markdown(string s)
        {
            string[] l = s.Replace("\r\n", "\n").Split('\n'); bool blank = true; Block quote = null; log.Select(log.TextLength, 0);
            for (int i = 0; i < l.Length; i++)
            {
                Match m = Fence.Match(l[i]);
                if (m.Success)
                {
                    string mark = m.Groups[1].Value; int from = ++i; while (i < l.Length && !(l[i].Trim().StartsWith(mark) && l[i].Trim().Trim(mark[0]).Length == 0)) i++;
                    Code(l, from, Math.Min(i, l.Length)); quote = null; blank = false; continue;
                }
                if (l[i].Trim().Length == 0) { if (!blank) { log.Lines0(); Add("\n", th.Text, ty.Gap, th.Bg); } blank = true; quote = null; continue; }
                Grid g = Grid.Read(l, ref i); if (g != null) { log.Lines0(); Block b = new Block(); b.At = log.TextLength; b.Grid = g; blocks.Add(b); Draw(b, g); log.Select(log.TextLength, 0); log.Lines0(); quote = null; blank = false; continue; }
                if ((m = Quoted.Match(l[i])).Success)
                {
                    if (quote == null) { quote = new Block(); quote.Quote = true; quote.At = log.TextLength; blocks.Add(quote); }
                    log.Lines(S(14), 0, 0, 0, 0, Airy); Runs(m.Groups[1].Value, th.Dim); quote.Len = log.TextLength - quote.At; blank = false; continue;
                }
                quote = null;
                if ((m = Heading.Match(l[i])).Success)
                {
                    int n = l[i].TrimStart().IndexOf(' '); log.Lines(0, 0, 0, blank ? S(4) : S(10), S(3), 1); Add(Run.Plain(m.Groups[1].Value) + "\n", th.Text, n == 1 ? ty.H1 : n == 2 ? ty.H2 : ty.H3, th.Bg);
                }
                else if (Line3.IsMatch(l[i])) { log.Lines0(); Block b = new Block(); b.Rule = true; b.At = log.TextLength; Add("\n", th.Text, ty.Gap, th.Bg); b.Len = 1; blocks.Add(b); }
                else if ((m = Bullet.Match(l[i])).Success)
                {
                    string sign = m.Groups[2].Value, pre = m.Groups[1].Value.Replace("\t", "    "), mark = pre + (char.IsDigit(sign[0]) ? sign : "•") + " ", rest = m.Groups[3].Value;
                    if (rest.StartsWith("[ ] ")) rest = "☐ " + rest.Substring(4); else if (rest.StartsWith("[x] ") || rest.StartsWith("[X] ")) rest = "☑ " + rest.Substring(4);
                    int hang = TextRenderer.MeasureText(mark + "|", ty.Text, Size.Empty, TextFormatFlags.NoPadding).Width - TextRenderer.MeasureText("|", ty.Text, Size.Empty, TextFormatFlags.NoPadding).Width;
                    log.Lines(S(6) + S(5) * Math.Min(12, pre.Length), hang, 0, 0, S(2), Airy); Add(mark, th.Text, ty.Text, th.Bg); Runs(rest, th.Text);
                }
                else { log.Lines(0, 0, 0, 0, 0, Airy); Runs(l[i], th.Text); }
                blank = false;
            }
            log.Select(log.TextLength, 0); log.Lines0();
        }
        void Runs(string s, Color c)
        {
            foreach (Run r in Run.Of(s)) Add(r.Text, r.Kind == 'c' ? th.Text : c, r.Kind == 'b' ? ty.Bold : r.Kind == 'i' ? ty.Italic : r.Kind == 'c' ? ty.Mono : ty.Text, r.Kind == 'c' ? th.Code : th.Bg);
            Add("\n", c, ty.Text, th.Bg);
        }
        /// <summary>Lines of code, on a field of their own.</summary>
        void Code(string[] l, int from, int to)
        {
            if (from >= to) return; log.Lines0(); Add("\n", th.Text, ty.Gap, th.Bg);
            Block b = new Block(); b.Code = true; b.At = log.TextLength; log.Lines(S(10), 0, S(16), 0, 0, 1);
            Add(string.Join("\n", l, from, to - from) + "\n", th.Text, ty.Mono, th.Bg); b.Len = log.TextLength - b.At; blocks.Add(b); log.Lines0(); Add("\n", th.Text, ty.Gap, th.Bg);
        }

        public void ToolLine(string s) { StreamEnd(); Frozen(delegate { Step(s); }); Log.Add("t", s); Keep(); ToEnd(); }

        public void Done(bool ok, string err)
        {
            StreamEnd(); if (!ok && !string.IsNullOrEmpty(err)) { Add("\n" + err + "\n", th.Error, ty.Text, th.Bg); Log.Add("e", err); }
            if (ok) LongChat(); else { Gate.Forget(pet.Cfg.Ai); if (Visible) Gated(); } // perhaps the login ran out
            Keep(); SendState(); ToEnd();
        }

        void OnLink(object s, LinkClickedEventArgs e)
        {
            Uri u; // web links only: never let a reply open files or custom app protocols
            if (Uri.TryCreate(e.LinkText, UriKind.Absolute, out u) && (u.Scheme == "http" || u.Scheme == "https")) System.Diagnostics.Process.Start(u.AbsoluteUri);
        }

        // ---------------------------------------------------------------- permission prompt
        public void Permission()
        {
            PermReq r = pet.S.Pending.Count > 0 ? pet.S.Pending[0] : null;
            if (r == asking) return;
            asking = r; if (r != null) { CloseMenu(); if (status != null) status.Close(); } // the panel would cover the question
            if (r == null) { perm.Visible = false; if (Visible && (!Pinned || Form.ActiveForm == this)) input.Focus(); ToEnd(); return; }
            AskTitle();
            StringBuilder b = new StringBuilder();
            Dictionary<string, object> d = r.Input as Dictionary<string, object>;
            if (d != null) foreach (KeyValuePair<string, object> k in d)
                {
                    string v = k.Value as string ?? Json.Write(k.Value);
                    b.Append(Session.Safe(k.Key)).Append(v.IndexOf('\n') >= 0 ? ":\n" : ": ").Append(Session.Safe(v)).Append('\n');
                }
            if (!r.Up) permBox.Text = b.ToString().Replace("\r\n", "\n").Replace("\n", "\r\n"); permBox.Select(0, 0);
            yes.Enabled = no.Enabled = all.Enabled = false; arm.Stop(); arm.Start(); perm.Visible = true; ToEnd();
        }
        void AllowNote() { Info(L.T("  Everything in this chat is allowed automatically. Turn off: /permissions", "  Semua izin di obrolan ini dikasih otomatis. Matiin: /permissions")); ToEnd(); }
        /// <summary>Tells in the chat that the model "Auto" changed its level.</summary>
        public void Climb(string s)
        {
            StreamEnd(); if (s != null) { Add("  " + s + "\n", th.Dim, ty.Small, th.Bg); Log.Add("i", s); }
            Keep(); SendState(); ToEnd();
        }
        void Answer(bool allow)
        {
            PermReq r = asking; if (r == null) return; if (r.Up && !allow) { Climb(L.T("Stays on ", "Tetap di ") + Auto.Name(Auto.Top)); pet.S.Answer(r, false); return; } if (r.Up) { pet.S.Answer(r, true); return; }
            if (allow && Group() != null) Frozen(delegate { Step(" " + L.T("allowed", "diizinkan")); });
            else Add("  " + (allow ? L.T("allowed", "diizinkan") : L.T("denied", "ditolak")) + "\n", allow ? th.Dim : th.Error, ty.Small, th.Bg);
            Log.Add("i", allow ? L.T("allowed", "diizinkan") : L.T("denied", "ditolak")); pet.S.Answer(r, allow);
        }
    }
}
