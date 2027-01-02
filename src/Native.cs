using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace Meong
{
    static class Native
    {
        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; public Rectangle ToRect() { return Rectangle.FromLTRB(L, T, R, B); } }
        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; public POINT(int x, int y) { X = x; Y = y; } }
        [StructLayout(LayoutKind.Sequential)] public struct SIZE { public int W, H; public SIZE(int w, int h) { W = w; H = h; } }
        [StructLayout(LayoutKind.Sequential, Pack = 1)] public struct BLEND { public byte Op, Flags, Alpha, Format; }
        [StructLayout(LayoutKind.Sequential)]
        public struct BITMAPINFO { public int Size, Width, Height; public short Planes, BitCount; public int Compression, SizeImage, XPels, YPels, ClrUsed, ClrImportant, Colors; }

        [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
        [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr o);
        [DllImport("gdi32.dll")] public static extern IntPtr CreateDIBSection(IntPtr dc, ref BITMAPINFO bi, uint usage, out IntPtr bits, IntPtr sec, uint off);
        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dst, ref POINT pos, ref SIZE size, IntPtr src, ref POINT srcPos, int key, ref BLEND b, int flags);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint flags);

        public delegate bool EnumProc(IntPtr h, IntPtr l);
        [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc p, IntPtr l);
        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr h);
        [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h, uint which); // 2 = the next one behind it
        [StructLayout(LayoutKind.Sequential)] public struct PLACEMENT { public int Size, Flags, Show; public POINT Min, Max; public RECT Normal; }
        [DllImport("user32.dll")] static extern bool GetWindowPlacement(IntPtr h, ref PLACEMENT p);
        /// <summary>Where a window is, or where it comes back when it is minimized: until then Windows keeps it far outside every screen.</summary>
        public static bool PlaceOf(IntPtr h, out RECT r)
        {
            if (!IsIconic(h)) return GetWindowRect(h, out r);
            PLACEMENT p = new PLACEMENT(); p.Size = Marshal.SizeOf(p); bool ok = GetWindowPlacement(h, ref p); r = p.Normal; return ok;
        }
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(POINT p);
        [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr h, uint f);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int RegisterWindowMessage(string s);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string cls, string title);
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] public static extern int SetWindowTheme(IntPtr h, string app, string ids);
        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int a, out RECT r, int n);
        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int n);
        [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int n);

        public delegate void WinEvent(IntPtr hook, uint ev, IntPtr h, int obj, int child, uint thread, uint time);
        [DllImport("user32.dll")] public static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, WinEvent cb, uint pid, uint tid, uint flags);
        [DllImport("user32.dll")] public static extern bool UnhookWinEvent(IntPtr h);

        // ---- job objects: whatever a CLI starts dies together with its turn or with this app
        [StructLayout(LayoutKind.Sequential)]
        struct JOBLIMIT
        {
            public long PerProcessTime, PerJobTime; public uint Flags; public UIntPtr MinWs, MaxWs; public uint ActiveProcs; public UIntPtr Affinity; public uint Priority, Sched;
            public ulong io1, io2, io3, io4, io5, io6; public UIntPtr m1, m2, m3, m4;
        }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateJobObject(IntPtr a, string n);
        [DllImport("kernel32.dll")] static extern bool SetInformationJobObject(IntPtr j, int c, ref JOBLIMIT i, int n);
        [DllImport("kernel32.dll")] public static extern bool AssignProcessToJobObject(IntPtr j, IntPtr p);
        [DllImport("kernel32.dll")] public static extern bool TerminateJobObject(IntPtr j, uint code);
        [DllImport("kernel32.dll")] public static extern bool CloseHandle(IntPtr h);
        public static IntPtr NewKillJob()
        {
            IntPtr j = CreateJobObject(IntPtr.Zero, null);
            JOBLIMIT l = new JOBLIMIT(); l.Flags = 0x2000; // KILL_ON_JOB_CLOSE
            if (j == IntPtr.Zero || !SetInformationJobObject(j, 9, ref l, Marshal.SizeOf(typeof(JOBLIMIT)))) throw new InvalidOperationException("job object gagal dibuat");
            return j;
        }
    }

    struct Plat { public IntPtr H; public Rectangle R; }

    /// <summary>Finds window tops a cat can stand on.</summary>
    static class Desk
    {
        static readonly uint me = (uint)Process.GetCurrentProcess().Id;

        public static bool IsOwn(IntPtr h) { uint pid; Native.GetWindowThreadProcessId(h, out pid); return pid == me; }
        public static string ClassOf(IntPtr h) { StringBuilder s = new StringBuilder(80); Native.GetClassName(h, s, 80); return s.ToString(); }

        /// <summary>True while the window is a normal, non-maximized window with headroom for the cat.</summary>
        public static bool TryTop(IntPtr h, int headroom, out Rectangle r)
        {
            r = Rectangle.Empty;
            if (!Native.IsWindow(h) || !Native.IsWindowVisible(h) || Native.IsIconic(h) || Native.IsZoomed(h)) return false;
            int cloaked; if (Native.DwmGetWindowAttribute(h, 14, out cloaked, 4) == 0 && cloaked != 0) return false;
            Native.RECT w; if (Native.DwmGetWindowAttribute(h, 9, out w, 16) != 0 && !Native.GetWindowRect(h, out w)) return false;
            r = w.ToRect();
            if (r.Width < 160 || r.Height < 80) return false;
            Rectangle wa = Screen.FromRectangle(r).WorkingArea;
            return r.Top - headroom >= wa.Top && r.Top < wa.Bottom - 20;
        }

        public static List<Plat> Tops(int headroom)
        {
            List<Plat> l = new List<Plat>();
            Native.EnumWindows(delegate(IntPtr h, IntPtr p)
            {
                if (!Native.IsWindowVisible(h)) return true;
                int ex = Native.GetWindowLong(h, -20);
                if ((ex & 0x80) != 0 || (ex & 0x20) != 0 || IsOwn(h)) return true; // tool windows, click-through overlays, ourselves
                Rectangle r; if (!TryTop(h, headroom, out r)) return true;
                string c = ClassOf(h);
                if (c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd") return true;
                Plat t = new Plat(); t.H = h; t.R = r; l.Add(t);
                return true;
            }, IntPtr.Zero);
            return l;
        }

        /// <summary>Is the window's top edge really visible at x, or is another window over it?</summary>
        public static bool Exposed(IntPtr h, int x, int top)
        {
            IntPtr w = Native.WindowFromPoint(new Native.POINT(x, top + 6));
            if (w == IntPtr.Zero) return false;
            w = Native.GetAncestor(w, 2);
            return w == h || IsOwn(w);
        }

        public static bool FullscreenOn(Screen s)
        {
            return Covers(Native.GetForegroundWindow(), s);
        }

        public static bool Covers(IntPtr f, Screen s)
        {
            if (f == IntPtr.Zero || IsOwn(f)) return false;
            Native.RECT r; if (!Native.GetWindowRect(f, out r) || !r.ToRect().Contains(s.Bounds)) return false;
            // a maximized normal window also overlaps the edges, but it still has a caption
            if (Native.IsZoomed(f) && (Native.GetWindowLong(f, -16) & 0xC00000) == 0xC00000) return false;
            string c = ClassOf(f);
            return c != "Progman" && c != "WorkerW" && c != "Shell_TrayWnd" && c != "XamlExplorerHostIslandWindow" && c != "PortableDesktopGlass" && c != "Windows.UI.Core.CoreWindow";
        }
    }
}
