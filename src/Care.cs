using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Meong
{
    /// <summary>Everything the user can do with a cat, in the right-click menu and in the "/" menu.</summary>
    static class Care
    {
        public static void Menu(ToolStripItemCollection c, App app, PetForm p)
        {
            ToolStripMenuItem f = App.Item(c, L.T("Feed", "Kasih makan"), false, null);
            foreach (Food x0 in Food.All) { Food x = x0; App.Item(f.DropDownItems, Label(p.Life, x), false, delegate { Say(p, p.Feed(x), false); }); }
            ToolStripMenuItem w = App.Item(c, L.T("Play", "Main"), false, null);
            App.Item(w.DropDownItems, L.T("Throw the ball", "Lempar bola"), false, delegate { app.ThrowBall(p); });
            if (app.Ball != null) App.Item(w.DropDownItems, L.T("Put the ball away", "Simpan bola"), false, app.StowBall);
            App.Item(w.DropDownItems, L.T("Take out the feather wand", "Keluarin bulu kucing"), false, delegate { app.TakeWand(p); });
            if (app.Wand != null) App.Item(w.DropDownItems, L.T("Put the feather wand away", "Simpan bulu kucing"), false, app.StowWand);
            foreach (PetForm o0 in app.Pets) { PetForm o = o0; if (o != p) App.Item(w.DropDownItems, L.T("With ", "Bareng ") + o.Cfg.Name, false, delegate { Say(p, app.PlayTogether(p, o), false); }); }
            App.Item(c, L.T("Stay put", "Diam di tempat"), p.Cfg.Stay, delegate { app.FlipStay(p); });
            c.Add("-");
            App.Item(c, L.T(p.Cfg.Name + "'s card…", "Kartu " + p.Cfg.Name + "…"), false, delegate { app.ShowCard(p); });
            App.Item(c, L.T("Rename ", "Ganti nama ") + p.Cfg.Name + "…", false, delegate { app.NameCat(p); });
        }
        /// <summary>"Add a cat" with who can come; not there when all five are here.</summary>
        public static void Adds(ToolStripItemCollection c, App app, PetForm by)
        {
            List<Choice> l = App.Adds(); if (l.Count == 0) return; ToolStripMenuItem m = App.Item(c, L.T("Add a cat", "Tambah kucing"), false, null);
            foreach (Choice x0 in l) { Choice x = x0; App.Item(m.DropDownItems, x.Label + (x.Id == "new" ? "…" : ""), false, delegate { string e = app.Add(x.Id, by); if (e != null) throw new InvalidOperationException(e); }); }
        }
        /// <summary>The other cats, to choose one to play with.</summary>
        public static List<Choice> Friends(App app, PetForm p) { List<Choice> l = new List<Choice>(); foreach (PetForm o in app.Pets) if (o != p) { Choice c = new Choice(o.Cfg.Id, o.Cfg.Name, "", false); c.Find = o.Cfg.Name; c.Dot = Palette.Get(o.Cfg.Color).C[2]; l.Add(c); } return l; }
        public static string Together(App app, PetForm p, string id) { PetForm o = app.Pets.Find(delegate(PetForm q) { return q.Cfg.Id == id; }); return o == null || o == p ? L.T("That cat isn't here.", "Kucing itu nggak ada di sini.") : app.PlayTogether(p, o); }
        public static string Label(Life l, Food f) { return f.Name + (l.KnowsFav && l.Fav == f ? L.T(" (favorite)", " (favorit)") : ""); }

        /// <summary>Tells the result in the chat; from a menu only when the chat is already open or something went wrong.</summary>
        static void Say(PetForm p, string s, bool chat) { if (s == null) return; if (!chat && !p.Chat.Visible) { App.Ask(s); return; } p.Chat.Info(s); }

        public static void Commands(List<Command> l, App app, PetForm p)
        {
            l.Add(Cmd(L.T("feed", "makan"), L.T("Feed ", "Kasih makan ") + p.Cfg.Name, "", delegate
            {
                List<Choice> o = new List<Choice>(); foreach (Food f in Food.All) { Choice c = new Choice(f.Name.ToLowerInvariant(), Label(p.Life, f), "", false); c.Find += "\n" + f.Id; o.Add(c); } return o; // found in both languages
            }, delegate(string v) { Say(p, p.Feed(Food.Get(v)), true); }, "feed", "makan"));
            l.Add(Cmd(L.T("ball", "bola"), L.T("Throw the ball. Drag it and let go to throw again", "Lempar bola. Seret terus lepas buat ngelempar lagi"), "", null, delegate { app.Ui.Post(delegate { app.ThrowBall(p); }, null); }, "ball", "bola", "play", "main"));
            l.Add(Cmd(L.T("feather", "bulu"), L.T("Take out the feather wand. Drag it around and the cats jump for it", "Keluarin bulu kucing. Seret-seret, nanti kucingnya ngejar dan loncat"), "", null, delegate { app.Ui.Post(delegate { app.TakeWand(p); }, null); }, "feather", "bulu", "wand"));
            if (app.Pets.Count > 1) l.Add(Cmd(L.T("together", "bareng"), L.T("Play with another cat", "Main bareng kucing lain"), "", delegate { return Friends(app, p); }, delegate(string v) { app.Ui.Post(delegate { Say(p, Together(app, p, v), true); }, null); }, "together", "bareng", "friend", "temen"));
            l.Add(Cmd(L.T("stay", "diam"), p.Cfg.Stay ? L.T("Let " + p.Cfg.Name + " wander around again", "Bolehin " + p.Cfg.Name + " jalan-jalan lagi") : L.T("Make " + p.Cfg.Name + " stay put", "Suruh " + p.Cfg.Name + " diam di tempat"), "", null, delegate
            {
                app.FlipStay(p); p.Chat.Info(p.Cfg.Name + (p.Cfg.Stay ? L.T(" stays put now.", " sekarang diam di tempat.") : L.T(" wanders around again.", " jalan-jalan lagi.")));
            }, "stay", "diam"));
            l.Add(Cmd(L.T("card", "kartu"), L.T("How " + p.Cfg.Name + " feels and what it remembers", "Lapar, senang, sayang, dan ingatan " + p.Cfg.Name), "", null, delegate { app.Ui.Post(delegate { app.ShowCard(p); }, null); }, "card", "kartu"));
            l.Add(Cmd(L.T("remember", "ingat"), L.T("Ask " + p.Cfg.Name + " to remember something about you", "Suruh " + p.Cfg.Name + " ingat sesuatu soal lo"), L.T("<what to remember>", "<yang mau diingat>"), null, delegate(string v) { p.Chat.Info(p.Life.Learn(v) ?? L.T("OK, " + p.Cfg.Name + " will remember: ", "Oke, " + p.Cfg.Name + " ingat: ") + v); }, "remember", "ingat"));
            l.Add(Cmd(L.T("forget", "lupa"), L.T("Forget one memory", "Hapus satu ingatan"), "", delegate
            {
                List<Choice> o = new List<Choice>(); for (int i = 0; i < p.Life.Facts.Count; i++) o.Add(new Choice("" + (i + 1), p.Life.Facts[i], "", false));
                if (o.Count == 0) o.Add(new Choice("-", L.T("Nothing remembered yet", "Belum ada yang diingat"), "", false)); return o;
            }, delegate(string v) { int n; if (int.TryParse(v, out n)) { p.Life.Forget(n - 1); p.Chat.Info(L.T("Forgotten.", "Udah dilupain.")); } }, "forget", "lupa"));
            l.Add(Cmd(L.T("name", "nama"), L.T("Rename ", "Ganti nama ") + p.Cfg.Name, L.T("<new name>", "<nama baru>"), null, delegate(string v) { p.Chat.Info(app.Rename(p, v) ?? L.T("The name is now ", "Sekarang namanya ") + p.Cfg.Name + "."); }, "name", "nama"));
        }
        static Command Cmd(string name, string desc, string hint, Func<List<Choice>> options, Action<string> run, params string[] alias)
        {
            Command c = new Command(); c.Name = name; c.Desc = desc; c.Hint = hint; c.Options = options; c.Run = run; c.Alias = alias; return c;
        }
    }
}
