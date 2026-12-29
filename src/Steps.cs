using System;
using System.Collections.Generic;

namespace Meong
{
    /// <summary>Sums up what the AI did in one line, like "Ran 3 commands, read 2 files".</summary>
    static class Steps
    {
        static readonly string[][] Kinds =
        {
            new string[] { "bash", "powershell", "command", "shell" },
            new string[] { "read", "glob", "grep", "ls", "list" },
            new string[] { "edit", "write", "multiedit", "notebookedit", "patch", "apply_patch" },
            new string[] { "websearch", "webfetch", "web search", "cari web" },
        };

        static int Kind(string s)
        {
            foreach (string f in new string[] { "Denied/failed: ", "Ditolak/gagal: " }) if (s.StartsWith(f)) s = s.Substring(f.Length);
            if (s.StartsWith("File ")) return 2; // Codex: "File changed: ..."
            int i = s.IndexOf(": "); string tool = (i < 0 ? s : s.Substring(0, i)).ToLowerInvariant();
            for (int k = 0; k < Kinds.Length; k++) if (Array.IndexOf(Kinds[k], tool) >= 0) return k;
            return Kinds.Length;
        }

        public static string Sum(List<string> steps)
        {
            int[] n = new int[Kinds.Length + 1]; foreach (string s in steps) if (!s.StartsWith(" ")) n[Kind(s)]++;
            List<string> l = new List<string>();
            if (n[0] > 0) l.Add(L.T("ran " + Many(n[0], "command"), "jalanin " + n[0] + " command"));
            if (n[1] > 0) l.Add(L.T("looked at files " + Times(n[1]), "lihat file " + n[1] + "x"));
            if (n[2] > 0) l.Add(L.T("changed files " + Times(n[2]), "ubah file " + n[2] + "x"));
            if (n[3] > 0) l.Add(L.T("looked on the web " + Times(n[3]), "cari di web " + n[3] + "x"));
            if (n[4] > 0) l.Add(L.T("used " + Many(n[4], "other tool"), "pakai " + n[4] + " alat lain"));
            string r = string.Join(", ", l.ToArray()); return r.Length == 0 ? L.T("Steps", "Langkah") : char.ToUpperInvariant(r[0]) + r.Substring(1);
        }
        static string Many(int n, string s) { return n + " " + s + (n == 1 ? "" : "s"); }
        static string Times(int n) { return n == 1 ? "once" : n + " times"; }
    }
}
