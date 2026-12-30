using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Meong
{
    /// <summary>Looks for a newer release on GitHub and puts it in place of this exe. Only when the user clicks: Meong never asks GitHub by itself. UI thread only, except Look and Load.</summary>
    static class Updater
    {
        public enum Is { Idle, Checking, Latest, Found, Loading, Ready, Failed }
        /// <summary>A release: its version, where its Meong.exe is, and the SHA-256 GitHub gives for that file.</summary>
        public sealed class Release { public Version Ver; public string Url, Sum; }

        const string Api = "https://api.github.com/repos/loudyowen027/Meong/releases/latest", Files = "https://github.com/loudyowen027/Meong/releases/download/";
        const int Most = 50 * 1024 * 1024;
        public static Is State; public static Release New; public static string Error = ""; static volatile int pct;
        // the tests put their own values here
        public static Version Mine = new Version(Ver.Now); public static string Exe = Application.ExecutablePath; public static Func<string, byte[]> Source = Fetch;
        static string Fresh { get { return Exe + ".new"; } }
        static string Old { get { return Exe + ".old"; } }

        public static string Title { get { return State == Is.Found || State == Is.Loading || State == Is.Ready ? "Update Meong" : L.T("Check for updates", "Cek update"); } }
        public static string Value { get { return State == Is.Checking ? "…" : State == Is.Loading ? pct + "%" : State == Is.Found || State == Is.Ready ? New.Ver.ToString() : ""; } }
        public static string Tell
        {
            get
            {
                switch (State)
                {
                    case Is.Checking: return L.T("Asking GitHub…", "Lagi nanya GitHub…");
                    case Is.Latest: return L.T("You have the latest version", "Udah versi paling baru");
                    case Is.Found: return L.T("Click to download it and restart Meong", "Klik buat download, terus Meong restart");
                    case Is.Loading: return L.T("Downloading, then Meong restarts", "Lagi download, habis itu Meong restart");
                    case Is.Ready: return L.T("Downloaded. Click to restart Meong", "Udah ke-download. Klik buat restart");
                    case Is.Failed: return Error;
                    default: return L.T("Looks for a newer version on GitHub", "Cari versi yang lebih baru di GitHub");
                }
            }
        }

        /// <summary>What a click on the row does: check, download, or restart. ready runs on the UI thread once the new version can be put in place.</summary>
        public static void Click(SynchronizationContext ui, Action ready)
        {
            if (State == Is.Checking || State == Is.Loading) return;
            if (State == Is.Ready) { ready(); return; }
            if (State == Is.Found) { State = Is.Loading; pct = 0; Work(ui, delegate { Load(New); return delegate { State = Is.Ready; ready(); }; }); return; }
            State = Is.Checking; Work(ui, delegate { Release r = Look(); return delegate { New = r; State = r.Ver > Mine ? Is.Found : Is.Latest; }; });
        }

        static void Work(SynchronizationContext ui, Func<Action> job)
        {
            Thread t = new Thread(delegate()
            {
                Action done;
                try { done = job(); }
                catch (Exception e)
                {
                    App.Log(e); string why = e is WebException ? L.T("Can't reach GitHub. Click to try again", "GitHub nggak kebuka. Klik buat coba lagi")
                        : e is UnauthorizedAccessException || e is IOException ? L.T("Can't write in Meong's folder. Try again", "Nggak bisa nulis di folder Meong. Coba lagi")
                        : L.T("The release on GitHub is not usable", "Rilis di GitHub nggak bisa dipakai");
                    done = delegate { Error = why; State = Is.Failed; };
                }
                ui.Post(delegate { done(); }, null);
            }, 512 * 1024);
            t.IsBackground = true; t.Start();
        }

        static Release Look()
        {
            object o = Json.Parse(Encoding.UTF8.GetString(Source(Api))); Release r = new Release(); Version v;
            if (!Version.TryParse((Json.S(o, "tag_name") ?? "").TrimStart('v'), out v)) throw new FormatException("no version in the release"); r.Ver = v;
            foreach (object a in Json.L(o, "assets")) if (Json.S(a, "name") == "Meong.exe") { r.Url = Json.S(a, "browser_download_url"); r.Sum = Json.S(a, "digest"); }
            if (r.Ver <= Mine) return r;
            if (r.Url == null || !r.Url.StartsWith(Files, StringComparison.Ordinal) || r.Sum == null || !r.Sum.StartsWith("sha256:", StringComparison.Ordinal)) throw new FormatException("no Meong.exe with a SHA-256 in the release");
            return r;
        }

        /// <summary>Downloads next to the exe. Only a file with the right checksum and version is ever written there.</summary>
        static void Load(Release r)
        {
            byte[] b = Source(r.Url); string sum;
            using (SHA256 h = SHA256.Create()) sum = BitConverter.ToString(h.ComputeHash(b)).Replace("-", "");
            if (!string.Equals("sha256:" + sum, r.Sum, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("checksum of the download is wrong");
            File.WriteAllBytes(Fresh, b);
            string has = FileVersionInfo.GetVersionInfo(Fresh).FileVersion; Version v; // a wrong file in the release would update forever
            if (!Version.TryParse(has, out v) || new Version(v.Major, v.Minor, Math.Max(0, v.Build)) != r.Ver) { File.Delete(Fresh); throw new InvalidDataException("the download is version " + has); }
        }

        /// <summary>Puts the downloaded version in place. A running exe can't be overwritten, but it can be renamed. Null when it worked.</summary>
        public static string Swap()
        {
            try
            {
                if (File.Exists(Old)) File.Delete(Old);
                File.Move(Exe, Old);
                try { File.Move(Fresh, Exe); } catch (Exception) { File.Move(Old, Exe); throw; }
            }
            catch (Exception e) { App.Log(e); State = Is.Failed; return Error = L.T("Couldn't replace Meong.exe. Click to try again", "Meong.exe gagal diganti. Klik buat coba lagi"); }
            try // the version in Windows Settings > Apps, only for the copy that was installed
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\Meong", true))
                    if (k != null && string.Equals(k.GetValue("InstallLocation") as string, Path.GetDirectoryName(Exe), StringComparison.OrdinalIgnoreCase)) k.SetValue("DisplayVersion", New.Ver.ToString());
            }
            catch (Exception e) { App.Log(e); }
            return null;
        }

        /// <summary>After an update: removes the version from before, as soon as it has closed.</summary>
        public static void Clean()
        {
            if (!File.Exists(Old)) return;
            Thread t = new Thread(delegate() { for (int i = 0; i < 20; i++) try { File.Delete(Old); return; } catch (Exception) { Thread.Sleep(500); } }, 256 * 1024);
            t.IsBackground = true; t.Start();
        }

        static byte[] Fetch(string url)
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; // TLS 1.2, not always on by default
            HttpWebRequest q = (HttpWebRequest)WebRequest.Create(url); q.UserAgent = "Meong"; q.Timeout = 20000; q.ReadWriteTimeout = 30000; // GitHub refuses requests without a User-Agent
            using (WebResponse a = q.GetResponse()) using (Stream s = a.GetResponseStream()) using (MemoryStream m = new MemoryStream())
            {
                byte[] b = new byte[65536]; int n;
                try { while ((n = s.Read(b, 0, b.Length)) > 0) { m.Write(b, 0, n); if (m.Length > Most) throw new InvalidDataException("too big"); if (a.ContentLength > 0) pct = (int)(m.Length * 100 / a.ContentLength); } }
                catch (IOException e) { throw new WebException("connection lost", e); }
                return m.ToArray();
            }
        }
    }
}
