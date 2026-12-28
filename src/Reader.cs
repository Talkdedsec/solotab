using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace SoloTab;

// An invisible browser for what a plain request cannot do: sites that answer only to real browsers,
// and picture formats Windows cannot open (WebP, SVG). Needs a thread with a message loop.
sealed class Reader : IDisposable
{
    readonly System.Windows.Forms.Form _host = new() { ShowInTaskbar = false };
    readonly WebView2 _view = new() { Width = 1100, Height = 800 };
    bool _ready;

    async Task Start()
    {
        if (_ready) return;
        _host.Controls.Add(_view);
        _ = _host.Handle;
        _ = _view.Handle;
        var environment = await Engine.Start();
        await _view.EnsureCoreWebView2Async(environment, Engine.Profile(environment, null)); // private: nothing is kept
        var web = _view.CoreWebView2;
        web.IsMuted = true;
        web.Settings.AreDefaultScriptDialogsEnabled = false;
        web.NewWindowRequested += (_, e) => e.Handled = true;
        web.DownloadStarting += (_, e) => e.Cancel = true;
        web.PermissionRequested += (_, e) => e.State = CoreWebView2PermissionState.Deny;
        web.LaunchingExternalUriScheme += (_, e) => e.Cancel = true;
        _ready = true;
    }

    public async Task<(string Html, Uri Page)?> Read(string url)
    {
        try
        {
            await Start();
            var done = new TaskCompletionSource<bool>();
            void Completed(object? s, CoreWebView2NavigationCompletedEventArgs e) => done.TrySetResult(e.IsSuccess);
            _view.CoreWebView2.NavigationCompleted += Completed;
            _view.CoreWebView2.Navigate(url);
            await Task.WhenAny(done.Task, Task.Delay(10000));
            _view.CoreWebView2.NavigationCompleted -= Completed;
            var html = "";
            // Pages that check the visitor first, or build themselves with scripts, get a few more seconds.
            for (var i = 0; i < 8; i++)
            {
                await Task.Delay(500);
                html = Text(await _view.CoreWebView2.ExecuteScriptAsync("document.head ? document.head.outerHTML.slice(0, 2000000) : ''"));
                if (html.IndexOf("icon", StringComparison.OrdinalIgnoreCase) >= 0 && SiteInfo.Title(html) != "") break;
            }
            return Uri.TryCreate(_view.CoreWebView2.Source, UriKind.Absolute, out var page) && Links.IsWeb(page) ? (html, page) : null;
        }
        catch (Exception e) when (Expected(e)) { return null; }
    }

    // Windows opens WebP too, but turns what should be transparent black.
    public async Task<BitmapSource?> Picture(byte[] bytes)
    {
        var webp = bytes.Length > 12 && bytes[0] == 'R' && bytes[1] == 'I' && bytes[8] == 'W' && bytes[9] == 'E';
        return webp ? await Convert(bytes) ?? Pictures.Decode(bytes) : Pictures.Decode(bytes) ?? await Convert(bytes);
    }

    public async Task<BitmapSource?> Convert(byte[] bytes)
    {
        try
        {
            await Start();
            var start = System.Text.Encoding.ASCII.GetString(bytes, 0, Math.Min(bytes.Length, 1000));
            var type = start.StartsWith("RIFF", StringComparison.Ordinal) ? "image/webp" : start.Contains("ftypavif") ? "image/avif" : start.Contains("<svg") ? "image/svg+xml" : null;
            if (type == null || bytes.Length > 1 << 20) return null;
            // An empty page, so that no script of a site is around. As an <img>, a picture cannot run scripts either.
            var blank = new TaskCompletionSource<bool>();
            void Completed(object? s, CoreWebView2NavigationCompletedEventArgs e) => blank.TrySetResult(true);
            _view.CoreWebView2.NavigationCompleted += Completed;
            _view.CoreWebView2.Navigate("about:blank");
            await Task.WhenAny(blank.Task, Task.Delay(3000));
            _view.CoreWebView2.NavigationCompleted -= Completed;
            await _view.CoreWebView2.ExecuteScriptAsync($$"""
                window.out = null; { const i = new Image(); i.onerror = () => out = '';
                i.onload = () => { const c = document.createElement('canvas'), w = i.naturalWidth || 256, h = i.naturalHeight || 256, k = {{(type.Contains("svg") ? "256 / Math.max(w, h)" : "Math.min(1, 512 / Math.max(w, h))")}};
                  c.width = Math.max(1, Math.round(w * k)); c.height = Math.max(1, Math.round(h * k)); c.getContext('2d').drawImage(i, 0, 0, c.width, c.height); out = c.toDataURL('image/png').split(',')[1]; };
                i.src = 'data:{{type}};base64,{{System.Convert.ToBase64String(bytes)}}'; }
                """);
            for (var i = 0; i < 30; i++)
            {
                await Task.Delay(100);
                var json = await _view.CoreWebView2.ExecuteScriptAsync("out");
                if (json != "null") return Text(json) is { Length: > 0 } png ? Pictures.Decode(System.Convert.FromBase64String(png)) : null;
            }
            return null;
        }
        catch (Exception e) when (Expected(e) || e is FormatException) { return null; }
    }

    static string Text(string json) => Store.Parse(json) as string ?? "";

    static bool Expected(Exception e) => e is COMException or InvalidOperationException or IOException or UnauthorizedAccessException or WebView2RuntimeNotFoundException or ArgumentException;

    public void Dispose()
    {
        _view.Dispose();
        _host.Dispose();
    }
}
