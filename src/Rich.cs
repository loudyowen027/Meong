using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace Meong
{
    /// <summary>The fonts of the conversation, all derived from the one size the user picks.</summary>
    sealed class Fonts
    {
        public readonly int Pt; public readonly Font Text, Bold, Italic, Small, Gap, H1, H2, H3, Mono;
        public Fonts(int pt)
        {
            Pt = pt; int[] h = Halves(pt);
            Text = Make(h[0], FontStyle.Regular); Bold = Make(h[0], FontStyle.Bold); Italic = Make(h[0], FontStyle.Italic); Small = Make(h[1], FontStyle.Regular); Gap = Make(h[2], FontStyle.Regular);
            H1 = Make(h[3], FontStyle.Bold); H2 = Make(h[4], FontStyle.Bold); H3 = Make(h[5], FontStyle.Bold); Mono = new Font("Consolas", h[6] / 2f);
        }
        static Font Make(int half, FontStyle s) { return new Font("Segoe UI", half / 2f, s); }
        /// <summary>Sizes in half points, as RTF counts them. All different, so that written text can be moved to another size.</summary>
        static int[] Halves(int pt) { return new int[] { 2 * pt, 2 * pt - 3, (int)Math.Round(1.2 * pt), 2 * pt + 7, 2 * pt + 4, 2 * pt + 2, 2 * pt - 1 }; }

        static readonly Regex Size = new Regex(@"(?<=(?<!\\)(?:\\\\)*)\\fs(\d+)"), Start = new Regex(@"\\uc1\b");
        /// <summary>Moves already written text to another size.</summary>
        public static string Resize(string rtf, int from, int to)
        {
            int[] a = Halves(from), b = Halves(to);
            string s = Size.Replace(rtf, delegate(Match m) { int i = Array.IndexOf(a, int.Parse(m.Groups[1].Value)); return i < 0 ? m.Value : "\\fs" + b[i]; });
            int d = Array.IndexOf(a, 24); return d < 0 ? s : Start.Replace(s, "\\uc1\\fs" + b[d], 1); // 12 points is the default of RTF and may be left out at the start
        }
    }

    /// <summary>A piece of a line. Kind: t = text, b = bold, i = italic, c = code.</summary>
    struct Run
    {
        public char Kind; public string Text;
        Run(char k, string s) { Kind = k; Text = s; }
        static readonly Regex Marks = new Regex(@"(\*\*[^\n]+?\*\*|`[^`\n]+`|\[[^\]\n]+\]\(https?://[^\s)]+\)|(?<![\w*])\*[^*\s](?:[^*\n]*[^*\s])?\*(?![\w*]))");
        public static List<Run> Of(string line)
        {
            List<Run> l = new List<Run>();
            foreach (string p in Marks.Split(line))
            {
                if (p.Length == 0) continue; int n = p.Length;
                if (n > 4 && p.StartsWith("**") && p.EndsWith("**")) l.Add(new Run('b', p.Substring(2, n - 4).Replace("`", "")));
                else if (n > 2 && p[0] == '`' && p[n - 1] == '`') l.Add(new Run('c', p.Substring(1, n - 2)));
                else if (n > 2 && p[0] == '*' && p[n - 1] == '*' && p[1] != '*') l.Add(new Run('i', p.Substring(1, n - 2)));
                else if (p[0] == '[' && p[n - 1] == ')' && p.Contains("](http")) { int k = p.IndexOf("](http"); string t = p.Substring(1, k - 1), u = p.Substring(k + 2, n - k - 3); l.Add(new Run('t', t == u ? u : t + " (" + u + ")")); }
                else l.Add(new Run('t', p));
            }
            return l;
        }
        public static string Plain(string line) { StringBuilder b = new StringBuilder(); foreach (Run r in Of(line)) b.Append(r.Text); return b.ToString(); }
    }

    /// <summary>A table in an answer, drawn as a real one with lines and columns that fit the chat.</summary>
    sealed class Grid
    {
        readonly List<string[]> rows = new List<string[]>(); char[] align;
        static readonly Regex Rule = new Regex(@"^\s*\|?\s*:?-+:?\s*(\|\s*:?-+:?\s*)*\|?\s*$"), Pipe = new Regex(@"(?<!\\)\|"), Break = new Regex(@"<br\s*/?>", RegexOptions.IgnoreCase);
        const int Most = 60; // Windows stops at 63 cells in a row

        static string[] Cells(string l)
        {
            l = l.Trim(); if (l.StartsWith("|")) l = l.Substring(1); if (l.EndsWith("|") && !l.EndsWith("\\|")) l = l.Substring(0, l.Length - 1);
            string[] c = Pipe.Split(l); for (int i = 0; i < c.Length; i++) c[i] = c[i].Trim().Replace("\\|", "|"); return c;
        }
        /// <summary>The table that starts at line i, or null. Afterwards i is its last line.</summary>
        public static Grid Read(string[] l, ref int i)
        {
            if (i + 1 >= l.Length || l[i].IndexOf('|') < 0 || l[i + 1].IndexOf('|') < 0 || !Rule.IsMatch(l[i + 1])) return null;
            string[] head = Cells(l[i]), marks = Cells(l[i + 1]); int n = head.Length; if (n != marks.Length || n > Most) return null;
            Grid g = new Grid(); g.rows.Add(head); g.align = new char[n];
            for (int c = 0; c < n; c++) g.align[c] = !marks[c].EndsWith(":") ? 'l' : marks[c].StartsWith(":") ? 'c' : 'r';
            for (i += 2; i < l.Length && l[i].IndexOf('|') >= 0; i++) { string[] r = Cells(l[i]), full = new string[n]; for (int c = 0; c < n; c++) full[c] = c < r.Length ? r[c] : ""; g.rows.Add(full); }
            i--; return g;
        }

        static int Wide(string s, Font f) { return TextRenderer.MeasureText(s, f, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width; }
        static Font Pick(char kind, bool head, Fonts f) { return kind == 'c' ? f.Mono : head || kind == 'b' ? f.Bold : kind == 'i' ? f.Italic : f.Text; }

        /// <summary>Every column gets at least its longest word when that is possible; what is left goes to the columns with the most text.</summary>
        int[] Columns(Fonts f, int width, int pad)
        {
            int n = align.Length; int[] want = new int[n], least = new int[n]; long all = 0, low = 0;
            for (int c = 0; c < n; c++)
            {
                for (int r = 0; r < rows.Count; r++)
                    foreach (string line in Break.Split(rows[r][c]))
                    {
                        int w = 0; foreach (Run x in Run.Of(line)) { Font k = Pick(x.Kind, r == 0, f); w += Wide(x.Text, k); foreach (string word in x.Text.Split(' ')) if (word.Length > 0) least[c] = Math.Max(least[c], Wide(word, k)); }
                        want[c] = Math.Max(want[c], w);
                    }
                want[c] += 2 * pad + App.S(6); least[c] = Math.Min(want[c], Math.Min(least[c] + 2 * pad + App.S(6), width / n)); all += want[c]; low += least[c];
            }
            if (all <= width) return want;
            for (int c = 0; c < n; c++) want[c] = least[c] + (int)((width - low) * (want[c] - least[c]) / Math.Max(1, all - low));
            return want;
        }

        static string Col(Color c) { return "\\red" + c.R + "\\green" + c.G + "\\blue" + c.B + ";"; }
        static void Escape(StringBuilder b, string s) { foreach (char c in s) if (c == '\\' || c == '{' || c == '}') b.Append('\\').Append(c); else if (c < ' ') b.Append(' '); else if (c > 126) b.Append("\\u").Append((int)(short)c).Append('?'); else b.Append(c); }

        /// <summary>The table as RTF, at most this many pixels wide.</summary>
        public string Rtf(Fonts f, Theme t, int width)
        {
            double tw = 15 / App.Dpi; int pad = App.S(8); int[] cols = Columns(f, width, pad); string text = "\\f0\\fs" + (int)Math.Round(f.Text.SizeInPoints * 2) + " ", mono = "\\f1\\fs" + (int)Math.Round(f.Mono.SizeInPoints * 2);
            StringBuilder b = new StringBuilder("{\\rtf1\\ansi\\uc1\\deff0{\\fonttbl{\\f0 Segoe UI;}{\\f1 Consolas;}}{\\colortbl ;" + Col(t.Text) + Col(t.Border) + Col(t.Code) + "}");
            for (int r = 0; r < rows.Count; r++)
            {
                b.Append("\\trowd\\trgaph" + (int)(pad * tw) + "\\trleft" + (int)(pad * tw)); double x = pad;
                foreach (int w in cols)
                {
                    x += w; b.Append("\\clvertalc"); foreach (char side in "tlbr") b.Append("\\clbrdr" + side + "\\brdrs\\brdrw15\\brdrcf2");
                    b.Append((r == 0 ? "\\clcbpat3" : "") + "\\cellx" + (int)(x * tw));
                }
                for (int c = 0; c < cols.Length; c++)
                {
                    b.Append("\\pard\\intbl\\sb60\\sa60\\q" + align[c] + "\\cf1" + text); string[] lines = Break.Split(rows[r][c]);
                    for (int i = 0; i < lines.Length; i++)
                    {
                        if (i > 0) b.Append("\\line ");
                        foreach (Run q in Run.Of(lines[i]))
                        {
                            bool bold = r == 0 || q.Kind == 'b'; b.Append(bold ? "\\b" : "\\b0").Append(q.Kind == 'i' ? "\\i" : "\\i0").Append(q.Kind == 'c' ? mono + (r == 0 ? " " : "\\highlight3 ") : text);
                            Escape(b, q.Text); if (q.Kind == 'c') b.Append("\\highlight0").Append(text);
                        }
                    }
                    b.Append("\\b0\\i0\\cell");
                }
                b.Append("\\row");
            }
            return b.Append("\\pard}").ToString();
        }
    }
}
