using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Meong
{
    /// <summary>Up: Auto wants a stronger model, for the reason in Why.</summary>
    sealed class PermReq { public string Id, Tool, Why; public object Input; public bool Up; }

    interface ISink
    {
        void Text(string s);
        void TextEnd();
        void Tool(string line);
        void PermissionChanged();
        void Finished(bool ok, string error);
        /// <summary>A line about the level of the model "Auto", or null when only the state changed.</summary>
        void Climb(string line);
        /// <summary>A turn this window did not start: a message from the Claude app or the web, or null when the AI goes on by itself.</summary>
        void Remote(string text);
        void Note(string text);
    }

    static class Cli
    {
        public static Config Cfg;

        public static string ChromeKey = "Software\\Google\\Chrome\\NativeMessagingHosts\\com.anthropic.claude_code_browser_extension";
        /// <summary>Claude Code and its Chrome extension have been connected on this PC. In -p mode the CLI only offers the browser with --chrome.</summary>
        public static bool Chrome { get { using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(ChromeKey)) return k != null; } }

        public static string Label(string ai)
        {
            if (ai == "claude") return "Claude";
            if (ai == "codex") return "ChatGPT (Codex)";
            if (ai == "opencode") return "opencode";
            return ai.StartsWith("custom:") ? ai.Substring(7) : ai;
        }
        public static string ModeLabel(string ai, string mode)
        {
            if (ai.StartsWith("custom:")) return L.T("Rules of the CLI", "Ikut aturan CLI-nya");
            if (mode == "chat") return ai == "codex" ? L.T("Read only", "Baca aja") : L.T("Chat only", "Chat aja");
            if (mode == "edit" && ai != "opencode") return "Auto edit";
            return ai == "claude" ? L.T("Ask first", "Tanya dulu") : L.T("Read only", "Baca aja");
        }
        public static CustomCli Custom(string ai)
        {
            if (Cfg != null && ai.StartsWith("custom:")) foreach (CustomCli c in Cfg.Custom) if ("custom:" + c.Name == ai) return c;
            return null;
        }

        /// <summary>Full path of the CLI, or null. Only absolute PATH entries are searched, never the working folder.</summary>
        public static string Find(string ai)
        {
            if (ai == "claude")
            {
                string p = Path.Combine(Config.Home, ".local", "bin", "claude.exe");
                return File.Exists(p) ? p : OnPath("claude");
            }
            if (ai == "codex")
            {
                string p = OnPath("codex"); if (p != null) return p;
                p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "OpenAI", "Codex", "bin", "codex.exe"); if (File.Exists(p)) return p; p = null;
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OpenAI", "Codex", "bin");
                DateTime best = DateTime.MinValue;
                if (Directory.Exists(dir)) foreach (string d in Directory.GetDirectories(dir))
                    {
                        string f = Path.Combine(d, "codex.exe");
                        if (File.Exists(f) && File.GetLastWriteTimeUtc(f) > best) { best = File.GetLastWriteTimeUtc(f); p = f; }
                    }
                return p;
            }
            if (ai == "opencode")
            {
                string p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "npm", "node_modules", "@opencode", "cli", "bin", "opencode.exe");
                return File.Exists(p) ? p : OnPath("opencode");
            }
            CustomCli c = Custom(ai);
            if (c == null) return null;
            if (Path.IsPathRooted(c.Exe)) return File.Exists(c.Exe) ? c.Exe : null;
            return c.Exe.IndexOfAny(new char[] { '\\', '/' }) >= 0 ? null : OnPath(c.Exe);
        }

        /// <summary>The PATH as it is saved now: what was installed while Meong runs is not in its own copy yet.</summary>
        static string Fresh() { try { return Environment.GetEnvironmentVariable("PATH", EnvironmentVariableTarget.User) ?? ""; } catch (System.Security.SecurityException) { return ""; } }
        static string OnPath(string name)
        {
            string[] exts = Path.HasExtension(name) ? new string[] { "" } : new string[] { ".exe", ".cmd" };
            foreach (string raw in ((Environment.GetEnvironmentVariable("PATH") ?? "") + ";" + Fresh()).Split(';'))
            {
                string d = raw.Trim().Trim('"');
                if (d.Length < 3 || d[1] != ':' || d.IndexOfAny(Path.GetInvalidPathChars()) >= 0) continue;
                foreach (string e in exts) { string f = Path.Combine(d, name + e); if (File.Exists(f)) return f; }
            }
            return null;
        }

        public static string Quote(IEnumerable<string> args)
        {
            StringBuilder b = new StringBuilder();
            foreach (string a in args)
            {
                if (b.Length > 0) b.Append(' ');
                if (a.Length > 0 && a.IndexOfAny(new char[] { ' ', '\t', '"', '\n', '\v' }) < 0) { b.Append(a); continue; }
                b.Append('"');
                int bs = 0;
                foreach (char c in a)
                {
                    if (c == '\\') { bs++; continue; }
                    b.Append('\\', c == '"' ? bs * 2 + 1 : bs); bs = 0; b.Append(c);
                }
                b.Append('\\', bs * 2).Append('"');
            }
            return b.ToString();
        }

        /// <summary>Drops markers of a surrounding Claude Code session so the child starts as a normal CLI.</summary>
        public static void CleanEnv(ProcessStartInfo si)
        {
            foreach (string k in new string[] { "CLAUDECODE", "CLAUDE_CODE_ENTRYPOINT", "CLAUDE_CODE_SSE_PORT", "CLAUDE_CODE_SESSION_ID", "CLAUDE_CODE_CHILD_SESSION", "CLAUDE_PID", "CLAUDE_EFFORT" })
                si.EnvironmentVariables.Remove(k);
        }

        /// <summary>CleanEnv, plus what the token saver needs for this message.</summary>
        public static void Env(ProcessStartInfo si, CatCfg c)
        {
            CleanEnv(si);
            if (c.Ai == "claude" && c.Saver) si.EnvironmentVariables["SLASH_COMMAND_TOOL_CHAR_BUDGET"] = "8000"; // every skill stays usable, but the long descriptions of the many synced ones shrink to their names
        }

        public static string Missing(string ai) { string n = Label(ai); return L.T("The " + n + " CLI was not found.", "CLI " + n + " nggak ketemu."); }
        public static void OpenTerminal(CatCfg cfg, string session)
        {
            string exe = Find(cfg.Ai); if (exe == null) throw new FileNotFoundException(Missing(cfg.Ai));
            List<string> a = new List<string>();
            if (session != null)
            {
                if (cfg.Ai == "claude") { a.Add("--resume"); a.Add(session); }
                else if (cfg.Ai == "codex") { a.Add("resume"); a.Add(session); }
                else if (cfg.Ai == "opencode") { a.Add("--session"); a.Add(session); }
            }
            Directory.CreateDirectory(Config.DefaultFolder);
            ProcessStartInfo si = new ProcessStartInfo(exe, Quote(a));
            si.UseShellExecute = false; si.WorkingDirectory = Directory.Exists(cfg.Folder) ? cfg.Folder : Config.DefaultFolder;
            CleanEnv(si);
            using (Process.Start(si)) { }
        }
    }

    /// <summary>Token saver: the same work with less around it. Only removes what is of no use in Meong and never touches the model.
    /// It is fixed for a whole conversation, because changing the tools halfway makes the CLI pay for everything said so far again.</summary>
    static class Saver
    {
        public const int Window = 200000, Long = 100000; // Window: a chat is summarized before it gets longer; Long: from here on a new topic is cheaper in a new chat
        public const string NoTools = ",ReportFindings,ListAgents"; // a list only other apps can show, and other Claude sessions
        const string Answer = "Token saver is on: reach the same result with fewer tokens. Never skip needed work, checks or safety for it, and give full detail when the user asks for it or the subject needs it.\n- Start with the answer. Don't repeat the question, or what is already in the conversation.";
        const string Work = "\n- Find the right place with a search first, then read only that part of a file. Read a whole file only when you need all of it, and don't read again what you already have.\n- Make tool calls that don't depend on each other in the same step, and keep command output short with filters and limits.";
        public static string Rules(CatCfg c) { return c.Mode == "chat" ? Answer : Answer + Work; }
        /// <summary>A depth the user picked always wins; only "automatic" becomes medium.</summary>
        public static string Effort(CatCfg c) { return string.IsNullOrEmpty(c.Effort) && c.Saver ? "medium" : c.Effort; }
    }

    /// <summary>One conversation. A CLI process only lives while it is answering; the next message resumes by session id.</summary>
    sealed partial class Session
    {
        sealed class Turn
        {
            public Process P; public IntPtr Job; public volatile Stream In;
            public readonly object Lock = new object(), PipeLock = new object(); // Lock: lifetime, PipeLock: stdin writes (may block)
            public string Ai, Sid, Err, LastText; public bool Result, Ok, Streamed, AnyText, Assistant, Stopped; public volatile bool Dead, Sync; public volatile int Lines, Turns; public string Key;
            public readonly StringBuilder StdErr = new StringBuilder();
            public bool Climbs; public int Rung, Fails; public volatile bool Forced; public readonly Auto.Sieve Sieve = new Auto.Sieve(); public readonly List<string> Open = new List<string>(); // for the model "Auto"

            public void Write(object msg)
            {
                byte[] b = new UTF8Encoding(false).GetBytes(Json.Write(msg) + "\n");
                lock (PipeLock) { if (In == null) return; try { In.Write(b, 0, b.Length); In.Flush(); } catch (IOException) { } catch (ObjectDisposedException) { } }
            }
            /// <summary>Ready for the next turn of a process that stays. Only while its reader waits in Settle.</summary>
            public void Fresh() { Fails = 0; Open.Clear(); Err = LastText = null; Result = Ok = Streamed = AnyText = Assistant = Stopped = false; Turns++; lock (StdErr) StdErr.Length = 0; }
            public void CloseIn() { lock (PipeLock) { if (In == null) return; try { In.Close(); } catch (IOException) { } In = null; } }
            public void Kill() { lock (Lock) { if (!Dead && Job != IntPtr.Zero) Native.TerminateJobObject(Job, 1); } }
        }

        public static readonly Regex IdOk = new Regex("^[A-Za-z0-9_][A-Za-z0-9_-]{0,79}$");
        static readonly Regex Ansi = new Regex("\x1B(\\[[0-9;?]*[ -/]*[@-~]|\\][^\x07]*\x07)");
        readonly SynchronizationContext ui; readonly ISink sink; readonly CatCfg cfg;
        Turn cur;
        /// <summary>A synced process between two turns. It has to stay: the Claude app can only reach the chat through it.
        /// It is always killed, never closed: on a normal exit the CLI archives the chat, and it is gone from the list in the app.</summary>
        Turn live;
        public bool Live { get { return live != null; } }
        /// <summary>Where this chat can be opened on the web, null while it is not synced.</summary>
        public string Url;
        /// <summary>Lets go of the process that waits for messages from the app. A turn that is running goes on.</summary>
        public void Unsync() { Turn t = live; live = null; Url = null; if (t != null) ThreadPool.QueueUserWorkItem(delegate { t.Kill(); }); }
        public string Id;
        /// <summary>Tells the AI who it is and what it remembers.</summary>
        public Func<string> Soul;
        public bool Busy { get { return cur != null; } }
        /// <summary>Id to continue this conversation with, also while the first answer is still running.</summary>
        public string Known { get { Turn t = cur; return t != null && t.Sid != null && (t.Result || t.Assistant) && IdOk.IsMatch(t.Sid) ? t.Sid : Id; } }
        public bool Typing;
        /// <summary>Whether this conversation uses the token saver. Before the first message it follows the setting.</summary>
        public bool Saver { get { return Known == null && !Busy ? Cli.Cfg != null && Cli.Cfg.Saver : saver; } set { saver = value; } }
        bool saver;
        /// <summary>Tokens the AI read for its latest step: about the length of this conversation. 0 = unknown.</summary>
        public int Length;
        /// <summary>The settings a message sent now would use.</summary>
        public CatCfg Now() { CatCfg c = cfg.Copy(); c.Saver = Saver; c.Rung = Rung; c.Sync = c.Ai == "claude" && Cli.Cfg != null && Cli.Cfg.Sync; return c; }
        public readonly List<PermReq> Pending = new List<PermReq>();
        bool allowAll;
        /// <summary>Says yes to every permission request in this conversation. Never saved; Reset turns it off.</summary>
        public bool AllowAll
        {
            get { return allowAll; }
            set { allowAll = value; if (value) foreach (PermReq r in Pending.ToArray()) if (!r.Up) Answer(r, true); }
        }

        public Session(CatCfg c, ISink s, SynchronizationContext u) { cfg = c; sink = s; ui = u; }

        void Post(Turn t, Action a) { ui.Post(delegate { if (cur == t) a(); }, null); }

        /// <summary>The same with images for the CLIs that take them as files; Claude gets them inside the message.</summary>
        public static List<string> BuildArgs(CatCfg c, string id, List<string> images)
        {
            List<string> a = BuildArgs(c, id); int at = c.Ai == "codex" ? id != null ? a.IndexOf("resume") + 1 : 1 : a.Count;
            foreach (string f in images) { a.InsertRange(at, new string[] { c.Ai == "codex" ? "--image" : "--file", f }); at += 2; }
            if (c.Ai == "codex" && id != null && images.Count > 0) a.Insert(at, "--json"); // --image takes everything up to the next option
            return a;
        }
        /// <summary>A CLI the user added only gets text.</summary>
        public static bool Sees(string ai) { return ai == "claude" || ai == "codex" || ai == "opencode"; }

        public static object Message(string prompt, IList<Pic> pics)
        {
            object content = prompt;
            if (pics != null && pics.Count > 0)
            {
                List<object> l = new List<object>(); foreach (Pic p in pics) l.Add(Json.Obj("type", "image", "source", Json.Obj("type", "base64", "media_type", p.Media, "data", Convert.ToBase64String(p.Data))));
                l.Add(Json.Obj("type", "text", "text", prompt)); content = l;
            }
            return Json.Obj("type", "user", "message", Json.Obj("role", "user", "content", content));
        }

        public static List<string> BuildArgs(CatCfg c, string id)
        {
            List<string> a = new List<string>();
            if (c.Ai == "claude")
            {
                a.AddRange(new string[] { "-p", "--input-format", "stream-json", "--output-format", "stream-json", "--verbose", "--include-partial-messages",
                    "--permission-prompt-tool", "stdio", "--permission-mode", c.Mode == "edit" ? "acceptEdits" : "manual",
                    "--disallowedTools", "AskUserQuestion,EnterPlanMode,ExitPlanMode,CronCreate,ScheduleWakeup" + (c.Saver ? Meong.Saver.NoTools : "") });
                if (c.Sync) a.Add("--replay-user-messages"); // how we get to see what was typed in the app
                if (c.Saver) { a.Add("--autocompact"); a.Add(Meong.Saver.Window.ToString()); }
                if (c.Mode == "chat") a.AddRange(new string[] { "--strict-mcp-config", "--tools", "" });
                else if (Cli.Chrome) a.Add("--chrome"); // the user's own browser; the extension and our permission question still decide
                bool auto = Auto.On(c); string model = auto ? Auto.Model(c.Rung) : c.Model; if (!string.IsNullOrEmpty(model)) { a.Add("--model"); a.Add(model); }
                string effort = auto ? Auto.Effort(c.Rung) : Meong.Saver.Effort(c); if (!string.IsNullOrEmpty(effort)) { a.Add("--effort"); a.Add(effort); }
                string extra = (c.Soul ?? "") + (c.Saver ? (string.IsNullOrEmpty(c.Soul) ? "" : "\n\n") + Meong.Saver.Rules(c) : ""); if (auto) extra += (extra == "" ? "" : "\n\n") + Auto.Rules(c.Rung); if (extra != "") { a.Add("--append-system-prompt"); a.Add(extra); }
                if (id != null) { a.Add("--resume"); a.Add(id); }
            }
            else if (c.Ai == "codex")
            {
                a.AddRange(new string[] { "exec", "--json", "--skip-git-repo-check", "-s", c.Mode == "edit" ? "workspace-write" : "read-only" });
                if (id != null) { a.Add("resume"); a.Add(id); }
                a.Add("-");
            }
            else if (c.Ai == "opencode")
            {
                a.AddRange(new string[] { "run", "--standalone", "--format", "json" });
                if (id != null) { a.Add("--session"); a.Add(id); }
            }
            else { CustomCli x = Cli.Custom(c.Ai); if (x != null) a.AddRange(x.Args); }
            return a;
        }

        /// <summary>opencode runs every tool without asking by default, so we start from "deny everything".
        /// There is no edit mode: in testing it still wrote outside the folder with external_directory denied.</summary>
        public static string OpencodeLock(string mode)
        {
            Dictionary<string, object> p = Json.Obj("*", "deny");
            if (mode != "chat")
            {
                foreach (string k in new string[] { "glob", "grep", "list" }) p[k] = "allow";
                p["read"] = Json.Obj("*", "allow", "*.env", "deny", "*.env.*", "deny");
            }
            p["external_directory"] = "deny";
            return Json.Write(Json.Obj("permission", p));
        }

        public void Send(string prompt) { Send(prompt, null); }
        public void Send(string prompt, IList<Pic> pics) { if (Busy) return; NewTask(); Go(prompt, pics); }
        void Go(string prompt, IList<Pic> pics)
        {
            CatCfg c = Now(); saver = c.Saver; Typing = false; Pending.Clear(); string id = Id, key = c.Sync ? string.Join("\n", BuildArgs(c, null).ToArray()) + "\n" + c.Folder : null;
            Turn w = live;
            if (w != null && !w.Dead && w.Key == key && w.Sid == id) { live = null; cur = w; ThreadPool.QueueUserWorkItem(delegate { w.Write(Message(prompt, pics)); }); return; }
            Unsync(); Turn t = new Turn(); t.Ai = cfg.Ai; t.Climbs = Auto.On(c); t.Rung = c.Rung; t.Sync = c.Sync; t.Key = key; cur = t;
            if (Soul != null) c.Soul = Soul();
            Thread th = new Thread(delegate() { Run(t, c, id, prompt, pics); }, 256 * 1024);
            th.IsBackground = true; th.Start();
        }

        void Run(Turn t, CatCfg c, string id, string prompt, IList<Pic> pics)
        {
            int code = -1; List<string> files = new List<string>();
            try
            {
                string exe = Cli.Find(c.Ai);
                if (exe == null) throw new FileNotFoundException(Cli.Missing(c.Ai) + L.T(" Install it first, then try again.", " Install dulu, terus coba lagi."));
                if (c.Folder == Config.DefaultFolder) Directory.CreateDirectory(c.Folder);
                if (!Directory.Exists(c.Folder)) throw new DirectoryNotFoundException(L.T("The working folder doesn't exist: ", "Folder kerja nggak ada: ") + c.Folder);
                if (c.Ai != "claude") files = Pic.ToFiles(pics);
                ProcessStartInfo si = new ProcessStartInfo(exe, Cli.Quote(BuildArgs(c, id, files)));
                si.UseShellExecute = false; si.CreateNoWindow = true; si.WorkingDirectory = c.Folder;
                si.RedirectStandardInput = si.RedirectStandardOutput = si.RedirectStandardError = true;
                si.StandardOutputEncoding = si.StandardErrorEncoding = new UTF8Encoding(false);
                Cli.Env(si, c);
                if (c.Ai == "opencode")
                {
                    // keep anything the user already passes this way, but our lock always wins
                    string have = si.EnvironmentVariables["OPENCODE_CONFIG_CONTENT"];
                    Dictionary<string, object> conf = (string.IsNullOrEmpty(have) ? null : Json.Parse(have) as Dictionary<string, object>) ?? new Dictionary<string, object>();
                    conf["permission"] = Json.Get(Json.Parse(OpencodeLock(c.Mode)), "permission");
                    si.EnvironmentVariables["OPENCODE_CONFIG_CONTENT"] = Json.Write(conf);
                }
                t.Job = Native.NewKillJob();
                lock (t.Lock)
                {
                    if (t.Stopped) throw new OperationCanceledException();
                    t.P = Process.Start(si);
                    if (!Native.AssignProcessToJobObject(t.Job, t.P.Handle) && !t.P.HasExited) { t.P.Kill(); throw new InvalidOperationException(L.T("the CLI process couldn't be secured", "proses CLI nggak bisa diamankan")); }
                    t.In = t.P.StandardInput.BaseStream;
                }
                t.P.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e) { if (e.Data != null) lock (t.StdErr) { t.StdErr.AppendLine(e.Data); if (t.StdErr.Length > 4000) t.StdErr.Remove(0, t.StdErr.Length - 4000); } };
                t.P.BeginErrorReadLine();
                ThreadPool.QueueUserWorkItem(delegate
                {
                    if (c.Ai == "claude") { if (c.Sync) t.Write(Json.Obj("type", "control_request", "request_id", "sync", "request", Json.Obj("subtype", "remote_control", "enabled", true))); t.Write(Message(prompt, pics)); }
                    else
                    {
                        byte[] b = new UTF8Encoding(false).GetBytes(prompt);
                        lock (t.PipeLock) { try { if (t.In != null) t.In.Write(b, 0, b.Length); } catch (IOException) { } }
                        t.CloseIn();
                    }
                });
                string line; StreamReader o = t.P.StandardOutput;
                while ((line = o.ReadLine()) != null) { t.Lines++; Line(t, line); }
                t.P.WaitForExit(); code = t.P.ExitCode;
            }
            catch (OperationCanceledException) { }
            catch (Exception e) { t.Err = e.Message; }
            lock (t.Lock) { t.Dead = true; if (t.Job != IntPtr.Zero) Native.CloseHandle(t.Job); if (t.P != null) t.P.Dispose(); }
            t.CloseIn(); foreach (string f in files) Pic.Drop(f);
            ui.Post(delegate { if (live == t) { live = null; Url = null; } }, null);
            Post(t, delegate { Finish(t, code, false); });
        }

        /// <summary>The turn is over but the process stays. The reader waits here, so nothing of a next turn gets mixed in.</summary>
        void Settle(Turn t)
        {
            using (ManualResetEvent done = new ManualResetEvent(false))
            {
                ui.Post(delegate { try { if (cur == t) Finish(t, 0, true); } finally { done.Set(); } }, null);
                while (!done.WaitOne(1000)) if (t.Dead) { done.WaitOne(); break; }
            }
        }

        /// <summary>A turn began. When nobody here asked for it, it came from the app or the web.</summary>
        void Begin(Turn t, string text)
        {
            ui.Post(delegate
            {
                if (cur == null && live == t) { live = null; cur = t; Typing = false; sink.Remote(null); }
                if (cur == t && text != null) sink.Remote(text);
            }, null);
        }

        void Synced(Turn t, object r)
        {
            string url = Json.S(r, "response", "session_url"), err = Json.S(r, "error");
            if (Json.S(r, "subtype") == "success") { ui.Post(delegate { if (cur == t || live == t) Url = url; }, null); return; }
            ui.Post(delegate
            {
                t.Sync = false; if (live == t) Unsync(); else if (cur != t) return;
                sink.Note(L.T("\nThis chat isn't synced to the Claude app: ", "\nObrolan ini nggak kesinkron ke app Claude: ") + Safe(err ?? "?"));
            }, null);
        }

        static string Said(object o)
        {
            string s = Json.S(o, "message", "content"); if (s != null) return s;
            StringBuilder b = new StringBuilder();
            foreach (object p in Json.L(o, "message", "content"))
            {
                string k = Json.S(p, "type"), x = k == "text" ? Json.S(p, "text") : k == "image" ? L.T("[image]", "[gambar]") : null;
                if (x != null) b.Append(b.Length > 0 ? "\n" : "").Append(x);
            }
            return b.ToString();
        }

        void Finish(Turn t, int code, bool stays)
        {
            if (t.Sid != null && (t.Result || t.Assistant) && IdOk.IsMatch(t.Sid)) Id = t.Sid;
            bool ok = t.Ai == "claude" || t.Ai == "codex" ? t.Result && t.Ok : code == 0 && t.Err == null;
            string err = null;
            if (t.Stopped) { ok = false; err = L.T("Stopped.", "Dihentikan."); }
            else if (!ok)
            {
                err = t.Err;
                if (string.IsNullOrEmpty(err)) lock (t.StdErr) err = t.StdErr.ToString().Trim();
                if (string.IsNullOrEmpty(err)) err = L.T("The CLI stopped with code ", "CLI berhenti dengan kode ") + code + ".";
                if (err.Contains("No conversation found")) { Id = null; err += L.T("\nThe old chat is gone, send your message again to start a new one.", "\nObrolan lama udah nggak ada, kirim ulang buat mulai yang baru."); }
                if (err == t.LastText) err = "";
            }
            if (stays) { t.Fresh(); live = t; }
            cur = null; Typing = false; Pending.Clear(); if (t.Ai == "claude") Quota.Used();
            if (Climbed(t, ok)) return;
            sink.PermissionChanged();
            sink.Finished(ok, err);
        }

        public void Stop()
        {
            Turn t = cur; if (t == null || t.Stopped) return;
            lock (t.Lock) t.Stopped = true;
            Pending.Clear(); sink.PermissionChanged();
            if (t.Ai == "claude" && t.In != null)
            {
                int turn = t.Turns; // ask politely so the conversation is saved, then make sure
                ThreadPool.QueueUserWorkItem(delegate { t.Write(Json.Obj("type", "control_request", "request_id", "stop", "request", Json.Obj("subtype", "interrupt"))); Thread.Sleep(2500); if (t.Turns == turn) t.Kill(); });
            }
            else t.Kill();
        }

        /// <summary>Immediately ends the current turn and forgets the conversation.</summary>
        public void Reset()
        {
            Unsync(); Turn t = cur; cur = null; Id = null; Typing = false; allowAll = saver = declined = false; Length = Rung = 0; Pending.Clear();
            if (t != null) { lock (t.Lock) t.Stopped = true; t.Kill(); }
        }

        public void Answer(PermReq r, bool allow)
        {
            if (r.Up) { Decide(r, allow); return; }
            Turn t = cur; if (t == null || !Pending.Remove(r)) return;
            object d = allow ? Json.Obj("behavior", "allow", "updatedInput", r.Input)
                             : Json.Obj("behavior", "deny", "message", NoMeans);
            ThreadPool.QueueUserWorkItem(delegate { t.Write(Json.Obj("type", "control_response", "response", Json.Obj("subtype", "success", "request_id", r.Id, "response", d))); });
            sink.PermissionChanged();
        }

        // ---------------------------------------------------------------- output parsing (reader thread)
        void Emit(Turn t, string s) { if (t.Climbs && !string.IsNullOrEmpty(s)) { s = t.Sieve.Put(s); if (t.Sieve.Seen) t.AnyText = true; } Show(t, s); }
        void Show(Turn t, string s) { if (string.IsNullOrEmpty(s)) return; t.AnyText = true; Post(t, delegate { Typing = true; sink.Text(s); }); }
        void Block(Turn t, string s) { if (string.IsNullOrEmpty(s)) return; t.LastText = s; Emit(t, s); TextEnd(t); }
        void TextEnd(Turn t) { if (t.Climbs) Show(t, t.Sieve.End()); Post(t, sink.TextEnd); }
        void ToolLine(Turn t, string s) { s = OneLine(s); Post(t, delegate { Typing = true; sink.Tool(s); }); }

        void Line(Turn t, string line)
        {
            if (t.Ai != "claude" && t.Ai != "codex" && t.Ai != "opencode") { Emit(t, Ansi.Replace(line, "") + "\n"); return; }
            if (line.Length == 0 || line[0] != '{') return;
            if (line.StartsWith("{\"type\":\"stream_event\"") && (line.Contains("\"input_json_delta\"") || line.Contains("\"signature_delta\"") || line.Contains("\"thinking_delta\""))) return;
            object o; try { o = Json.Parse(line); } catch (FormatException) { return; }
            if (t.Ai == "claude") Claude(t, o); else if (t.Ai == "codex") Codex(t, o); else Opencode(t, o);
        }

        void Claude(Turn t, object o)
        {
            string type = Json.S(o, "type");
            bool main = Json.Get(o, "parent_tool_use_id") == null;
            if (type == "system") { if (Json.S(o, "subtype") == "init") { t.Sid = Json.S(o, "session_id"); if (t.Sync) Begin(t, null); } }
            else if (type == "control_response") { if (Json.S(o, "response", "request_id") == "sync") Synced(t, Json.Get(o, "response")); }
            else if (type == "user") { if (t.Climbs && main) Count(t, o); if (t.Sync && main && Json.B(o, "isReplay", false) && Json.S(o, "origin", "kind") == "human") Begin(t, Said(o)); }
            else if (type == "stream_event" && main)
            {
                string ev = Json.S(o, "event", "type");
                if (ev == "content_block_start") { bool th = Json.S(o, "event", "content_block", "type") == "thinking"; Post(t, delegate { Typing = !th; }); }
                else if (ev == "content_block_delta" && Json.S(o, "event", "delta", "type") == "text_delta") { t.Streamed = true; Emit(t, Json.S(o, "event", "delta", "text")); }
            }
            else if (type == "assistant" && main)
            {
                t.Assistant = true;
                int len = 0; foreach (string k in new string[] { "input_tokens", "cache_read_input_tokens", "cache_creation_input_tokens" }) { JNum v = Json.Get(o, "message", "usage", k) as JNum; int n; if (v != null && int.TryParse(v.Raw, out n)) len += n; }
                if (len > 0) Post(t, delegate { Length = len; });
                foreach (object b in Json.L(o, "message", "content"))
                {
                    string bt = Json.S(b, "type");
                    if (bt == "text")
                    {
                        if (t.Streamed) { t.Streamed = false; t.LastText = Json.S(b, "text"); TextEnd(t); }
                        else Block(t, Json.S(b, "text"));
                    }
                    else if (bt == "tool_use") { if (t.Climbs) { t.Sieve.Clear(); t.Open.Add(Json.S(b, "id") ?? ""); } ToolLine(t, Describe(Json.S(b, "name"), Json.Get(b, "input"))); }
                }
            }
            else if (type == "control_request")
            {
                string id = Json.S(o, "request_id");
                if (Json.S(o, "request", "subtype") == "can_use_tool")
                {
                    PermReq r = new PermReq(); r.Id = id; r.Tool = Json.S(o, "request", "tool_name"); r.Input = Json.Get(o, "request", "input");
                    Post(t, delegate { if (t.Stopped) return; Pending.Add(r); if (allowAll) Answer(r, true); else sink.PermissionChanged(); });
                }
                else t.Write(Json.Obj("type", "control_response", "response", Json.Obj("subtype", "error", "request_id", id, "error", "not supported")));
            }
            else if (type == "control_cancel_request")
            {
                string id = Json.S(o, "request_id");
                Post(t, delegate { Pending.RemoveAll(delegate(PermReq r) { return r.Id == id; }); sink.PermissionChanged(); });
            }
            else if (type == "result" && !t.Sync && Json.S(o, "origin", "kind") == "task-notification") Notified(t); // about work an earlier turn left behind, the user's message comes after it
            else if (type == "result")
            {
                t.Result = true; t.Ok = !Json.B(o, "is_error", false); t.Sid = Json.S(o, "session_id") ?? t.Sid;
                string res = Json.S(o, "result");
                if (t.Ok) { if (!t.AnyText) Block(t, res); }
                else
                {
                    List<string> errs = new List<string>(); foreach (object e in Json.L(o, "errors")) if (e is string) errs.Add((string)e);
                    t.Err = !string.IsNullOrEmpty(res) ? res : string.Join("\n", errs.ToArray());
                }
                if (t.Sync) { Settle(t); return; }
                t.CloseIn();
                Linger(t);
            }
        }

        /// <summary>The CLI closed a turn of its own. The next one starts at once; only when nothing follows is there nothing left to wait for.</summary>
        static void Notified(Turn t)
        {
            t.Streamed = false; int seen = t.Lines;
            ThreadPool.QueueUserWorkItem(delegate { Thread.Sleep(20000); if (t.Lines != seen) return; t.Result = t.Ok = true; t.CloseIn(); Linger(t); });
        }

        /// <summary>The answer is complete: give the CLI a moment to save, then end anything it left running.</summary>
        static void Linger(Turn t) { ThreadPool.QueueUserWorkItem(delegate { Thread.Sleep(5000); t.Kill(); }); }

        void Codex(Turn t, object o)
        {
            string type = Json.S(o, "type");
            if (type == "thread.started") t.Sid = Json.S(o, "thread_id");
            else if (type == "turn.completed") { t.Result = t.Ok = true; Linger(t); }
            else if (type == "turn.failed") { t.Result = true; t.Ok = false; t.Err = Json.S(o, "error", "message"); }
            else if (type == "error") t.Err = Json.S(o, "message");
            else if (type == "item.started" || type == "item.completed")
            {
                bool done = type == "item.completed"; string it = Json.S(o, "item", "type");
                if (it == "agent_message" && done) { t.Assistant = true; Block(t, Json.S(o, "item", "text")); }
                else if (it == "command_execution" && !done) ToolLine(t, "Command: " + Json.S(o, "item", "command"));
                else if (it == "file_change" && done)
                {
                    foreach (object c in Json.L(o, "item", "changes")) ToolLine(t, "File " + (Json.S(o, "item", "status") == "failed" ? L.T("couldn't be changed: ", "gagal diubah: ") : L.T("changed: ", "diubah: ")) + Json.S(c, "path"));
                }
                else if (it == "mcp_tool_call" && !done) ToolLine(t, "Tool: " + Json.S(o, "item", "server") + "." + Json.S(o, "item", "tool"));
                else if (it == "web_search" && done) ToolLine(t, L.T("Web search: ", "Cari web: ") + Json.S(o, "item", "query"));
            }
        }

        void Opencode(Turn t, object o)
        {
            string type = Json.S(o, "type"); t.Sid = Json.S(o, "sessionID") ?? t.Sid;
            if (type == "text") { t.Assistant = true; Block(t, Json.S(o, "part", "text")); }
            else if (type == "tool_use")
            {
                string s = Describe(Json.S(o, "part", "tool"), Json.Get(o, "part", "state", "input"));
                ToolLine(t, Json.S(o, "part", "state", "status") == "error" ? L.T("Denied/failed: ", "Ditolak/gagal: ") + s : s);
            }
            else if (type == "error") t.Err = Json.S(o, "error", "message") ?? Json.S(o, "error", "data", "message") ?? "opencode error";
        }

        static string Describe(string tool, object input)
        {
            foreach (string k in new string[] { "command", "file_path", "filePath", "path", "pattern", "url", "query", "skill", "description", "prompt" })
            {
                string v = Json.S(input, k); if (!string.IsNullOrEmpty(v)) return tool + ": " + v;
            }
            return tool ?? "tool";
        }
        static string OneLine(string s) { s = Safe(s).Replace("\r", " ").Replace("\n", " "); return s.Length > 600 ? s.Substring(0, 600) + "…" : s; }

        /// <summary>Makes invisible and text-reversing characters visible, so a command can't be disguised.</summary>
        public static string Safe(string s)
        {
            StringBuilder b = new StringBuilder(s.Length);
            foreach (char c in s)
            {
                System.Globalization.UnicodeCategory u = char.GetUnicodeCategory(c);
                bool hidden = (c < 32 && c != '\n' && c != '\r' && c != '\t') || c == 127 || u == System.Globalization.UnicodeCategory.Format
                    || u == System.Globalization.UnicodeCategory.LineSeparator || u == System.Globalization.UnicodeCategory.ParagraphSeparator || (c >= 0x80 && c < 0xA0);
                if (hidden) b.Append("[U+").Append(((int)c).ToString("X4")).Append(']'); else b.Append(c);
            }
            return b.ToString();
        }
    }
}
