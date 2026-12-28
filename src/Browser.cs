using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace SoloTab;

// A window that shows web pages: the site itself, or a sign-in window or second page it opened.
class Browser : Form
{
    protected new readonly Site Site;
    public readonly WebView2 View = new() { Dock = DockStyle.Fill };
    CoreWebView2Environment? _environment;
    FormBorderStyle _border;
    FormWindowState _state;
    bool _full;

    // Replaced by the self test.
    public static Action<string> OpenOutside = Shell.OpenOutside;

    public Browser(Site site)
    {
        Site = site;
        Text = site.Name;
        BackColor = Color.FromArgb(0x1C, 0x1C, 0x1C);
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.None;
        MinimumSize = new Size(320, 240);
        try { Icon = new Icon(site.IconPath); }
        catch (Exception e) when (e is IOException or ArgumentException or UnauthorizedAccessException) { }
        Controls.Add(View);
        View.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.F11) { SetFull(!_full); e.Handled = true; }
            else if (e.KeyCode == Keys.Escape && _full && !View.CoreWebView2.ContainsFullScreenElement) { SetFull(false); e.Handled = true; }
            else if (e.KeyCode == Keys.Home && e.Alt) { View.CoreWebView2.Navigate(Site.Url); e.Handled = true; }
            else if (e.KeyCode == Keys.W && e.Control) { e.Handled = true; Close(); }
        };
    }

    public async Task Attach(CoreWebView2Environment environment)
    {
        _environment = environment;
        await View.EnsureCoreWebView2Async(environment, Engine.Profile(environment, Site.Id));
        var web = View.CoreWebView2;
        web.Settings.IsStatusBarEnabled = false;
        web.Settings.IsPasswordAutosaveEnabled = true;
        web.DocumentTitleChanged += (_, _) => TitleChanged(web.DocumentTitle);
        web.NewWindowRequested += OnNewWindow;
        web.NavigationStarting += (_, e) =>
        {
            // Only links the user clicked. Redirects belong to signing in and must stay.
            if (!e.IsUserInitiated || e.IsRedirected || !LeavesSite(e.Uri, out var target)) return;
            e.Cancel = true;
            OpenOutside(target);
        };
        web.NavigationCompleted += async (_, _) => await PaintTitleBar();
        web.WindowCloseRequested += (_, _) => Close();
        web.ContainsFullScreenElementChanged += (_, _) => SetFull(web.ContainsFullScreenElement);
        web.ContextMenuRequested += OnMenu;
        web.ProcessFailed += (_, e) =>
        {
            if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessExited) BeginInvoke(web.Reload);
            else if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.BrowserProcessExited) BeginInvoke(BrowserLost);
        };
    }

    protected virtual void TitleChanged(string title) => Text = title == "" ? Site.Name : title;
    protected virtual void BrowserLost() => Close();

    bool LeavesSite(string url, out string target)
    {
        target = Links.Unwrap(url);
        return Site.LinksOutside && !Links.StaysInside(Site.Url, target);
    }

    async void OnNewWindow(object? sender, CoreWebView2NewWindowRequestedEventArgs e)
    {
        // A window with a size of its own is a sign-in or share dialog and needs its connection to the page.
        if (!e.WindowFeatures.HasSize && LeavesSite(e.Uri, out var target))
        {
            e.Handled = true;
            if (e.IsUserInitiated) OpenOutside(target);
            return;
        }
        var wait = e.GetDeferral();
        Browser? popup = null;
        try
        {
            popup = new Browser(Site);
            var scale = DeviceDpi / 96.0;
            popup.ClientSize = e.WindowFeatures.HasSize
                ? new Size((int)(Math.Max(320, Math.Min(e.WindowFeatures.Width, 1600)) * scale), (int)(Math.Max(320, Math.Min(e.WindowFeatures.Height, 1000)) * scale))
                : ClientSize;
            popup.Show();
            await popup.Attach(_environment!);
            e.NewWindow = popup.View.CoreWebView2;
            e.Handled = true;
        }
        catch (Exception x) when (x is COMException or InvalidOperationException or ObjectDisposedException) { popup?.Close(); }
        finally { wait.Complete(); }
    }

    // Extra commands for the page menu and the title bar menu. A separator has no label.
    protected virtual IEnumerable<(string Label, bool On, Action Run)> Commands()
    {
        var web = View.CoreWebView2;
        yield return (L.T("Ana sayfaya dön", "Go to the home page"), false, () => web.Navigate(Site.Url));
        yield return (L.T("Sayfa bağlantısını kopyala", "Copy page link"), false, () => { try { Clipboard.SetText(web.Source); } catch (ExternalException) { } });
        yield return (L.T("Tarayıcıda aç", "Open in browser"), false, () => OpenOutside(web.Source));
    }

    void OnMenu(object? sender, CoreWebView2ContextMenuRequestedEventArgs e)
    {
        if (e.ContextMenuTarget.Kind != CoreWebView2ContextMenuTargetKind.Page) return;
        e.MenuItems.Add(_environment!.CreateContextMenuItem("", null, CoreWebView2ContextMenuItemKind.Separator));
        foreach (var (label, on, run) in Commands())
        {
            var item = _environment.CreateContextMenuItem(label, null, on ? CoreWebView2ContextMenuItemKind.CheckBox : CoreWebView2ContextMenuItemKind.Command);
            if (on) item.IsChecked = true;
            item.CustomItemSelected += (_, _) => BeginInvoke(run);
            e.MenuItems.Add(item);
        }
    }

    void SetFull(bool full)
    {
        if (_full == full) return;
        _full = full;
        if (full)
        {
            (_border, _state) = (FormBorderStyle, WindowState);
            // Leaving "maximized" first, otherwise the taskbar stays on top.
            WindowState = FormWindowState.Normal;
            FormBorderStyle = FormBorderStyle.None;
            WindowState = FormWindowState.Maximized;
        }
        else
        {
            WindowState = FormWindowState.Normal;
            FormBorderStyle = _border;
            WindowState = _state;
        }
    }

    protected bool IsFull => _full;
    protected FormWindowState RealState => _full ? _state : WindowState;

    // The title bar takes the colour the site asks for, or that of the page.
    async Task PaintTitleBar()
    {
        try
        {
            var css = await View.CoreWebView2.ExecuteScriptAsync("""
                (() => { const m = [...document.querySelectorAll('meta[name="theme-color"]')].find(x => !x.media || matchMedia(x.media).matches);
                  const c = document.createElement('canvas').getContext('2d', { willReadFrequently: true });
                  const pick = [m && m.content, document.body && getComputedStyle(document.body).backgroundColor, getComputedStyle(document.documentElement).backgroundColor, '#fff'];
                  for (const p of pick) { if (!p) continue; c.clearRect(0, 0, 1, 1); c.fillStyle = 'rgba(0,0,0,0)'; c.fillStyle = p; c.fillRect(0, 0, 1, 1); const d = c.getImageData(0, 0, 1, 1).data; if (d[3] > 250) return d[0] + ',' + d[1] + ',' + d[2]; }
                  return ''; })()
                """);
            var m = Regex.Match(css, @"^""(\d+),(\d+),(\d+)""$");
            if (!m.Success || IsDisposed) return;
            int Part(int i) => int.Parse(m.Groups[i].Value) & 255;
            var (r, g, b) = (Part(1), Part(2), Part(3));
            SetBar(Color.FromArgb(r, g, b));
        }
        catch (Exception e) when (e is COMException or InvalidOperationException) { }
    }

    public Color BarColor { get; private set; }

    protected void SetBar(Color c)
    {
        BarColor = c;
        var dark = IsDark(c);
        Dwm(20, dark ? 1 : 0);
        Dwm(35, c.R | c.G << 8 | c.B << 16);
        Dwm(36, dark ? 0xFFFFFF : 0x141414);
    }

    protected static bool IsDark(Color c) => c.R * 0.299 + c.G * 0.587 + c.B * 0.114 < 140;

    void Dwm(int attribute, int value) => DwmSetWindowAttribute(Handle, attribute, ref value, 4);

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (m.Msg != 0x02E0 || _full) return; // moved to a screen with another scale
        var rect = m.LParam;
        int At(int i) => Marshal.ReadInt32(rect, i * 4);
        SetBounds(At(0), At(1), At(2) - At(0), At(3) - At(1));
    }

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(nint window, int attribute, ref int value, int size);
}
