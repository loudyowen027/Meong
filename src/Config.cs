using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Meong
{
    sealed class CatCfg
    {
        public string Name = "Oren", Color = "oren", Ai = "claude", Mode = "ask", Folder = Config.DefaultFolder, Model = "", Effort = "";
        public string Id = "";                               // permanent, ties the cat to its memory
        public bool Stay;                                    // does not walk around by itself
        public int ChatW, ChatH;                             // size of the chat without display scaling, 0 = default
        public bool Pin; public int PinX, PinY;              // chat stays on screen at this spot, also while other apps are used
        public string Soul;                                  // what the AI is told about this cat; set per message, never saved here
        public bool Saver;                                   // token saver, decided when a chat starts; set per message, never saved here
        public CatCfg Copy() { return (CatCfg)MemberwiseClone(); }
    }

    sealed class CustomCli
    {
        public string Name, Exe;
        public List<string> Args = new List<string>();
    }

    sealed class Config
    {
        public static readonly string Home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        public static readonly string Dir = Environment.GetEnvironmentVariable("MEONG_DIR") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Meong");
        public static readonly string DefaultFolder = Path.Combine(Home, "Meong", "workspace");
        public static string FilePath { get { return Path.Combine(Dir, "config.json"); } }

        public List<CatCfg> Cats = new List<CatCfg>();
        public List<CustomCli> Custom = new List<CustomCli>();
        public int Scale = 3;
        public bool HideFullscreen = true, HideCats, Saver = true; // Saver: new chats use fewer tokens
        public int StripW;                                   // width of the strip with the cats beside a big chat, without display scaling, 0 = default
        public const int MinScale = 1, MaxScale = 12;
        public const int MinOpacity = 30, DefaultClear = 40; // lower than 30% and the chat can't be found again
        public int Opacity = 100, ChatColor = -1, ImageClear = DefaultClear; // percent; 0xRRGGBB or -1 = follow Windows; percent
        public string ChatImage = "";                       // file name inside Dir, empty = none
        public static readonly string[] Efforts = { "low", "medium", "high", "xhigh", "max" };

        public static Config Load()
        {
            Config c = new Config();
            try { if (File.Exists(FilePath)) c.Read(Json.Parse(File.ReadAllText(FilePath, Encoding.UTF8))); }
            catch (Exception)
            {
                c = new Config();
                try { File.Copy(FilePath, FilePath + ".rusak", true); } catch (Exception) { }
            }
            Lives.Attach(c); if (c.Cats.Count == 0) c.Cats.Add(new CatCfg());
            return c;
        }

        static int Int(object r, string key, int min, int max, int def) { JNum v = Json.Get(r, key) as JNum; int n; return v != null && int.TryParse(v.Raw, out n) && n >= min && n <= max ? n : def; }

        void Read(object r)
        {
            string lang = Json.S(r, "language"); if (lang == "en" || lang == "id") L.En = lang == "en";
            HideFullscreen = Json.B(r, "hideFullscreen", true); HideCats = Json.B(r, "hideCats", false); Saver = Json.B(r, "tokenSaver", true);
            Scale = Int(r, "scale", MinScale, MaxScale, Scale); StripW = Int(r, "stripW", 0, 10000, 0); Opacity = Int(r, "chatOpacity", MinOpacity, 100, Opacity); ChatColor = Int(r, "chatColor", -1, 0xFFFFFF, ChatColor); ImageClear = Int(r, "chatImageClear", 10, 100, ImageClear);
            string im = Json.S(r, "chatImage") ?? ""; if (System.Text.RegularExpressions.Regex.IsMatch(im, "^latar-[0-9a-f]{32}\\.png$")) ChatImage = im; // only files Meong made itself: this one gets deleted
            foreach (object o in Json.L(r, "customCli"))
            {
                CustomCli x = new CustomCli(); x.Name = Json.S(o, "name"); x.Exe = Json.S(o, "exe");
                foreach (object a in Json.L(o, "args")) if (a is string) x.Args.Add((string)a);
                if (!string.IsNullOrEmpty(x.Name) && !string.IsNullOrEmpty(x.Exe)) Custom.Add(x);
            }
            foreach (object o in Json.L(r, "cats"))
            {
                if (Cats.Count < 50) Cats.Add(ReadCat(o)); // too many: Lives.Attach lets some go home
            }
        }

        public static CatCfg ReadCat(object o)
        {
                CatCfg k = new CatCfg(); k.Id = Json.S(o, "id") ?? ""; k.Pin = Json.B(o, "pin", false); k.PinX = Int(o, "pinX", -100000, 100000, 0); k.PinY = Int(o, "pinY", -100000, 100000, 0); k.ChatW = Int(o, "chatW", 0, 10000, 0); k.ChatH = Int(o, "chatH", 0, 10000, 0);
                k.Name = Json.S(o, "name") ?? k.Name; k.Color = Json.S(o, "color") ?? k.Color; k.Ai = Json.S(o, "ai") ?? k.Ai;
                k.Folder = Json.S(o, "folder") ?? k.Folder; k.Model = Json.S(o, "model") ?? ""; k.Stay = Json.B(o, "stay", false);
                string ef = Json.S(o, "effort") ?? ""; k.Effort = Array.IndexOf(Efforts, ef) >= 0 ? ef : "";
                string m = Json.S(o, "mode"); k.Mode = m == "chat" || m == "edit" ? m : "ask"; // unknown value falls back to asking
                return k;
        }

        public void Save()
        {
            List<object> cats = new List<object>(), cust = new List<object>();
            foreach (CatCfg k in Cats) cats.Add(Json.Obj("id", k.Id, "name", k.Name, "color", k.Color, "ai", k.Ai, "mode", k.Mode, "folder", k.Folder, "model", k.Model, "effort", k.Effort, "stay", k.Stay, "pin", k.Pin, "pinX", k.PinX, "pinY", k.PinY, "chatW", k.ChatW, "chatH", k.ChatH));
            foreach (CustomCli x in Custom) cust.Add(Json.Obj("name", x.Name, "exe", x.Exe, "args", x.Args));
            string s = Json.Write(Json.Obj("language", L.En ? "en" : "id", "scale", Scale, "stripW", StripW, "hideFullscreen", HideFullscreen, "hideCats", HideCats, "tokenSaver", Saver, "chatOpacity", Opacity, "chatColor", ChatColor, "chatImage", ChatImage, "chatImageClear", ImageClear, "cats", cats, "customCli", cust));
            try
            {
                Directory.CreateDirectory(Dir);
                string tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, s, new UTF8Encoding(false));
                if (File.Exists(FilePath)) File.Replace(tmp, FilePath, null); else File.Move(tmp, FilePath);
            }
            catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }
}
