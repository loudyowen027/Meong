using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace Meong
{
    enum Ready { Unknown, Missing, Out, In }

    /// <summary>Whether an AI can be used: is its CLI on this PC, and is somebody logged in. Installing and logging in happen in a window of the CLI's own maker; Meong never sees a password.</summary>
    static class Gate
    {
        public static readonly string[] Ais = { "claude", "codex", "opencode" };
        static readonly Dictionary<string, Ready> known = new Dictionary<string, Ready>(); static readonly HashSet<string> skipped = new HashSet<string>(); // only used by the UI thread
        public static Func<string, Ready> Fake; // tests

        public static Ready Known(string ai) { Ready r; return known.TryGetValue(ai, out r) ? r : Ready.Unknown; }
        public static bool Asked(string ai) { return known.ContainsKey(ai); }
        /// <summary>True when the AI surely cannot answer and the user did not choose to go on anyway.</summary>
        public static bool Shut(string ai) { Ready r = Known(ai); return (r == Ready.Missing || r == Ready.Out) && !skipped.Contains(ai); }
        public static void Skip(string ai) { skipped.Add(ai); }
        public static void Forget(string ai) { known.Remove(ai); skipped.Remove(ai); }

        /// <summary>Looks it up in the background, then calls done on the UI thread.</summary>
        public static void Check(string ai, SynchronizationContext ui, Action done)
        {
            Thread t = new Thread(delegate()
            {
                Ready r = Ready.Unknown; try { r = Read(ai); } catch (Exception e) { App.Log(e); }
                ui.Post(delegate { known[ai] = r; done(); }, null);
            }, 512 * 1024);
            t.IsBackground = true; t.Start();
        }

        /// <summary>Blocks for a moment. Unknown = the CLI gave no clear answer, for example an old version; then Meong doesn't stand in the way.</summary>
        static Ready Read(string ai)
        {
            if (Fake != null) return Fake(ai);
            string exe = Cli.Find(ai); if (exe == null) return Ready.Missing;
            if (ai != "claude" && ai != "codex") return Ready.In; // opencode also has models without an account, and asks for one itself
            int code; string s = Ask(exe, ai == "claude" ? "auth status" : "login status", out code);
            if (ai == "codex") return code == 0 ? Ready.In : s.IndexOf("not logged in", StringComparison.OrdinalIgnoreCase) >= 0 ? Ready.Out : Ready.Unknown;
            int a = s.IndexOf('{'), b = s.LastIndexOf('}'); if (a < 0 || b < a) return Ready.Unknown;
            object o; try { o = Json.Parse(s.Substring(a, b - a + 1)); } catch (FormatException) { return Ready.Unknown; }
            object v = Json.Get(o, "loggedIn"); return v is bool ? (bool)v ? Ready.In : Ready.Out : Ready.Unknown;
        }

        static string Ask(string exe, string args, out int code)
        {
            ProcessStartInfo si = new ProcessStartInfo(exe, args); si.UseShellExecute = false; si.CreateNoWindow = true; si.WorkingDirectory = Config.Home;
            si.RedirectStandardInput = si.RedirectStandardOutput = si.RedirectStandardError = true; si.StandardOutputEncoding = si.StandardErrorEncoding = new UTF8Encoding(false); Cli.CleanEnv(si);
            StringBuilder b = new StringBuilder(); DataReceivedEventHandler add = delegate(object s, DataReceivedEventArgs e) { if (e.Data != null) lock (b) b.Append(e.Data).Append('\n'); };
            code = -1; IntPtr job = Native.NewKillJob();
            try
            {
                using (Process p = Process.Start(si))
                {
                    if (!Native.AssignProcessToJobObject(job, p.Handle) && !p.HasExited) { p.Kill(); return ""; }
                    p.OutputDataReceived += add; p.ErrorDataReceived += add; p.BeginOutputReadLine(); p.BeginErrorReadLine(); p.StandardInput.Close();
                    if (!p.WaitForExit(15000)) return "";
                    p.WaitForExit(); code = p.ExitCode; lock (b) return b.ToString();
                }
            }
            finally { Native.CloseHandle(job); }
        }

        static string Sys(params string[] p) { string s = Environment.SystemDirectory; foreach (string x in p) s = Path.Combine(s, x); return s; }
        /// <summary>The installer of the maker of the CLI, as its own documentation gives it. Null = there is none that works without other tools here.</summary>
        public static string Installer(string ai)
        {
            string ps = "\"" + Sys("WindowsPowerShell", "v1.0", "powershell.exe") + "\" -NoProfile -ExecutionPolicy Bypass -Command \"irm {0} | iex\"";
            if (ai == "claude") return string.Format(ps, "https://claude.ai/install.ps1");
            if (ai == "codex") return string.Format(ps, "https://chatgpt.com/codex/install.ps1");
            string w = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "WindowsApps", "winget.exe");
            return ai == "opencode" && File.Exists(w) ? "\"" + w + "\" install --id Anomaly.OpenCode --exact" : null;
        }
        public static string Login(string ai) { string exe = Cli.Find(ai); return exe == null ? null : ai == "claude" ? "\"" + exe + "\" auth login" : ai == "codex" ? "\"" + exe + "\" login" : null; }

        /// <summary>Runs it in a window the user can see, which only stays open after an error. done comes on the UI thread when the window is gone.</summary>
        public static void Window(string command, string title, SynchronizationContext ui, Action done)
        {
            ProcessStartInfo si = new ProcessStartInfo(Sys("cmd.exe"), "/d /s /c \"title " + title + "& call " + command + " & if errorlevel 1 pause\"");
            si.UseShellExecute = false; si.WorkingDirectory = Config.Home; Cli.CleanEnv(si); si.EnvironmentVariables["CODEX_NON_INTERACTIVE"] = "1"; // its installer would ask to start Codex right away
            Process p = Process.Start(si);
            Thread t = new Thread(delegate() { using (p) p.WaitForExit(); ui.Post(delegate { done(); }, null); }, 256 * 1024); t.IsBackground = true; t.Start();
        }
    }

    /// <summary>Lies over the chat until the cat has an AI that works: choose one, install it, log in.</summary>
    sealed class SetupPanel : Panel
    {
        sealed class Card { public string Ai; public Panel Box; public Label Name, About, State; public Button Go; }
        readonly App app; readonly PetForm pet; readonly ChatForm chat; Theme th;
        readonly Label head = new Label(), text = new Label(), foot = new Label(); readonly Button again, skip; readonly List<Card> cards = new List<Card>();
        readonly Font bold, big = new Font("Segoe UI", 12f, FontStyle.Bold), small = new Font("Segoe UI", 8.25f); string busy, note; bool closed;
        static int S(int v) { return App.S(v); }

        public SetupPanel(App a, PetForm p, ChatForm c)
        {
            app = a; pet = p; chat = c; Font = new Font("Segoe UI", 9.5f); bold = new Font(Font, FontStyle.Bold); AutoScroll = true;
            Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right | AnchorStyles.Bottom;
            head.Font = big; text.Font = foot.Font = small; head.UseMnemonic = text.UseMnemonic = foot.UseMnemonic = false;
            foreach (string ai in Gate.Ais)
            {
                Card k = new Card(); k.Ai = ai; k.Box = new Panel(); k.Name = new Label(); k.About = new Label(); k.State = new Label(); k.Go = Btn();
                k.Name.Font = bold; k.About.Font = k.State.Font = small; k.Name.AutoEllipsis = k.About.AutoEllipsis = k.State.AutoEllipsis = true; k.Go.Font = bold;
                k.Go.Click += delegate { Step(k.Ai); }; k.Box.Controls.AddRange(new Control[] { k.Name, k.About, k.State, k.Go }); cards.Add(k); Controls.Add(k.Box);
            }
            again = Btn(); skip = Btn(); again.Click += delegate { note = null; foreach (string x in Gate.Ais) Gate.Forget(x); Show0(); Look(); }; skip.Click += delegate { Gate.Skip(pet.Cfg.Ai); Shut(); };
            Controls.AddRange(new Control[] { head, text, foot, again, skip }); Relook(); Words(); Look();
        }
        static Button Btn() { Button b = new Button(); b.FlatStyle = FlatStyle.Flat; b.FlatAppearance.BorderSize = 0; b.UseMnemonic = false; b.Cursor = Cursors.Hand; return b; }

        public void Relook()
        {
            th = Theme.For(app.Cfg); BackColor = th.Bg; ForeColor = th.Text; text.ForeColor = th.Dim;
            foreach (Card k in cards) { k.Box.BackColor = th.Panel; k.About.ForeColor = th.Dim; k.Go.BackColor = th.Accent; k.Go.ForeColor = th.Bg; k.Go.FlatAppearance.MouseOverBackColor = ControlPaint.Light(th.Accent, 0.2f); }
            foreach (Button b in new Button[] { again, skip }) { b.BackColor = th.Panel; b.ForeColor = th.Text; b.FlatAppearance.MouseOverBackColor = th.Border; }
            if (IsHandleCreated) { Bars(); Show0(); }
        }
        void Bars() { Native.SetWindowTheme(Handle, th.Dark ? "DarkMode_Explorer" : null, null); }
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Bars(); }

        public void Words()
        {
            AccessibleName = head.Text = L.T("Pick an AI for ", "Pilih AI buat ") + pet.Cfg.Name;
            text.Text = L.T("The cat is only the chat, an AI of your choice gives the answers. You log in with your own account, in a window of that AI.", "Kucingnya cuma tempat ngobrol, yang jawab AI pilihan lo. Login pakai akun lo sendiri, di jendela punya AI itu.");
            cards[0].About.Text = L.T("Needs a paid Claude plan or an API account", "Butuh Claude berbayar atau akun API");
            cards[1].About.Text = L.T("Uses your ChatGPT account or API key", "Pakai akun ChatGPT atau API key");
            cards[2].About.Text = L.T("Works with many AI providers", "Bisa pakai banyak penyedia AI");
            again.Text = L.T("Check again", "Cek lagi"); skip.Text = L.T("Skip for now", "Lewati dulu"); Show0();
        }

        /// <summary>Asks every CLI again how it stands.</summary>
        void Look() { foreach (Card k in cards) Gate.Check(k.Ai, app.Ui, delegate { if (!closed) Show0(); }); }

        void Show0()
        {
            foreach (Card k in cards)
            {
                Ready r = Gate.Known(k.Ai); k.Name.Text = Cli.Label(k.Ai); bool mine = busy == k.Ai;
                k.State.Text = mine ? L.T("Waiting for the other window…", "Nunggu jendela satunya…") : r == Ready.Missing ? L.T("Not on this PC yet", "Belum ada di PC ini") : r == Ready.Out ? L.T("Installed, not logged in yet", "Udah kepasang, belum login") : r == Ready.In ? L.T("Ready to use", "Siap dipakai") : Gate.Asked(k.Ai) ? L.T("Installed", "Udah kepasang") : L.T("Checking…", "Lagi dicek…");
                k.State.ForeColor = r == Ready.In ? th.Accent : th.Text; k.Go.Enabled = busy == null;
                k.Go.Text = r == Ready.Missing ? L.T("Install", "Pasang") : r == Ready.Out ? "Login" : L.T("Use", "Pakai"); k.Go.AccessibleName = k.Go.Text + " " + k.Name.Text;
            }
            foot.Text = note ?? (busy != null ? L.T("Finish it in the window that opened. This page goes on by itself.", "Selesaiin di jendela yang kebuka. Halaman ini lanjut sendiri.") : ""); foot.ForeColor = note != null ? th.Error : th.Dim; Lay();
        }

        void Step(string ai)
        {
            if (busy != null) return; note = null; Ready r = Gate.Known(ai);
            if (r == Ready.Missing)
            {
                string c = Gate.Installer(ai);
                if (c == null) { Open("https://opencode.ai/docs"); note = L.T("Install it as shown on the page that opened, then press Check again.", "Pasang sesuai halaman yang kebuka, terus pencet Cek lagi."); Show0(); return; }
                Run(ai, c, L.T("Installing ", "Pasang ") + Cli.Label(ai), true);
            }
            else if (r == Ready.Out) Run(ai, Gate.Login(ai), "Login " + Cli.Label(ai), false);
            else Take(ai);
        }

        void Run(string ai, string command, string title, bool install)
        {
            if (command == null) { Look(); return; }
            busy = ai; Show0();
            try { Gate.Window(command, title, app.Ui, delegate { if (!closed) Gate.Check(ai, app.Ui, delegate { if (!closed) After(ai, install); }); }); }
            catch (Exception e) { App.Log(e); busy = null; note = e.Message; Show0(); }
        }

        void After(string ai, bool install)
        {
            busy = null; Ready r = Gate.Known(ai);
            if (install && r == Ready.Out) { Step(ai); return; } // straight on to logging in
            if (r == Ready.In || r == Ready.Unknown && !install) { Take(ai); return; }
            note = install ? L.T("That didn't get installed. Try again, or install it yourself and press Check again.", "Belum kepasang. Coba lagi, atau pasang sendiri terus pencet Cek lagi.") : L.T("Not logged in yet. Try again.", "Belum login. Coba lagi ya.");
            Show0(); if (!chat.Visible) pet.OpenChat();
        }

        void Take(string ai)
        {
            bool other = pet.Cfg.Ai != ai; if (other) { app.SetAi(pet, ai); if (pet.Cfg.Ai != ai) return; }
            Shut(); pet.OpenChat(); chat.Info(Cli.Label(ai) + L.T(" is connected. Say hi!", " udah nyambung. Sapa aja!") + (ai == "opencode" ? L.T("\nTo add a provider: open opencode in the terminal (/terminal) and type /connect.", "\nBuat nambah penyedia AI: buka opencode di terminal (/terminal), terus ketik /connect.") : "")); chat.ToEnd();
        }
        void Open(string url) { try { using (Process.Start(url)) { } } catch (Exception e) { App.Log(e); } }
        void Shut() { if (closed) return; closed = true; chat.SetupClosed(); Parent.Controls.Remove(this); Dispose(); }
        /// <summary>The cat got another AI or the chat is going away.</summary>
        public void Drop() { Shut(); }

        protected override void OnResize(EventArgs e) { base.OnResize(e); if (skip != null) Lay(); }
        bool laying;
        void Lay() { if (cards.Count < 3 || Width < 10 || laying) return; laying = true; if (Lay(Width) > Height) Lay(Width - SystemInformation.VerticalScrollBarWidth); laying = false; }
        int Lay(int wide)
        {
            SuspendLayout(); int m = Math.Max(S(14), (wide - S(560)) / 2), w = wide - 2 * m, y = S(12) + AutoScrollPosition.Y;
            TextFormatFlags f = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix; Func<Label, int> tall = delegate(Label l) { return l.Text == "" ? 0 : TextRenderer.MeasureText(l.Text, l.Font, new Size(w - S(6), 0), f).Height + S(6); };
            head.SetBounds(m, y, w, S(26)); y += S(28); int h = tall(text); text.SetBounds(m, y, w, h); y += h + S(4);
            foreach (Card k in cards)
            {
                k.Box.SetBounds(m, y, w, S(66)); int b = S(84), t = w - b - S(30);
                k.Name.SetBounds(S(8), S(6), t, S(20)); k.About.SetBounds(S(8), S(26), t, S(16)); k.State.SetBounds(S(8), S(43), t, S(16)); k.Go.SetBounds(w - b - S(10), S(18), b, S(30)); y += S(72);
            }
            h = Math.Max(S(16), tall(foot)); foot.SetBounds(m, y, w, h); y += h + S(6);
            again.SetBounds(m, y, S(110), S(28)); skip.SetBounds(m + S(118), y, S(120), S(28)); int all = y - AutoScrollPosition.Y + S(38); AutoScrollMinSize = new Size(0, all); ResumeLayout(); return all;
        }
        protected override void Dispose(bool d) { closed = true; if (d) { bold.Dispose(); big.Dispose(); small.Dispose(); } base.Dispose(d); }
    }
}
