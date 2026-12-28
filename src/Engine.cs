using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace SoloTab;

// All sites share one web engine, which saves hundreds of megabytes; each has a profile of its own in it,
// so sign-ins stay apart. Sharing works only when every process asks for exactly the same options.
static class Engine
{
    static string Folder => Path.Combine(Store.Home, "web");
    static string ProfileFolder(string id) => Path.Combine(Folder, "EBWebView", "WV2Profile_" + id);

    // Once per process, before anything else is asked of WebView2.
    static Engine() => CoreWebView2Environment.SetLoaderDllFolderPath(Libraries.LoaderFolder());

    // Throws when Windows has no WebView2.
    public static string Version() => CoreWebView2Environment.GetAvailableBrowserVersionString();

    public static Task<CoreWebView2Environment> Start()
    {
        return CoreWebView2Environment.CreateAsync(null, Folder, new CoreWebView2EnvironmentOptions
        {
            AreBrowserExtensionsEnabled = true,
            Language = System.Globalization.CultureInfo.InstalledUICulture.Name,
        });
    }

    public static CoreWebView2ControllerOptions Profile(CoreWebView2Environment environment, string? id)
    {
        var options = environment.CreateCoreWebView2ControllerOptions();
        options.ProfileName = id ?? "visitor";
        options.IsInPrivateModeEnabled = id == null;
        return options;
    }

    // Sign-in and data of a removed site. Needs a thread with a message loop.
    public static async Task<bool> Forget(string id)
    {
        if (!Store.IsId(id) || !Directory.Exists(ProfileFolder(id))) return true;
        using var host = new Form { ShowInTaskbar = false };
        using var view = new WebView2();
        try
        {
            host.Controls.Add(view);
            _ = host.Handle;
            _ = view.Handle;
            var environment = await Start();
            await view.EnsureCoreWebView2Async(environment, Profile(environment, id));
            await view.CoreWebView2.Profile.ClearBrowsingDataAsync(); // at once; the folder itself goes when the engine stops
            view.CoreWebView2.Profile.Delete();
            return true;
        }
        catch (Exception e) when (e is COMException or InvalidOperationException or IOException or UnauthorizedAccessException or ArgumentException) { return false; }
    }

    // Profiles without a site, left behind when the engine was busy or the computer was switched off.
    public static void CleanUp()
    {
        var root = Path.Combine(Folder, "EBWebView");
        if (!Directory.Exists(root)) return;
        foreach (var d in Directory.GetDirectories(root, "WV2Profile_*"))
        {
            var id = Path.GetFileName(d).Substring(11);
            if (Store.IsId(id) && !Directory.Exists(Path.Combine(Store.Sites, id)))
                try { Directory.Delete(d, true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }
}
