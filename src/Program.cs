using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Windows;

namespace SoloTab;

static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        Libraries.Hook(); // before anything that mentions WebView2
        Store.LoadLanguage();
        if (args.Length < 2) return Manage();
        return args[0] switch
        {
            "--app" => OpenSite(args[1], args),
            "--edit" => Manage(args[1]),
            "--remove" => RemoveSite(args[1]),
            "--selftest" => Test(args[1], args),
            "--shot" => Shots(args[1]),
            _ => Manage(),
        };
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static int OpenSite(string id, string[] more)
    {
        // Started again after the web engine stopped: wait until the old window is gone.
        var after = Array.IndexOf(more, "--after");
        if (after > 0 && after + 1 < more.Length && int.TryParse(more[after + 1], out var old))
            try { using var p = Process.GetProcessById(old); p.WaitForExit(10000); } catch (Exception e) when (e is ArgumentException or InvalidOperationException) { }
        if (Store.Find(id) is not { } site)
        {
            // Not the MessageBox of WPF: naming it here would load all of WPF into every site window.
            System.Windows.Forms.MessageBox.Show(L.T("Bu program SoloTab içinde bulunamadı. Silinmiş olabilir.", "This program was not found in SoloTab. It may have been removed."), "SoloTab", System.Windows.Forms.MessageBoxButtons.OK, System.Windows.Forms.MessageBoxIcon.Information);
            return 1;
        }
        System.Windows.Forms.Application.EnableVisualStyles();
        return SiteWindow.Run(site, more.Contains("--background"));
    }

    // Started by Windows from "Installed apps".
    [MethodImpl(MethodImplOptions.NoInlining)]
    static int RemoveSite(string id)
    {
        if (Store.Find(id) is not { } site) return 1;
        if (MessageBox.Show(L.T($"{site.Name} silinsin mi? Bu programdaki oturumun ve verilerin de silinir.", $"Remove {site.Name}? Your sign-in and data in this program are deleted too."),
            "SoloTab", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return 1;
        var start = new System.Windows.Forms.Timer { Interval = 1, Enabled = true };
        start.Tick += async (_, _) =>
        {
            start.Stop();
            try { await Shell.Remove(site); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { MessageBox.Show(e.Message, "SoloTab"); }
            System.Windows.Forms.Application.ExitThread();
        };
        System.Windows.Forms.Application.Run();
        return 0;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static int Test(string report, string[] more) => SelfTest.Run(report, more);

    static int Shots(string folder) => Store.Testing ? SelfTest.Shots(folder) : 1;

    static string EditFile => Path.Combine(Store.Home, "edit.txt");

    static int Manage(string? edit = null)
    {
        if (edit != null && Store.IsId(edit) && Directory.Exists(Store.Home)) File.WriteAllText(EditFile, edit);
        var show = new EventWaitHandle(false, EventResetMode.AutoReset, "SoloTab.manager", out var first);
        if (!first)
        {
            show.Set();
            return 0;
        }
        Shell.CleanUp();
        Shell.Update();
        var app = new Application();
        var window = new Manager();
        void EditAsked()
        {
            if (!File.Exists(EditFile)) return;
            var id = File.ReadAllText(EditFile);
            File.Delete(EditFile);
            window.EditSite(id);
        }
        window.Loaded += (_, _) => EditAsked();
        new Thread(() =>
        {
            while (show.WaitOne())
                app.Dispatcher.BeginInvoke(() =>
                {
                    if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
                    window.Activate();
                    EditAsked();
                });
        }) { IsBackground = true }.Start();
        return app.Run(window);
    }
}
