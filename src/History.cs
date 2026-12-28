using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Meong
{
    /// <summary>One saved conversation: what was on screen plus the CLI session id needed to continue it.
    /// File format: first line is the description, every other line is one [kind, text] item.</summary>
    sealed class ChatLog
    {
        public string Key = Guid.NewGuid().ToString("N"), Id, Ai = "claude", Folder = "", Title = "", Cat = "";
        public DateTime At = DateTime.UtcNow;
        public bool Cut;                                    // was still answering when it was last saved
        public bool Saver;                                  // started with the token saver, and stays that way
        public bool AllowAll;                               // remembered while Meong runs, never written to disk
        public List<string[]> Items = new List<string[]>(); // null = not read from disk yet

        public void Add(string kind, string text)
        {
            Items.Add(new string[] { kind, text }); At = DateTime.UtcNow;
            int n = 0; foreach (string[] i in Items) n += i[1].Length;
            while (n > ChatStore.MaxChars && Items.Count > 1) { n -= Items[0][1].Length; Items.RemoveAt(0); }
        }
        public string Ago()
        {
            TimeSpan t = DateTime.UtcNow - At;
            if (t.TotalMinutes < 1) return L.T("just now", "barusan");
            if (t.TotalHours < 1) return (int)t.TotalMinutes + L.T(" min ago", " mnt lalu");
            if (t.TotalDays < 1) return (int)t.TotalHours + L.T(" h ago", " jam lalu");
            return t.TotalDays < 7 ? (int)t.TotalDays + L.T(" d ago", " hari lalu") : At.ToLocalTime().ToString(L.T("d MMM yyyy", "dd/MM/yy"), CultureInfo.InvariantCulture);
        }
    }

    /// <summary>Saved conversations, newest first. UI thread only.</summary>
    static class ChatStore
    {
        public const int MaxChars = 200000, MaxChats = 200;
        static List<ChatLog> all;
        static string Dir { get { return Path.Combine(Config.Dir, "chats"); } }
        static string FileOf(ChatLog c) { return Path.Combine(Dir, c.Key + ".jsonl"); }

        public static List<ChatLog> All()
        {
            if (all == null)
            {
                all = new List<ChatLog>();
                if (Directory.Exists(Dir)) foreach (string f in Directory.GetFiles(Dir, "*.jsonl"))
                        try { using (StreamReader r = new StreamReader(f, Encoding.UTF8)) all.Add(Head(Path.GetFileNameWithoutExtension(f), Json.Parse(r.ReadLine() ?? ""))); }
                        catch (Exception e) { App.Log(e); } // skip a damaged file, keep the rest
            }
            all.Sort(delegate(ChatLog a, ChatLog b) { return b.At.CompareTo(a.At); });
            return all;
        }

        static ChatLog Head(string key, object o)
        {
            ChatLog c = new ChatLog(); c.Key = key; c.Items = null;
            string id = Json.S(o, "id"); c.Id = id != null && Session.IdOk.IsMatch(id) ? id : null;
            c.Ai = Json.S(o, "ai") ?? "claude"; c.Folder = Json.S(o, "folder") ?? Config.DefaultFolder; c.Title = Json.S(o, "title") ?? ""; c.Cat = Json.S(o, "cat") ?? "";
            c.Cut = Json.B(o, "cut", false); c.Saver = Json.B(o, "saver", false);
            DateTime at; c.At = DateTime.TryParse(Json.S(o, "at"), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out at) ? at : DateTime.MinValue;
            return c;
        }

        /// <summary>Reads the messages of a chat that so far only has its description loaded.</summary>
        public static void Read(ChatLog c)
        {
            if (c.Items != null) return;
            List<string[]> l = new List<string[]>(); string[] lines = File.ReadAllLines(FileOf(c), Encoding.UTF8);
            for (int i = 1; i < lines.Length; i++)
            {
                List<object> p; try { p = Json.Parse(lines[i]) as List<object>; } catch (FormatException) { continue; }
                if (p != null && p.Count == 2 && p[0] is string && p[1] is string) l.Add(new string[] { (string)p[0], (string)p[1] });
            }
            c.Items = l;
        }

        public static void Save(ChatLog c)
        {
            if (c.Items == null || c.Items.Count == 0) return;
            List<ChatLog> l = All(); if (!l.Contains(c)) l.Add(c);
            StringBuilder b = new StringBuilder();
            b.Append(Json.Write(Json.Obj("id", c.Id, "ai", c.Ai, "folder", c.Folder, "title", c.Title, "cat", c.Cat, "cut", c.Cut, "saver", c.Saver, "at", c.At.ToString("o", CultureInfo.InvariantCulture)))).Append('\n');
            foreach (string[] i in c.Items) b.Append(Json.Write(i)).Append('\n');
            try
            {
                Directory.CreateDirectory(Dir); string f = FileOf(c), tmp = f + ".tmp";
                File.WriteAllText(tmp, b.ToString(), new UTF8Encoding(false));
                if (File.Exists(f)) File.Replace(tmp, f, null); else File.Move(tmp, f);
                for (All(); l.Count > MaxChats; l.RemoveAt(l.Count - 1)) File.Delete(FileOf(l[l.Count - 1]));
            }
            catch (IOException e) { App.Log(e); } catch (UnauthorizedAccessException e) { App.Log(e); }
        }
    }
}
