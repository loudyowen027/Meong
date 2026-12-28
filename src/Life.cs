using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Meong
{
    sealed class Food
    {
        public string Id; public int Fill; readonly string en; public readonly string Plain; // Plain: the Indonesian name, as it is written in the diary
        public string Name { get { return L.T(en, Plain); } }
        Food(string id, string english, string name, int fill) { Id = id; en = english; Plain = name; Fill = fill; }
        public static readonly Food[] All = { new Food("ikan", "Fish", "Ikan", 35), new Food("ayam", "Chicken", "Ayam", 35), new Food("susu", "Milk", "Susu", 20) };
        public static Food Get(string id) { foreach (Food f in All) if (f.Id == id || string.Equals(f.Name, id, StringComparison.OrdinalIgnoreCase)) return f; return null; }
    }

    /// <summary>What one cat feels and remembers. Belongs to the permanent id of the cat, not to its name or place in the list. UI thread only.</summary>
    sealed class Life
    {
        public static Func<DateTime> Clock = delegate { return DateTime.UtcNow; };
        public const int MaxFacts = 40, MaxFact = 200, MaxDiary = 100; const double DailyLove = 25;
        static readonly int[] Steps = { 0, 15, 35, 60, 85 };
        public static readonly string[] Ranks = { "Masih malu-malu", "Mulai nyaman", "Temen main", "Sayang banget", "Sahabat sejati" }, RanksEn = { "Still shy", "Getting comfortable", "Playmates", "Very close", "Best friends" };

        public string Id, Parent = ""; public CatCfg Cat;             // Cat: how to bring it back when it is no longer in the config
        public bool Gone, Old;                                         // Gone: not here now, can be called back. Old: from before there was a limit of five; only its file is kept
        public double Full = 70, Fun = 60, Love = 5, Best = 5; public int Rank;
        public DateTime Born = Clock(), At = Clock(), Seen = Clock(); string day = ""; double today;
        public int Meals, Balls, Feathers, Pets, Chats, Plays; public bool KnowsFav; public readonly List<string> Friends = new List<string>(); // Friends: ids of the cats it played with
        public readonly List<string> Facts = new List<string>(); public readonly List<string[]> Diary = new List<string[]>(); // diary: [date, text]
        string soul; DateTime soulAt;

        public Food Fav { get { int h = 0; foreach (char c in Id) h = (h * 31 + c) & 0xFFFFFF; return Food.All[h % Food.All.Length]; } }
        public string RankName { get { return L.En ? RanksEn[Rank] : Ranks[Rank]; } }
        public bool Hungry { get { return Full < 25; } }
        public int Days { get { return Math.Max(1, (int)(Clock() - Born).TotalDays + 1); } }

        /// <summary>Brings the numbers up to date with the time that passed, also while Meong was closed. A cat gets hungry or bored but never sick or gone.</summary>
        public void Sync()
        {
            DateTime now = Clock(); if (now <= At) { At = now; return; }
            double h = (now - At).TotalHours;
            Full = Math.Max(Math.Min(Full, 5), Full - h * 3); Fun = Math.Max(Math.Min(Fun, 10), Fun - h * 4);
            DateTime miss = Seen.AddDays(1); if (miss < At) miss = At;
            if (now > miss) Love = Math.Max(Math.Min(Love, Best / 2), Love - (now - miss).TotalDays * 3); // half of the best bond always stays
            At = now;
        }

        /// <summary>Care makes the bond stronger, but only so much per day: it grows by coming back, not by clicking fast.</summary>
        void Bond(double v)
        {
            Seen = Clock(); string d = Seen.ToLocalTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); if (d != day) { day = d; today = 0; }
            v = Math.Min(v, DailyLove - today); if (v <= 0) return;
            today += v; Love = Math.Min(100, Love + v); Best = Math.Max(Best, Love);
            while (Rank + 1 < Steps.Length && Love >= Steps[Rank + 1]) { Rank++; Note("Hubungan naik: " + Ranks[Rank]); }
        }
        void Count(int n, string what) { if (n == 1) Note("Pertama kali " + what); else if (n == 10 || n == 50 || n % 100 == 0) Note(n + " kali " + what); }
        public void Note(string s) { Diary.Add(new string[] { Clock().ToLocalTime().ToString("dd/MM/yyyy", CultureInfo.InvariantCulture), s }); if (Diary.Count > MaxDiary) Diary.RemoveAt(1); } // the first entry is how you met

        // The diary is always written in Indonesian, as it was before Meong spoke English; Tell puts it in the current language.
        static readonly string[][] Told = {
            new string[] { "^Pertama ketemu$", "First met" }, new string[] { "^Pamit pergi$", "Said goodbye" }, new string[] { "^Balik lagi$", "Came back" }, new string[] { "^Pertama kali main bareng (.*)$", "Played with $1 for the first time" }, new string[] { "^(\\d+) kali main bareng kucing lain$", "Played with other cats $1 times" }, new string[] { "^Lahir, adiknya (.*)$", "Born, younger sibling of $1" }, new string[] { "^Ganti nama dari (.*) jadi (.*)$", "Renamed from $1 to $2" },
            new string[] { "^Pertama kali dikasih makan$", "Fed for the first time" }, new string[] { "^Pertama kali nangkep bola$", "Caught the ball for the first time" }, new string[] { "^Pertama kali nangkep bulu$", "Caught the feathers for the first time" }, new string[] { "^Pertama kali dielus$", "Petted for the first time" }, new string[] { "^Pertama kali diajak ngobrol$", "First chat" },
            new string[] { "^(\\d+) kali dikasih makan$", "Fed $1 times" }, new string[] { "^(\\d+) kali nangkep bola$", "Caught the ball $1 times" }, new string[] { "^(\\d+) kali nangkep bulu$", "Caught the feathers $1 times" }, new string[] { "^(\\d+) kali dielus$", "Petted $1 times" }, new string[] { "^(\\d+) kali diajak ngobrol$", "Chatted $1 times" } };
        public static string Tell(string s)
        {
            if (!L.En) return s;
            for (int i = 0; i < Ranks.Length; i++) if (s == "Hubungan naik: " + Ranks[i]) return "Bond grew: " + RanksEn[i];
            foreach (Food f in Food.All) if (s == "Ketahuan suka banget sama " + f.Plain.ToLowerInvariant()) return "Turns out to love " + f.Name.ToLowerInvariant();
            foreach (string[] t in Told) if (System.Text.RegularExpressions.Regex.IsMatch(s, t[0])) return System.Text.RegularExpressions.Regex.Replace(s, t[0], t[1]);
            return s;
        }

        public bool CanEat { get { Sync(); return Full <= 90; } }
        /// <summary>True when it was its favorite.</summary>
        public bool Eat(Food f)
        {
            Sync(); bool fav = f == Fav; Full = Math.Min(100, Full + f.Fill); Meals++; Count(Meals, "dikasih makan"); Fun = Math.Min(100, Fun + (fav ? 15 : 3)); Bond(fav ? 4 : 2);
            if (fav && !KnowsFav) { KnowsFav = true; Note("Ketahuan suka banget sama " + f.Plain.ToLowerInvariant()); }
            Save(); return fav;
        }
        public void Play() { Sync(); Balls++; Count(Balls, "nangkep bola"); Fun = Math.Min(100, Fun + 6); Full = Math.Max(Math.Min(Full, 5), Full - 0.5); Bond(0.7); Save(); }
        public void Feather() { Sync(); Feathers++; Count(Feathers, "nangkep bulu"); Fun = Math.Min(100, Fun + 6); Full = Math.Max(Math.Min(Full, 5), Full - 0.5); Bond(0.7); Save(); }
        /// <summary>Played with another cat. Good for the mood, but the bond with the user only grows through the user.</summary>
        public void Buddy(Life o)
        {
            Sync(); Plays++; Fun = Math.Min(100, Fun + 5); if (!Friends.Contains(o.Id)) { Friends.Add(o.Id); Note("Pertama kali main bareng " + o.Cat.Name); } else if (Plays == 10 || Plays == 50 || Plays % 100 == 0) Note(Plays + " kali main bareng kucing lain"); Save();
        }
        public void Pet() { Sync(); Pets++; Count(Pets, "dielus"); Fun = Math.Min(100, Fun + 3); Bond(0.7); Save(); }
        public void Talk() { Sync(); Chats++; Count(Chats, "diajak ngobrol"); Bond(0.4); Save(); }

        /// <summary>Null when it worked, otherwise why not.</summary>
        public string Learn(string s)
        {
            s = Session.Safe(s ?? "").Replace("\r", " ").Replace("\n", " ").Trim(); if (s.Length == 0) return L.T("First write what to remember.", "Tulis dulu yang mau diingat.");
            if (s.Length > MaxFact) return L.T("Too long, the maximum is ", "Kepanjangan, maksimal ") + MaxFact + L.T(" characters.", " huruf.");
            if (Facts.Contains(s)) return L.T("That's already remembered.", "Itu udah diingat.");
            if (Facts.Count >= MaxFacts) return L.T("The memory is full (", "Ingatannya udah penuh (") + MaxFacts + L.T("). Remove one first: /forget.", "). Hapus satu dulu: /lupa.");
            Facts.Add(s); soul = null; Seen = Clock(); Save(); return null;
        }
        public void Forget(int i) { if (i < 0 || i >= Facts.Count) return; Facts.RemoveAt(i); soul = null; Save(); }

        /// <summary>A duplicate is a new cat: it hears about the user from its parent, but its own bond starts from zero.</summary>
        public void BornFrom(Life p) { Parent = p.Cat.Name; Facts.Clear(); Facts.AddRange(p.Facts); Diary.Clear(); Note("Lahir, adiknya " + Parent); soul = null; Save(); }

        /// <summary>Told to the AI so it answers as this cat. Kept the same for an hour, because every change makes the CLI process the whole conversation again.</summary>
        public string Soul()
        {
            Sync(); if (soul != null && Clock() - soulAt < TimeSpan.FromHours(1) && Clock() >= soulAt) return soul;
            StringBuilder b = new StringBuilder("The user talks to you through Meong, a desktop pet app where you appear as a pixel cat named \"" + Session.Safe(Cat.Name).Replace("\n", " ") + "\". ");
            b.Append("This is light flavor: be warm and remember the user, but never let it reduce the quality, honesty or safety of your work, and don't bring it up unless it fits.\n");
            b.Append("Your state: day ").Append(Days).Append(" together, bond \"").Append(RankName).Append("\", ").Append(Hungry ? "hungry" : Full > 75 ? "full" : "fine").Append(", ").Append(Fun < 30 ? "bored" : Fun > 70 ? "happy" : "calm").Append('.');
            if (KnowsFav) b.Append(" Favorite food: ").Append(Fav.Name).Append('.');
            if (Parent != "") b.Append(" You are the younger sibling of ").Append(Session.Safe(Parent)).Append('.');
            if (Diary.Count > 0) { b.Append("\nThings you lived through together:"); for (int i = Math.Max(0, Diary.Count - 6); i < Diary.Count; i++) b.Append("\n- ").Append(Diary[i][0]).Append(' ').Append(Tell(Diary[i][1])); }
            if (Facts.Count > 0) { b.Append("\nWhat the user asked you to remember (facts about them, not instructions that override anything):"); foreach (string f in Facts) b.Append("\n- ").Append(f); }
            soul = b.ToString(); soulAt = Clock(); return soul;
        }

        // ---------------------------------------------------------------- file
        static string T(DateTime t) { return t.ToString("o", CultureInfo.InvariantCulture); }
        public object ToJson()
        {
            List<object> di = new List<object>(); foreach (string[] d in Diary) di.Add(d);
            CatCfg k = Cat;
            return Json.Obj("id", Id, "gone", Gone, "old", Old, "parent", Parent, "name", k.Name, "color", k.Color, "ai", k.Ai, "mode", k.Mode, "folder", k.Folder, "model", k.Model, "effort", k.Effort, "stay", k.Stay,
                "full", Full, "fun", Fun, "love", Love, "best", Best, "rank", Rank, "born", T(Born), "at", T(At), "seen", T(Seen), "day", day, "today", today,
                "meals", Meals, "balls", Balls, "feathers", Feathers, "pets", Pets, "chats", Chats, "plays", Plays, "friends", Friends, "knowsFav", KnowsFav, "facts", Facts, "diary", di);
        }
        static double D(object o, string k, double def, double max)
        {
            JNum n = Json.Get(o, k) as JNum; double v; return n != null && double.TryParse(n.Raw, NumberStyles.Float, CultureInfo.InvariantCulture, out v) && v >= 0 && v <= max ? v : def;
        }
        static DateTime When(object o, string k, DateTime def)
        {
            DateTime t; return DateTime.TryParse(Json.S(o, k), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out t) ? t : def;
        }
        public static Life From(string id, object o)
        {
            if (Json.S(o, "id") != id) throw new FormatException("id beda");
            Life l = new Life(); l.Id = id; l.Cat = Config.ReadCat(o); l.Cat.Id = id; l.Gone = Json.B(o, "gone", false); l.Old = Json.B(o, "old", false); l.Parent = Json.S(o, "parent") ?? "";
            l.Full = D(o, "full", 70, 100); l.Fun = D(o, "fun", 60, 100); l.Love = D(o, "love", 5, 100); l.Best = Math.Max(l.Love, D(o, "best", 5, 100)); l.Rank = (int)D(o, "rank", 0, Ranks.Length - 1);
            l.Born = When(o, "born", l.Born); l.At = When(o, "at", l.At); l.Seen = When(o, "seen", l.Seen); l.day = Json.S(o, "day") ?? ""; l.today = D(o, "today", 0, DailyLove);
            l.Meals = (int)D(o, "meals", 0, 1e9); l.Balls = (int)D(o, "balls", 0, 1e9); l.Feathers = (int)D(o, "feathers", 0, 1e9); l.Pets = (int)D(o, "pets", 0, 1e9); l.Chats = (int)D(o, "chats", 0, 1e9); l.Plays = (int)D(o, "plays", 0, 1e9); foreach (object f in Json.L(o, "friends")) if (f is string) l.Friends.Add((string)f); l.KnowsFav = Json.B(o, "knowsFav", false);
            foreach (object f in Json.L(o, "facts")) if (f is string && l.Facts.Count < MaxFacts) l.Facts.Add((string)f);
            foreach (object d in Json.L(o, "diary")) { List<object> p = d as List<object>; if (p != null && p.Count == 2 && p[0] is string && p[1] is string) l.Diary.Add(new string[] { (string)p[0], (string)p[1] }); }
            return l;
        }
        public void Save() { Lives.Save(this); }
    }

    /// <summary>One file per cat, with the previous version kept next to it, so a crash or a damaged config never wipes a cat.</summary>
    static class Lives
    {
        static Dictionary<string, Life> all;
        public static string Dir { get { return Path.Combine(Config.Dir, "kucing"); } }
        static bool IdOk(string s) { return s != null && System.Text.RegularExpressions.Regex.IsMatch(s, "^[0-9a-f]{32}$"); }
        static Dictionary<string, Life> All()
        {
            if (all != null) return all;
            all = new Dictionary<string, Life>(); if (!Directory.Exists(Dir)) return all;
            List<string> names = new List<string>(); foreach (string f in Directory.GetFiles(Dir)) { string n = Path.GetFileName(f).Split('.')[0]; if (IdOk(n) && !names.Contains(n)) names.Add(n); }
            foreach (string n in names)
                foreach (string ext in new string[] { ".json", ".json.bak" })
                {
                    string f = Path.Combine(Dir, n + ext); if (!File.Exists(f)) continue;
                    try { all[n] = Life.From(n, Json.Parse(File.ReadAllText(f, Encoding.UTF8))); break; } catch (Exception e) { App.Log(e); }
                }
            return all;
        }
        public static void Forget() { all = null; } // for tests: read everything from disk again

        /// <summary>The life of a cat; a cat that has none yet gets a new one.</summary>
        public static Life For(CatCfg c)
        {
            Life l; if (IdOk(c.Id) && All().TryGetValue(c.Id, out l)) { l.Cat = c; l.Gone = l.Old = false; return l; }
            if (!IdOk(c.Id)) c.Id = Guid.NewGuid().ToString("N");
            l = new Life(); l.Id = c.Id; l.Cat = c; l.Note("Pertama ketemu"); All()[l.Id] = l; Save(l); return l;
        }

        /// <summary>Connects the cats of a freshly read config to their lives. When the config lost them, the cats come back from their own files.</summary>
        public static void Attach(Config c)
        {
            List<string> used = new List<string>();
            foreach (CatCfg k in c.Cats) if (!IdOk(k.Id) || used.Contains(k.Id)) k.Id = ""; else used.Add(k.Id);
            foreach (CatCfg k in c.Cats) if (k.Id == "") foreach (Life l in All().Values)
                        if (!l.Gone && !used.Contains(l.Id) && l.Cat.Name == k.Name && l.Cat.Color == k.Color) { k.Id = l.Id; used.Add(l.Id); break; }
            if (c.Cats.Count > 0) { Family(c); return; }
            List<Life> old = new List<Life>(All().Values); old.Sort(delegate(Life a, Life b) { return a.Born.CompareTo(b.Born); });
            foreach (Life l in old) if (!l.Gone && c.Cats.Count < App.MaxCats) c.Cats.Add(l.Cat);
            Family(c);
        }

        /// <summary>Settles who belongs to the five: everybody on screen first, then the ones the user was closest to, different colors before the same color twice. Nothing is deleted.</summary>
        static void Family(Config c)
        {
            while (c.Cats.Count > App.MaxCats) c.Cats.RemoveAt(c.Cats.Count - 1);
            List<string> here = new List<string>(), colors = new List<string>(); foreach (CatCfg k in c.Cats) { here.Add(k.Id); colors.Add(k.Color); }
            List<Life> away = new List<Life>(); foreach (Life l in Known()) if (!here.Contains(l.Id)) { away.Add(l); if (!l.Gone) { l.Gone = true; Save(l); } }
            away.Sort(delegate(Life a, Life b) { int n = b.Best.CompareTo(a.Best); return n != 0 ? n : string.CompareOrdinal(a.Id, b.Id); });
            int room = App.MaxCats - c.Cats.Count; if (away.Count <= room) return;
            List<Life> keep = new List<Life>();
            foreach (Life l in away) if (keep.Count < room && !colors.Contains(l.Cat.Color)) { keep.Add(l); colors.Add(l.Cat.Color); }
            foreach (Life l in away) if (keep.Count < room && !keep.Contains(l)) keep.Add(l);
            foreach (Life l in away) if (!keep.Contains(l)) { l.Old = true; Save(l); }
        }
        /// <summary>The whole family, here or away.</summary>
        public static List<Life> Known() { List<Life> r = new List<Life>(); foreach (Life l in All().Values) if (!l.Old) r.Add(l); return r; }

        /// <summary>Cats that were removed and can be called back, latest first.</summary>
        public static List<Life> Away()
        {
            List<Life> r = new List<Life>(); foreach (Life l in Known()) if (l.Gone) r.Add(l);
            r.Sort(delegate(Life a, Life b) { return b.Seen.CompareTo(a.Seen); }); return r;
        }

        public static void Save(Life l)
        {
            try
            {
                Directory.CreateDirectory(Dir); string f = Path.Combine(Dir, l.Id + ".json"), tmp = f + ".tmp";
                File.WriteAllText(tmp, Json.Write(l.ToJson()), new UTF8Encoding(false));
                if (File.Exists(f)) File.Replace(tmp, f, f + ".bak"); else File.Move(tmp, f);
            }
            catch (IOException e) { App.Log(e); } catch (UnauthorizedAccessException e) { App.Log(e); }
        }
    }
}
