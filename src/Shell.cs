using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace SoloTab;

// Everything that makes a site look like an installed program: shortcuts, "Installed apps", start with Windows.
static class Shell
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\";

    static string Folder(Environment.SpecialFolder f) => Store.Testing ? Path.Combine(Store.Home, "links", f.ToString()) : Environment.GetFolderPath(f);
    const Environment.SpecialFolder Start = Environment.SpecialFolder.Programs, Desktop = Environment.SpecialFolder.DesktopDirectory;

    // The second name is for when another program already has a shortcut with the first.
    static string[] LinkFiles(Environment.SpecialFolder folder, Site s) => [Path.Combine(Folder(folder), s.Name + ".lnk"), Path.Combine(Folder(folder), s.Name + " (SoloTab).lnk")];

    // Shortcuts need an exe that stays where it is, not one in the downloads folder.
    public static string InstalledExe => Path.Combine(Store.Home, "SoloTab.exe");

    public static void Install()
    {
        var me = Process.GetCurrentProcess().MainModule.FileName;
        if (string.Equals(me, InstalledExe, StringComparison.OrdinalIgnoreCase)) return;
        if (File.Exists(InstalledExe))
        {
            var (theirs, mine) = (FileVersionInfo.GetVersionInfo(InstalledExe), FileVersionInfo.GetVersionInfo(me));
            if (new Version(theirs.FileVersion ?? "0.0") > new Version(mine.FileVersion ?? "0.0")) return;
            if (File.ReadAllBytes(InstalledExe).SequenceEqual(File.ReadAllBytes(me))) return;
        }
        Directory.CreateDirectory(Store.Home);
        // Whatever goes wrong, the shortcuts must not be left without an exe: copy first, then swap, and swap back if that fails.
        var fresh = InstalledExe + ".new";
        File.Copy(me, fresh, true);
        string? old = null;
        if (File.Exists(InstalledExe))
        {
            // A running exe cannot be overwritten, but it can be renamed.
            old = InstalledExe + ".old";
            try { File.Delete(old); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { old = InstalledExe + "." + Guid.NewGuid().ToString("N").Substring(0, 6) + ".old"; }
            File.Move(InstalledExe, old);
        }
        try { File.Move(fresh, InstalledExe); }
        catch when (old != null)
        {
            File.Move(old, InstalledExe);
            throw;
        }
    }

    // Opening a new version is enough to update: the programs, and Windows when it removes one, use the installed copy.
    public static void Update()
    {
        if (!File.Exists(InstalledExe)) return;
        try { Install(); }
        catch (Exception) { } // must not keep the window from opening; tried again the next time
    }

    public static void Register(Site site, Site? before)
    {
        if (before != null && before.Name != site.Name) DeleteLinks(before);
        WriteLink(Start, site);
        if (site.Desktop) WriteLink(Desktop, site);
        else DeleteLinks(Desktop, site);
        SHChangeNotify(0x08000000, 0, 0, 0); // icons may have changed
        if (Store.Testing) return;
        using (var run = Registry.CurrentUser.CreateSubKey(RunKey))
            if (site.Startup) run.SetValue(site.AppId, $"\"{InstalledExe}\" --app {site.Id} --background");
            else run.DeleteValue(site.AppId, false);
        using var u = Registry.CurrentUser.CreateSubKey(UninstallKey + site.AppId);
        u.SetValue("DisplayName", site.Name);
        u.SetValue("DisplayIcon", site.IconPath);
        u.SetValue("Publisher", new Uri(site.Url).Host + " (SoloTab)");
        u.SetValue("UninstallString", $"\"{InstalledExe}\" --remove {site.Id}");
        u.SetValue("NoModify", 1);
        u.SetValue("NoRepair", 1);
    }

    // Returns false when something is still in use; the next clean-up takes care of it.
    public static async Task<bool> Remove(Site site)
    {
        var files = await Task.Run(() => RemoveFiles(site));
        return await Engine.Forget(site.Id) && files;
    }

    static bool RemoveFiles(Site site)
    {
        using (var quit = new EventWaitHandle(false, EventResetMode.AutoReset, site.AppId + ".quit", out var alone))
            if (!alone) quit.Set();
        DeleteLinks(site);
        if (!Store.Testing)
        {
            using (var run = Registry.CurrentUser.CreateSubKey(RunKey)) run.DeleteValue(site.AppId, false);
            Registry.CurrentUser.DeleteSubKeyTree(UninstallKey + site.AppId, false);
        }
        File.Delete(Path.Combine(site.Folder, "site.json"));
        for (var i = 0; i < 30; i++)
            try
            {
                if (Directory.Exists(site.Folder)) Directory.Delete(site.Folder, true);
                return true;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Thread.Sleep(200); }
        return false;
    }

    // Leftovers of removed sites and replaced versions.
    public static void CleanUp()
    {
        try
        {
            foreach (var f in Directory.Exists(Store.Home) ? Directory.GetFiles(Store.Home, "*.old") : [])
                try { File.Delete(f); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            foreach (var d in Directory.Exists(Store.Sites) ? Directory.GetDirectories(Store.Sites) : [])
                if (Store.IsId(Path.GetFileName(d)) && !File.Exists(Path.Combine(d, "site.json")) && Directory.GetLastWriteTimeUtc(d) < DateTime.UtcNow.AddMinutes(-5))
                    try { Directory.Delete(d, true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            Engine.CleanUp();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    static void DeleteLinks(Site site)
    {
        DeleteLinks(Start, site);
        DeleteLinks(Desktop, site);
    }

    static void DeleteLinks(Environment.SpecialFolder folder, Site site)
    {
        foreach (var file in LinkFiles(folder, site)) DeleteLink(file, site);
    }

    // Only our own: another program may have a shortcut with the same name.
    static void DeleteLink(string file, Site site)
    {
        if (File.Exists(file) && ReadLink(file) == Arguments(site)) File.Delete(file);
    }

    static string Arguments(Site site) => "--app " + site.Id;

    static void WriteLink(Environment.SpecialFolder folder, Site site)
    {
        var names = LinkFiles(folder, site);
        var taken = File.Exists(names[0]) && ReadLink(names[0]) != Arguments(site);
        var file = names[taken ? 1 : 0];
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var link = (IShellLinkW)new ShellLink();
        link.SetPath(InstalledExe);
        link.SetArguments(Arguments(site));
        link.SetIconLocation(site.IconPath, 0);
        link.SetWorkingDirectory(Store.Home);
        link.SetDescription(site.Url.Length > 200 ? site.Url.Substring(0, 200) : site.Url);
        // The same id as the window, so that Windows treats each site as a program of its own in the taskbar.
        var key = new PropertyKey { Format = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), Id = 5 };
        var value = new PropVariant { Type = 31, Text = Marshal.StringToCoTaskMemUni(site.AppId) };
        try
        {
            ((IPropertyStore)link).SetValue(ref key, ref value);
            ((IPropertyStore)link).Commit();
        }
        finally { Marshal.FreeCoTaskMem(value.Text); }
        ((IPersistFile)link).Save(file, true);
        Marshal.FinalReleaseComObject(link);
        if (!taken) DeleteLink(names[1], site); // from when the first name was taken
    }

    public static string? ReadLink(string file)
    {
        try
        {
            var link = (IShellLinkW)new ShellLink();
            ((IPersistFile)link).Load(file, 0);
            var text = new StringBuilder(1024);
            link.GetArguments(text, text.Capacity);
            Marshal.FinalReleaseComObject(link);
            return text.ToString();
        }
        catch (Exception e) when (e is COMException or IOException or UnauthorizedAccessException) { return null; }
    }

    // Web and mail addresses only; a page must not be able to start anything else this way.
    public static void OpenOutside(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var u) || !Links.IsWeb(u) && u.Scheme is not ("mailto" or "tel")) return;
        try { Process.Start(new ProcessStartInfo(u.AbsoluteUri) { UseShellExecute = true })?.Dispose(); }
        catch (System.ComponentModel.Win32Exception) { }
    }

    public static void Launch(Site site, string more = "") => Run(Arguments(site) + more);

    public static void Run(string arguments) => Process.Start(new ProcessStartInfo(File.Exists(InstalledExe) ? InstalledExe : Process.GetCurrentProcess().MainModule.FileName, arguments) { UseShellExecute = false })?.Dispose();

    public static bool IsOpen(Site site)
    {
        if (!EventWaitHandle.TryOpenExisting(site.AppId + ".show", out var e)) return false;
        e.Dispose();
        return true;
    }

    [DllImport("shell32.dll")] static extern void SHChangeNotify(int ev, uint flags, nint a, nint b);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)] public static extern void SetCurrentProcessExplicitAppUserModelID(string id);

    [ComImport, Guid("00021401-0000-0000-C000-000000000046")] class ShellLink;

    [StructLayout(LayoutKind.Sequential, Pack = 4)] struct PropertyKey { public Guid Format; public int Id; }
    [StructLayout(LayoutKind.Sequential)] struct PropVariant { public ushort Type, R1, R2, R3; public nint Text, Rest; }

    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99")]
    interface IPropertyStore
    {
        void GetCount(out uint count);
        void GetAt(uint index, out PropertyKey key);
        void GetValue(ref PropertyKey key, out PropVariant value);
        void SetValue(ref PropertyKey key, ref PropVariant value);
        void Commit();
    }

    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("0000010B-0000-0000-C000-000000000046")]
    interface IPersistFile
    {
        void GetClassID(out Guid id);
        [PreserveSig] int IsDirty();
        void Load([MarshalAs(UnmanagedType.LPWStr)] string file, int mode);
        void Save([MarshalAs(UnmanagedType.LPWStr)] string file, [MarshalAs(UnmanagedType.Bool)] bool remember);
        void SaveCompleted([MarshalAs(UnmanagedType.LPWStr)] string file);
        void GetCurFile([MarshalAs(UnmanagedType.LPWStr)] out string file);
    }

    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
    interface IShellLinkW
    {
        void GetPath([MarshalAs(UnmanagedType.LPWStr)] StringBuilder file, int size, nint data, int flags);
        void GetIDList(out nint list);
        void SetIDList(nint list);
        void GetDescription([MarshalAs(UnmanagedType.LPWStr)] StringBuilder text, int size);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string text);
        void GetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] StringBuilder folder, int size);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string folder);
        void GetArguments([MarshalAs(UnmanagedType.LPWStr)] StringBuilder text, int size);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string text);
        void GetHotkey(out short key);
        void SetHotkey(short key);
        void GetShowCmd(out int show);
        void SetShowCmd(int show);
        void GetIconLocation([MarshalAs(UnmanagedType.LPWStr)] StringBuilder file, int size, out int index);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string file, int index);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string file, int reserved);
        void Resolve(nint window, int flags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string file);
    }
}
