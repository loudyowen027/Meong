using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Meong
{
    /// <summary>The model "Auto": every task starts on Sonnet medium and moves up when it is too heavy. Opus high only after the user said yes.</summary>
    static class Auto
    {
        public const string Id = "auto", Tag = "[[meong:";
        public const int Top = 2, Limit = 5;                 // Top: the highest level without asking; Limit: this many failed steps in a row move it up
        static readonly string[] Models = { "sonnet", "sonnet", "opus", "opus" }, Efforts = { "medium", "high", "medium", "high" }, Names = { "Sonnet medium", "Sonnet high", "Opus medium", "Opus high" };
        static readonly Regex Form = new Regex(@"^\[\[meong:(?:(done)|up (sonnet-high|opus-medium|opus-high)\s*:\s*([^\r\n]{1,300}?))\s*\]\]$");

        public static bool On(CatCfg c) { return c.Ai == "claude" && c.Model == Id; }
        static int In(int rung) { return Math.Max(0, Math.Min(Names.Length - 1, rung)); }
        public static string Model(int rung) { return Models[In(rung)]; }
        public static string Effort(int rung) { return Efforts[In(rung)]; }
        public static string Name(int rung) { return Names[In(rung)]; }

        /// <summary>How the AI tells Meong that it needs more. Part of the system prompt.</summary>
        public static string Rules(int rung)
        {
            StringBuilder b = new StringBuilder("Auto mode is on in Meong: tasks start on a light model and move up only when needed. You run as " + Name(rung) + " now.");
            if (rung <= Top)
            {
                b.Append("\nDo the work yourself as long as you can do it well. Hand over when it is really too heavy for this level: you failed at the same thing twice, you would have to guess, or it needs deep reasoning across many parts. Decide that early, before much work is done. Leave files in a usable state, say in a sentence or two what you found so far, and end your message with this as the very last line:\n");
                b.Append(rung < Top ? "[[meong:up opus-medium: short reason in the user's language]]" : "[[meong:up opus-high: short reason in the user's language]]");
                if (rung == 0) b.Append("\nWrite sonnet-high instead of opus-medium when it only takes more thinking, not a stronger model.");
                b.Append(rung < Top ? "\nMeong then continues this conversation at that level by itself." : "\nMeong then asks the user whether Opus high may be used, because it costs a lot more.");
                b.Append(" Never use it for an easy task, or when what is missing is information, permission or a choice from the user.");
            }
            if (rung > 0) b.Append("\nWhen the heavy task is finished and what comes next is probably lighter, end your last message with the line [[meong:done]]. The next message then starts on " + Name(0) + " again.");
            return b.Append("\nThese lines are hidden from the user. Don't talk about them.").ToString();
        }

        /// <summary>Takes the lines meant for Meong out of text that comes in piece by piece.</summary>
        public sealed class Sieve
        {
            string held = "";
            /// <summary>null = nothing asked, 0 = the heavy part is done, otherwise the wanted level.</summary>
            public int? Want; public string Why; public bool Seen;
            public void Clear() { Want = null; Why = null; }
            public void Fresh() { held = ""; Seen = false; Clear(); }

            public string Put(string s)
            {
                StringBuilder o = new StringBuilder(); held += s;
                while (held.Length > 0)
                {
                    int i = held.IndexOf(Tag, StringComparison.Ordinal);
                    if (i < 0) { int keep = Math.Min(held.Length, Tag.Length - 1); while (keep > 0 && !held.EndsWith(Tag.Substring(0, keep), StringComparison.Ordinal)) keep--; Out(o, held.Substring(0, held.Length - keep)); held = held.Substring(held.Length - keep); break; }
                    Out(o, held.Substring(0, i)); held = held.Substring(i);
                    int e = held.IndexOf("]]", StringComparison.Ordinal), nl = held.IndexOf('\n');
                    if (e < 0 && nl < 0 && held.Length < 400) break; // not complete yet
                    Match m = e < 0 ? Match.Empty : Form.Match(held.Substring(0, e + 2));
                    if (!m.Success) { Out(o, Tag); held = held.Substring(Tag.Length); continue; } // somebody only writes about it
                    Seen = true; Want = m.Groups[1].Success ? 0 : m.Groups[2].Value == "sonnet-high" ? 1 : m.Groups[2].Value == "opus-medium" ? 2 : 3;
                    Why = m.Groups[3].Value.Trim(); held = held.Substring(e + 2);
                }
                return o.ToString();
            }
            /// <summary>The text is over, so what looked like a beginning was none.</summary>
            public string End() { string s = held; held = ""; StringBuilder o = new StringBuilder(); Out(o, s); return o.ToString(); }
            void Out(StringBuilder o, string s) { if (s.Trim().Length > 0) Clear(); o.Append(s); } // only the last line counts
        }
    }

    sealed partial class Session
    {
        /// <summary>The level of the model "Auto" the next message runs on.</summary>
        public int Rung;
        bool declined; DateTime rested = DateTime.UtcNow;
        static string NoMeans { get { return L.T("The user declined this action. Don't try it another way; ask the user what they want.", "User menolak aksi ini. Jangan dicoba lewat cara lain; tanya user maunya gimana."); } }

        /// <summary>The user picked a model or depth, which counts more than anything Auto was about to do.</summary>
        public void Picked() { Rung = 0; declined = false; DropAsk(); }
        void DropAsk() { if (Pending.RemoveAll(delegate(PermReq r) { return r.Up; }) > 0) sink.PermissionChanged(); }

        /// <summary>A message from the user: an open question about Opus high is answered by it, and after an hour the CLI has to read everything again anyway.</summary>
        void NewTask()
        {
            DropAsk(); declined = false;
            if (Rung == 0 || !Auto.On(cfg) || DateTime.UtcNow - rested < TimeSpan.FromHours(1)) return;
            Rung = 0; sink.Climb(L.T("↓ Back to ", "↓ Balik ke ") + Auto.Name(0));
        }

        /// <summary>Reader thread: counts steps that failed one after another. When nothing is running anymore the turn is ended, to go on at a higher level.</summary>
        void Count(Turn t, object o)
        {
            foreach (object b in Json.L(o, "message", "content"))
            {
                if (Json.S(b, "type") != "tool_result") continue;
                t.Open.Remove(Json.S(b, "tool_use_id") ?? "");
                if (!Json.B(b, "is_error", false)) t.Fails = 0;
                else if (!Json.Write(Json.Get(b, "content")).Contains(Json.Write(NoMeans).Trim('"'))) t.Fails++; // a no from the user is not a failure
            }
            if (t.Fails < Auto.Limit || t.Open.Count > 0 || t.Forced || t.Rung >= Auto.Top) return;
            t.Forced = true;
            ThreadPool.QueueUserWorkItem(delegate { t.Write(Json.Obj("type", "control_request", "request_id", "up", "request", Json.Obj("subtype", "interrupt"))); Thread.Sleep(2500); if (t.Forced) t.Kill(); });
        }

        /// <summary>The turn is over. True when it goes on at a higher level, or waits for the user's answer about that.</summary>
        bool Climbed(Turn t, bool ok)
        {
            rested = DateTime.UtcNow; bool forced = t.Forced; int? want = t.Sieve.Want; string why = OneLine(t.Sieve.Why ?? "");
            t.Forced = false; t.Sieve.Fresh();
            if (!t.Climbs || t.Stopped || !Auto.On(cfg)) return false;
            if (forced) { want = Auto.Top; why = Auto.Limit + L.T(" steps in a row failed", " langkah berturut-turut gagal"); }
            else if (!ok) { if (Rung > 0) { Rung = 0; sink.Climb(L.T("↓ That failed, the next message starts on ", "↓ Gagal, pesan berikutnya mulai dari ") + Auto.Name(0)); } return false; }
            if (want == null || Id == null) return false;
            if (want == 0) { if (Rung > 0) { Rung = 0; sink.Climb(L.T("↓ The heavy part is done, back to ", "↓ Yang berat udah beres, balik ke ") + Auto.Name(0)); } return false; }
            int to = Math.Max(want.Value, Rung + 1); if (Rung < Auto.Top) to = Math.Min(to, Auto.Top);
            if (to > Auto.Top + 1 || to > Auto.Top && declined) return false;
            sink.PermissionChanged();
            if (to <= Auto.Top) { Up(to, why); return true; }
            PermReq r = new PermReq(); r.Up = true; r.Tool = Auto.Name(to); r.Why = why; Pending.Add(r); sink.Climb(null); sink.PermissionChanged(); return true;
        }

        void Up(int to, string why)
        {
            Rung = to; sink.Climb(L.T("↑ Moved up to ", "↑ Naik ke ") + Auto.Name(to) + (why == "" ? "" : ": " + why));
            Go("[Automatic message from Meong] You now run as " + Auto.Name(to) + (why == "" ? "" : ", because: " + why) + ". Continue the user's task where it stopped. Don't start over and don't repeat what was already said.", null); sink.Climb(null);
        }

        /// <summary>The user's answer about Opus high.</summary>
        void Decide(PermReq r, bool yes)
        {
            if (Busy || !Pending.Remove(r)) return; sink.PermissionChanged();
            if (yes) { Up(Auto.Top + 1, r.Why); return; }
            declined = true; Go("[Automatic message from Meong] The user doesn't want to use " + r.Tool + ". Stay at this level and continue the task as well as you can. Say honestly what you are not sure about.", null); sink.Climb(null);
        }
    }
}
