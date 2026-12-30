using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

// Per-user installer and uninstaller in one file. Needs no administrator rights.
// Switches: /uninstall /silent /deletedata, and "/root <folder>" to redirect everything for testing.
static class Setup
{
    [ComImport, Guid("00021401-0000-0000-C000-000000000046")] class ShellLink { }
    [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellLinkW
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder f, int n, IntPtr d, uint flags);
        void _1(); void _2(); void _3();
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string s);
        void _5(); void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string s);
        void _7(); void _8(); void _9(); void _10(); void _11(); void _12(); void _13();
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string s, int i);
        void _15(); void _16(); void SetPath([MarshalAs(UnmanagedType.LPWStr)] string s);
    }
    [DllImport("kernel32.dll")] static extern bool SetDefaultDllDirectories(uint f);

    static string dir, menu, desk, data, run, unins, root;
    static bool silent;
    static string App { get { return Path.Combine(dir, "Meong.exe"); } }
    static string Conf { get { return App + ".config"; } }
    static string Un { get { return Path.Combine(dir, "Uninstall.exe"); } }

    static void Places()
    {
        Func<Environment.SpecialFolder, string> f = Environment.GetFolderPath;
        if (root == null)
        {
            string local = f(Environment.SpecialFolder.LocalApplicationData);
            dir = Path.Combine(local, "Programs", "Meong"); data = Path.Combine(local, "Meong"); menu = f(Environment.SpecialFolder.Programs); desk = f(Environment.SpecialFolder.DesktopDirectory);
            run = @"Software\Microsoft\Windows\CurrentVersion\Run"; unins = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Meong";
        }
        else
        {
            dir = Path.Combine(root, "app"); data = Path.Combine(root, "data"); menu = Path.Combine(root, "menu"); desk = Path.Combine(root, "desktop");
            string k = @"Software\MeongSetupTest\" + Path.GetFileName(root); run = k + @"\Run"; unins = k + @"\Uninstall";
            Directory.CreateDirectory(menu); Directory.CreateDirectory(desk);
        }
    }

    static void Link(string folder)
    {
        IShellLinkW l = (IShellLinkW)new ShellLink(); l.SetPath(App); l.SetWorkingDirectory(dir); l.SetDescription("Meong"); l.SetIconLocation(App, 0);
        ((IPersistFile)l).Save(Path.Combine(folder, "Meong.lnk"), true); Marshal.ReleaseComObject(l);
    }
    // A shortcut with our name that points elsewhere is not ours: leave it alone.
    static void Unlink(string folder)
    {
        string f = Path.Combine(folder, "Meong.lnk"); if (!File.Exists(f)) return;
        IShellLinkW l = (IShellLinkW)new ShellLink(); ((IPersistFile)l).Load(f, 0); StringBuilder b = new StringBuilder(1024); l.GetPath(b, b.Capacity, IntPtr.Zero, 4); Marshal.ReleaseComObject(l);
        if (string.Equals(b.ToString(), App, StringComparison.OrdinalIgnoreCase)) File.Delete(f);
    }
    static void Reg(string key, string name, object v) { using (RegistryKey k = Registry.CurrentUser.CreateSubKey(key)) k.SetValue(name, v); }
    static string RunValue() { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(run)) return k == null ? null : k.GetValue("Meong") as string; }

    // Any Meong counts, also a portable one: two can't run at the same time, so the new one would never open.
    static bool Running()
    {
        if (root == null) { Mutex m; if (Mutex.TryOpenExisting("Local\\MeongAssistant", out m)) { m.Dispose(); return true; } }
        if (!File.Exists(App)) return false;
        try { using (File.Open(App, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) return false; }
        catch (IOException) { return true; }
    }

    static void Put(string name, string to)
    {
        string tmp = to + ".new";
        using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name)) using (FileStream o = File.Create(tmp)) s.CopyTo(o);
        if (File.Exists(to)) File.Replace(tmp, to, null); else File.Move(tmp, to);
    }

    static void Install(bool desktop)
    {
        Directory.CreateDirectory(dir);
        Put("app", App); Put("config", Conf);
        string me = Application.ExecutablePath; if (!string.Equals(me, Un, StringComparison.OrdinalIgnoreCase)) File.Copy(me, Un, true);
        Link(menu); if (desktop) Link(desk); else Unlink(desk);
        if (RunValue() != null) Reg(run, "Meong", "\"" + App + "\""); // "Start with Windows" was on for an older copy: start this one instead

        string un = "\"" + Un + "\" /uninstall" + (root == null ? "" : " /root \"" + root + "\"");
        Reg(unins, "DisplayName", "Meong"); Reg(unins, "DisplayVersion", Meong.Ver.Now); Reg(unins, "Publisher", "loudyowen027"); Reg(unins, "DisplayIcon", App); Reg(unins, "InstallLocation", dir);
        Reg(unins, "UninstallString", un); Reg(unins, "QuietUninstallString", un + " /silent"); Reg(unins, "NoModify", 1); Reg(unins, "NoRepair", 1);
        Reg(unins, "EstimatedSize", (int)((new FileInfo(App).Length + new FileInfo(Un).Length) / 1024));
    }

    static void Uninstall(bool deleteData)
    {
        Unlink(menu); Unlink(desk);
        string r = RunValue(); if (r != null && string.Equals(r.Trim('"'), App, StringComparison.OrdinalIgnoreCase)) using (RegistryKey k = Registry.CurrentUser.CreateSubKey(run)) k.DeleteValue("Meong", false);
        // Only our own files; anything else in the folder stays.
        foreach (string f in new string[] { App, App + ".new", App + ".old", Conf, Conf + ".new", Un })
            for (int i = 0; File.Exists(f); i++) try { File.Delete(f); } catch (Exception) { if (i > 20) throw; Thread.Sleep(250); }
        if (Directory.Exists(dir) && Directory.GetFileSystemEntries(dir).Length == 0) Directory.Delete(dir);
        if (deleteData && Directory.Exists(data)) Directory.Delete(data, true);
        Registry.CurrentUser.DeleteSubKeyTree(unins, false); // last, so a failed uninstall can be repeated
    }

    static bool WaitClosed()
    {
        while (Running())
        {
            if (silent) return false;
            if (MessageBox.Show("Meong is still running. Right-click the cat icon next to the clock, choose \"Close Meong (all cats)\", then click Retry.", "Meong", MessageBoxButtons.RetryCancel, MessageBoxIcon.Information) != DialogResult.Retry) return false;
        }
        return true;
    }

    static Form Window(bool un)
    {
        Form f = new Form { Text = un ? "Uninstall Meong" : "Install Meong " + Meong.Ver.Now, AutoScaleDimensions = new SizeF(96, 96), AutoScaleMode = AutoScaleMode.Dpi, Font = new Font("Segoe UI", 9f), ClientSize = new Size(420, 190), FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, StartPosition = FormStartPosition.CenterScreen, BackColor = Color.White };
        try { f.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }
        if (f.Icon != null) f.Controls.Add(new PictureBox { Image = f.Icon.ToBitmap(), SizeMode = PictureBoxSizeMode.Zoom, Left = 18, Top = 16, Width = 40, Height = 40 });
        f.Controls.Add(new Label { Text = un ? "Remove Meong from this PC?" : "Meong", Font = new Font("Segoe UI Semibold", 13f), Left = 70, Top = 12, AutoSize = true });
        f.Controls.Add(new Label { Text = un ? "Your cats and chats are kept, unless you tick the box." : "Installs for this Windows account only. No admin rights needed.", Left = 72, Top = 40, AutoSize = true, ForeColor = Color.DimGray });
        Func<string, int, bool, CheckBox> box = delegate(string t, int y, bool on) { CheckBox c = new CheckBox { Text = t, Left = 22, Top = y, Width = 385, Checked = on }; f.Controls.Add(c); return c; };
        CheckBox a = un ? box("Also delete settings, chats and cat memories", 82, false) : box("Create a desktop shortcut", 78, true);
        CheckBox open = un ? null : box("Open Meong when finished", 104, true);
        Button ok = new Button { Text = un ? "Uninstall" : "Install", Left = 222, Top = 146, Width = 90, Height = 28 }, no = new Button { Text = "Cancel", Left = 320, Top = 146, Width = 84, Height = 28, DialogResult = DialogResult.Cancel };
        f.Controls.Add(ok); f.Controls.Add(no); f.AcceptButton = ok; f.CancelButton = no;
        ok.Click += delegate
        {
            try
            {
                if (!WaitClosed()) return;
                if (un)
                {
                    if (a.Checked && MessageBox.Show(f, "Settings, chats and cat memories will be permanently deleted. Continue?", "Meong", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
                    Uninstall(a.Checked); MessageBox.Show(f, "Meong has been removed.", "Meong");
                }
                else { Install(a.Checked); if (open.Checked) Process.Start(new ProcessStartInfo(App) { WorkingDirectory = dir, UseShellExecute = false }); else MessageBox.Show(f, "Meong has been installed.", "Meong"); }
                f.DialogResult = DialogResult.OK; f.Close();
            }
            catch (Exception e) { MessageBox.Show(f, "Failed: " + e.Message, "Meong", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        };
        return f;
    }

    [STAThread]
    static int Main(string[] a)
    {
        try { SetDefaultDllDirectories(0x800); } catch (Exception) { }
        bool un = false, del = false, moved = false;
        for (int i = 0; i < a.Length; i++)
        {
            string s = a[i].ToLowerInvariant();
            if (s == "/uninstall") un = true; else if (s == "/silent") silent = true; else if (s == "/deletedata") del = true; else if (s == "/moved") moved = true;
            else if (s == "/root" && i + 1 < a.Length) root = Path.GetFullPath(a[++i]);
        }
        Places();
        if (un && !moved)
        {
            // A running program cannot delete itself: continue from a copy in the temp folder.
            string d = Path.Combine(Path.GetTempPath(), "Meong-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(d); string t = Path.Combine(d, "Uninstall.exe"); File.Copy(Application.ExecutablePath, t);
            Process.Start(new ProcessStartInfo(t, "/uninstall /moved" + (silent ? " /silent" : "") + (del ? " /deletedata" : "") + (root == null ? "" : " /root \"" + root + "\"")) { UseShellExecute = false, WorkingDirectory = d }).Dispose();
            return 0;
        }
        Application.EnableVisualStyles();
        if (!silent) { Application.Run(Window(un)); return 0; }
        try { if (!WaitClosed()) return 2; if (un) Uninstall(del); else Install(true); return 0; }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
    }
}
