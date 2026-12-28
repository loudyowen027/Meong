using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace Meong
{
    /// <summary>A real Windows console inside a panel, running the CLI's own full-screen interface.</summary>
    sealed class Term : Panel
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct STARTUP { public int cb; public string r, desktop, title; public int x, y, w, h, cx, cy, fill, flags; public short show, r2; public IntPtr r3, i, o, e; }
        [StructLayout(LayoutKind.Sequential)] struct PROCINFO { public IntPtr P, T; public int Pid, Tid; }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool CreateProcess(string app, StringBuilder cmd, IntPtr a, IntPtr b, bool inherit, uint f, string env, string dir, ref STARTUP si, out PROCINFO pi);
        [DllImport("kernel32.dll")] static extern uint ResumeThread(IntPtr t);
        [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr h, uint ms);
        [DllImport("kernel32.dll")] static extern bool TerminateProcess(IntPtr h, uint c);
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint acc, bool inherit, uint pid);
        [DllImport("kernel32.dll")] static extern bool IsProcessInJob(IntPtr p, IntPtr j, out bool r);
        [DllImport("user32.dll")] static extern IntPtr SetParent(IntPtr c, IntPtr p);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
        [DllImport("user32.dll")] static extern IntPtr SetFocus(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);

        IntPtr job, proc, win; bool wantFocus;
        readonly Timer poll = new Timer();
        /// <summary>The CLI ended by itself, for example with /exit.</summary>
        public Action Exited;
        /// <summary>Called a few times per second while the CLI runs.</summary>
        public Action Beat;
        public bool Running { get { return proc != IntPtr.Zero; } }
        public IntPtr Console { get { return win; } }

        public Term() { poll.Tick += delegate { Poll(); }; TabStop = false; }

        /// <summary>What the CLI wrote in its title bar. Claude Code shows a moving braille dot there while it works.</summary>
        public string Title { get { if (win == IntPtr.Zero) return ""; StringBuilder b = new StringBuilder(300); GetWindowText(win, b, 300); return b.ToString(); } }
        public bool Working { get { string t = Title; return t.Length > 0 && t[0] > '\u2800' && t[0] <= '\u28FF'; } }

        public void Start(string exe, List<string> args, string folder)
        {
            End();
            List<string> all = new List<string>(); all.Add(exe); all.AddRange(args);
            ProcessStartInfo clean = new ProcessStartInfo(); Cli.CleanEnv(clean);
            StringBuilder env = new StringBuilder(); foreach (DictionaryEntry e in clean.EnvironmentVariables) env.Append(e.Key).Append('=').Append(e.Value).Append('\0');
            env.Append('\0');
            // conhost is started by name, otherwise Windows may open the user's default terminal app instead
            string host = Path.Combine(Environment.SystemDirectory, "conhost.exe");
            STARTUP si = new STARTUP(); si.cb = Marshal.SizeOf(typeof(STARTUP)); si.flags = 1; si.show = 0; // hidden until it sits in our window
            PROCINFO pi; job = Native.NewKillJob();
            if (!CreateProcess(host, new StringBuilder(Cli.Quote(new string[] { host, "--" }) + " " + Cli.Quote(all)), IntPtr.Zero, IntPtr.Zero, false, 0x404, env.ToString(), folder, ref si, out pi))
            { int c = Marshal.GetLastWin32Error(); End(); throw new Win32Exception(c); }
            proc = pi.P;
            if (!Native.AssignProcessToJobObject(job, pi.P)) { TerminateProcess(pi.P, 1); Native.CloseHandle(pi.T); End(); throw new InvalidOperationException(L.T("the CLI process couldn't be secured", "proses CLI nggak bisa diamankan")); }
            ResumeThread(pi.T); Native.CloseHandle(pi.T);
            poll.Interval = 30; poll.Start();
        }

        /// <summary>Closes the CLI and everything it started.</summary>
        public void End()
        {
            poll.Stop(); win = IntPtr.Zero;
            if (job != IntPtr.Zero) { Native.TerminateJobObject(job, 1); Native.CloseHandle(job); job = IntPtr.Zero; }
            if (proc != IntPtr.Zero) { Native.CloseHandle(proc); proc = IntPtr.Zero; }
        }

        void Poll()
        {
            if (proc != IntPtr.Zero && WaitForSingleObject(proc, 0) == 0) { End(); if (Exited != null) Exited(); return; }
            if (win == IntPtr.Zero) Adopt();
            if (Beat != null) Beat();
        }

        bool Ours(IntPtr h)
        {
            if (Desk.ClassOf(h) != "ConsoleWindowClass") return false;
            uint pid; Native.GetWindowThreadProcessId(h, out pid); IntPtr p = OpenProcess(0x1000, false, pid); if (p == IntPtr.Zero) return false;
            bool r; bool ok = IsProcessInJob(p, job, out r) && r; Native.CloseHandle(p); return ok;
        }

        void Adopt()
        {
            IntPtr f = IntPtr.Zero;
            Native.EnumWindows(delegate(IntPtr h, IntPtr l) { if (!Ours(h)) return true; f = h; return false; }, IntPtr.Zero);
            if (f == IntPtr.Zero) return;
            win = f; poll.Interval = 250;
            int s = Native.GetWindowLong(f, -16);
            SetWindowLong(f, -16, (s & ~unchecked((int)0x80CF0000)) | 0x40000000); // no frame, child window
            SetWindowLong(f, -20, Native.GetWindowLong(f, -20) & ~0x40301);
            SetParent(f, Handle); Fit();
            if (wantFocus) FocusConsole();
        }

        void Fit() { if (win != IntPtr.Zero) Native.SetWindowPos(win, IntPtr.Zero, 0, 0, ClientSize.Width, ClientSize.Height, 0x74); }
        protected override void OnResize(EventArgs e) { base.OnResize(e); Fit(); }
        public void FocusConsole() { wantFocus = true; if (win != IntPtr.Zero) SetFocus(win); }
        protected override void Dispose(bool d) { End(); if (d) poll.Dispose(); base.Dispose(d); }
    }
}
