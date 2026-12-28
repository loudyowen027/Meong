using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace Meong
{
    sealed class Choice
    {
        public string Id, Label, Desc, Find; public bool On, Off; public int Dot = -1; // Find: the text a typed filter is matched against; Off: can't be picked; Dot: a color to show, 0xRRGGBB
        public Choice(string id, string label, string desc, bool on) { Id = id; Label = label; Desc = desc; On = on; Find = id + "\n" + label; }
    }

    /// <summary>One entry of the "/" menu. Run == null means the text is sent to the CLI as is.</summary>
    sealed class Command
    {
        public string Name, Hint = "", Desc = ""; public string[] Alias = new string[0];
        public Func<List<Choice>> Options; public Action<string> Run;

        public bool Is(string n)
        {
            if (string.Equals(Name, n, StringComparison.OrdinalIgnoreCase)) return true;
            foreach (string a in Alias) if (string.Equals(a, n, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }
        public bool Starts(string q)
        {
            if (Name.StartsWith(q, StringComparison.OrdinalIgnoreCase)) return true;
            foreach (string a in Alias) if (a.StartsWith(q, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }
    }

    sealed class Row { public Command Cmd; public Choice Pick; }

    static class Slash
    {
        public static Command Find(List<Command> all, string name) { foreach (Command c in all) if (c.Is(name)) return c; return null; }
        static bool Has(string s, string q) { return s != null && s.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0; }

        /// <summary>Splits "/name rest"; false when the text is not a command.</summary>
        public static bool Split(string text, out string name, out string arg)
        {
            name = arg = "";
            if (text.Length == 0 || text[0] != '/' || text.IndexOf('\n') >= 0) return false;
            int sp = text.IndexOf(' ');
            name = sp < 0 ? text.Substring(1) : text.Substring(1, sp - 1); arg = sp < 0 ? "" : text.Substring(sp + 1).Trim();
            return true;
        }

        /// <summary>What the menu shows for the text typed so far.</summary>
        public static List<Row> Rows(string text, List<Command> all)
        {
            List<Row> r = new List<Row>(); string name, arg;
            if (!Split(text, out name, out arg)) return r;
            if (text.IndexOf(' ') < 0)
            {
                foreach (Command c in all) if (c.Starts(name)) { Row w = new Row(); w.Cmd = c; r.Add(w); }
                if (name.Length > 1) foreach (Command c in all) if (!c.Starts(name) && Has(c.Name, name)) { Row w = new Row(); w.Cmd = c; r.Add(w); }
                return r;
            }
            Command cmd = Find(all, name); if (cmd == null || cmd.Options == null) return r;
            foreach (Choice o in cmd.Options()) if (Has(o.Find, arg)) { Row w = new Row(); w.Cmd = cmd; w.Pick = o; r.Add(w); }
            return r;
        }

        /// <summary>The option meant by a typed argument: exact match, or the only one that contains it.</summary>
        public static Choice Pick(Command c, string arg)
        {
            Choice only = null; int n = 0;
            foreach (Choice o in c.Options())
            {
                if (string.Equals(o.Id, arg, StringComparison.OrdinalIgnoreCase) || string.Equals(o.Label, arg, StringComparison.OrdinalIgnoreCase)) return o;
                if (Has(o.Find, arg)) { only = o; n++; }
            }
            return n == 1 ? only : null;
        }
    }

    sealed class ModelInfo { public string Value, Label, Desc; public bool Old; public readonly List<string> Efforts = new List<string>(); }

    /// <summary>What the installed Claude CLI reports about itself.</summary>
    sealed class CliInfo
    {
        public readonly List<Command> Cmds = new List<Command>(); public readonly List<ModelInfo> Models = new List<ModelInfo>(); public readonly List<string> Styles = new List<string>();
        public string Account, Plan, Version; public DateTime At = DateTime.UtcNow;

        // only change how the terminal itself looks, or are internal: useless from here
        static readonly string[] Skip = { "color", "focus", "heapdump", "workflow-launch-exec" };

        public static CliInfo From(object r)
        {
            CliInfo i = new CliInfo();
            i.Account = Json.S(r, "account", "email"); i.Plan = Json.S(r, "account", "subscriptionType"); i.Version = Json.S(r, "claude_code_version");
            foreach (object o in Json.L(r, "commands"))
            {
                Command c = new Command(); c.Name = Json.S(o, "name"); c.Hint = Flat(Json.S(o, "argumentHint")); c.Desc = Flat(Json.S(o, "description"));
                if (string.IsNullOrEmpty(c.Name) || c.Name[0] == '_' || c.Name.IndexOf(' ') >= 0 || Session.Safe(c.Name) != c.Name || Array.IndexOf(Skip, c.Name) >= 0) continue;
                if (c.Desc.StartsWith("(removed)") || c.Desc.StartsWith("Renamed to")) continue;
                i.Cmds.Add(c);
            }
            foreach (object o in Json.L(r, "available_output_styles")) if (o is string) i.Styles.Add((string)o);
            foreach (object o in Json.L(r, "models"))
            {
                ModelInfo m = new ModelInfo(); m.Value = Json.S(o, "value"); if (string.IsNullOrEmpty(m.Value)) continue;
                m.Label = Flat(Json.S(o, "displayName") ?? m.Value); m.Desc = Flat(Json.S(o, "description")); m.Old = Json.B(o, "overflow", false);
                foreach (object e in Json.L(o, "supportedEffortLevels")) if (e is string) m.Efforts.Add((string)e);
                i.Models.Add(m);
            }
            return i;
        }
        static string Flat(string s) { return Session.Safe(s ?? "").Replace('\r', ' ').Replace('\n', ' ').Trim(); }

        public ModelInfo Model(string v) { if (v == "") v = "default"; foreach (ModelInfo m in Models) if (m.Value == v) return m; return null; }
    }

    /// <summary>Asks the CLI for its commands and models. No prompt is sent, so this uses no quota. Call Get/Load from the UI thread only.</summary>
    static class Catalog
    {
        static readonly Dictionary<string, CliInfo> cache = new Dictionary<string, CliInfo>(); static readonly Dictionary<string, bool> busy = new Dictionary<string, bool>(); static readonly Dictionary<string, DateTime> failed = new Dictionary<string, DateTime>();
        static string Key(CatCfg c) { return (c.Mode == "chat" ? "c|" : "t|") + c.Folder; }

        public static CliInfo Get(CatCfg c) { CliInfo i; return c.Ai == "claude" && cache.TryGetValue(Key(c), out i) ? i : null; }
        public static void Put(CatCfg c, CliInfo i) { cache[Key(c)] = i; }
        public static bool Loading(CatCfg c) { return c.Ai == "claude" && busy.ContainsKey(Key(c)); }

        /// <summary>Fetches in the background when there is nothing yet or it is older than five minutes.</summary>
        public static void Load(CatCfg cfg, SynchronizationContext ui, Action done)
        {
            CliInfo have = Get(cfg); string key = Key(cfg);
            if (cfg.Ai != "claude" || busy.ContainsKey(key) || (have != null && (DateTime.UtcNow - have.At).TotalMinutes < 5)) return;
            DateTime bad; if (failed.TryGetValue(key, out bad) && (DateTime.UtcNow - bad).TotalSeconds < 60) return; // no retry loop when the CLI is broken
            busy[key] = true; CatCfg c = cfg.Copy();
            Thread th = new Thread(delegate()
            {
                CliInfo i = null;
                try { i = Fetch(c); } catch (Exception e) { App.Log(e); }
                ui.Post(delegate { busy.Remove(key); if (i != null) cache[key] = i; else failed[key] = DateTime.UtcNow; done(); }, null);
            }, 512 * 1024);
            th.IsBackground = true; th.Start();
        }

        public static CliInfo Fetch(CatCfg c)
        {
            if (Cli.Find(c.Ai) == null || !Directory.Exists(c.Folder)) return null;
            CliInfo i = null;
            Peek.Talk(c, null, new object[] { Peek.Ask("initialize") }, false, delegate(object o, Action<object> send)
            {
                if (Json.S(o, "type") == "control_response" && Json.S(o, "response", "subtype") == "success") i = CliInfo.From(Json.Get(o, "response", "response"));
                return i != null;
            });
            return i;
        }
    }
}
