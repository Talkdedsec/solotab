using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

namespace SoloTab;

// The main window of one site. Each site runs in a process of its own with its own data folder.
sealed class SiteWindow : Browser
{
    readonly Place _place;
    readonly bool _background;
    readonly TaskCompletionSource<bool> _ready = new();
    NotifyIcon? _tray;
    bool _quit, _hintShown;
    int _unread;
    readonly DateTime _born = DateTime.UtcNow;
    readonly System.Windows.Forms.Timer _sleep = new() { Interval = SleepAfter };
    PictureBox? _splash;
    bool _away, _offline;
    (string Label, bool On, Action Run)[] _menu = [];

    public static int SleepAfter = 60000; // shorter in the self test
    public bool Asleep => View.CoreWebView2?.IsSuspended == true;

    string PlaceFile => Path.Combine(Site.Folder, "window.json");
    public Task Ready => _ready.Task;
    public int UnreadCount => _unread;

    SiteWindow(Site site, bool background) : base(site)
    {
        _background = background;
        _place = Store.Read<Place>(PlaceFile) ?? new Place();
        Restore();
        TopMost = _place.OnTop;
        ShowSplash();
        _sleep.Tick += async (_, _) => await Sleep();
        if (site.KeepRunning) MakeTray();
        Load += async (_, _) => await Start();
    }

    public static SiteWindow Create(Site site, bool background = false) => new(site, background);

    public static int Run(Site site, bool background)
    {
        // Not disposed: the listener threads wait on them until the process ends.
        var show = new EventWaitHandle(false, EventResetMode.AutoReset, site.AppId + ".show", out var first);
        if (!first)
        {
            AllowSetForegroundWindow(-1);
            show.Set();
            return 0;
        }
        var quit = new EventWaitHandle(false, EventResetMode.AutoReset, site.AppId + ".quit");
        Shell.SetCurrentProcessExplicitAppUserModelID(site.AppId);
        // Windows keeps the compiled start-up code, which makes the next start quicker.
        System.Runtime.ProfileOptimization.SetProfileRoot(Libraries.LoaderFolder());
        System.Runtime.ProfileOptimization.StartProfile("start");
        try { Engine.Version(); }
        catch (WebView2RuntimeNotFoundException)
        {
            if (MessageBox.Show(L.T("Windows'un web bileşeni (WebView2) bu bilgisayarda yok. Microsoft'un sayfası açılsın mı?", "The Windows web component (WebView2) is missing on this computer. Open Microsoft's page?"),
                site.Name, MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes) Shell.OpenOutside("https://developer.microsoft.com/microsoft-edge/webview2/");
            return 1;
        }
        var window = Create(site, background);
        var handle = window.Handle; // so that other threads can reach it before it is shown
        Listen(show, () => window.Reveal());
        Listen(quit, () => { window._quit = true; window.Close(); });
        Application.Run(window);
        return 0;

        void Listen(EventWaitHandle e, Action run) => new Thread(() =>
        {
            while (e.WaitOne())
                try { window.BeginInvoke(run); } catch (InvalidOperationException) { return; }
        }) { IsBackground = true }.Start();
    }

    async Task Start()
    {
        if (_background)
        {
            if (Site.KeepRunning) BeginInvoke(Hide);
            else WindowState = FormWindowState.Minimized;
        }
        try
        {
            var blocker = Site.BlockAds ? AdBlock.Folder : null;
            await Attach(await Engine.Start());
            var web = View.CoreWebView2;
            web.IsMuted = _place.Muted;
            web.DOMContentLoaded += (_, _) => HideSplash();
            web.NavigationCompleted += (_, e) =>
            {
                HideSplash();
                _offline = !e.IsSuccess && e.WebErrorStatus is CoreWebView2WebErrorStatus.HostNameNotResolved or CoreWebView2WebErrorStatus.Disconnected or CoreWebView2WebErrorStatus.CannotConnect or CoreWebView2WebErrorStatus.ConnectionReset or CoreWebView2WebErrorStatus.Timeout;
            };
            System.Net.NetworkInformation.NetworkChange.NetworkAddressChanged += BackOnline;
            await UseBlocker(blocker);
            View.ZoomFactor = Math.Max(0.25, Math.Min(_place.Zoom, 5));
            View.CoreWebView2.Navigate(Site.Url);
            _ready.TrySetResult(true);
            Rest();
            if (Site.BlockAds && !Store.Testing) UpdateBlocker();
        }
        catch (Exception e) when (e is COMException or IOException or InvalidOperationException or UnauthorizedAccessException or ArgumentException)
        {
            _ready.TrySetException(e);
            if (Store.Testing || IsDisposed) return;
            MessageBox.Show(L.T("Pencere açılamadı.\n\n", "The window could not be opened.\n\n") + (e.HResult == unchecked((int)0x8007139F) ? L.T("Web bileşeni güncellenmiş. Açık SoloTab programlarının hepsini kapatıp yeniden dene.", "The web component was updated. Close all open SoloTab programs and try again.") : e.Message), Site.Name, MessageBoxButtons.OK, MessageBoxIcon.Error);
            _quit = true;
            Close();
        }
    }

    static async void UpdateBlocker()
    {
        try { await AdBlock.Update(); } // used from the next start on
        catch (Exception) { } // no connection or no answer: the version at hand keeps working
    }

    // The extension stays in the profile; it is added again only when a newer version was downloaded.
    async Task UseBlocker(string? folder)
    {
        var profile = View.CoreWebView2.Profile;
        var mark = Path.Combine(Site.Folder, "adblock.txt");
        if (folder == null && !File.Exists(mark)) return; // never used here
        // The browser also lists hidden parts of its own, which cannot be removed.
        var installed = (await profile.GetBrowserExtensionsAsync()).Where(x => x.Name.StartsWith("uBlock")).ToList();
        if (installed.Any(x => x.IsEnabled) && File.Exists(mark) && File.ReadAllText(mark) == folder) return;
        try
        {
            foreach (var old in installed) await old.RemoveAsync();
            File.Delete(mark);
            if (folder == null) return;
            await profile.AddBrowserExtensionAsync(folder);
            File.WriteAllText(mark, folder);
            await Task.Delay(1500); // its rules are not active in the very first moment
        }
        catch (Exception e) when (e is COMException or IOException or ArgumentException)
        {
            if (Store.Testing) throw;
            Balloon(L.T("Reklam engelleyici açılamadı, site onsuz açıldı.", "The ad blocker could not be started; the site opened without it."));
        }
    }

    protected override void TitleChanged(string title)
    {
        base.TitleChanged(title);
        if (_tray != null) _tray.Text = Text.Length > 63 ? Text.Substring(0, 63) : Text;
        var unread = Links.Unread(title);
        if (unread == _unread) return;
        _unread = unread;
        _place.Counts |= unread > 0;
        ShowBadge();
    }

    void ShowBadge()
    {
        if (!IsHandleCreated) return;
        using var bitmap = new Bitmap(32, 32);
        if (_unread > 0)
            using (var g = Graphics.FromImage(bitmap))
            using (var font = new Font("Segoe UI", _unread > 9 ? 17 : 22, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap })
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
                using var red = new SolidBrush(Color.FromArgb(0xD9, 0x2D, 0x20));
                g.FillEllipse(red, 0, 0, 31, 31);
                g.DrawString(_unread > 99 ? "99+" : _unread.ToString(), font, Brushes.White, new RectangleF(-6, 0, 44, 33), center);
            }
        var icon = _unread > 0 ? bitmap.GetHicon() : IntPtr.Zero;
        try
        {
            var bar = (ITaskbarList3)new TaskbarList();
            bar.HrInit();
            bar.SetOverlayIcon(Handle, icon, _unread > 0 ? L.T($"{_unread} okunmamış", $"{_unread} unread") : null);
            Marshal.FinalReleaseComObject(bar);
        }
        catch (COMException) { } // no taskbar yet
        finally { if (icon != IntPtr.Zero) DestroyIcon(icon); }
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        if (_unread > 0) ShowBadge();
    }

    void MakeTray()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add(L.T("Aç", "Open"), null, (_, _) => Reveal());
        menu.Items.Add(L.T("Çıkış", "Exit"), null, (_, _) => { _quit = true; Close(); });
        _tray = new NotifyIcon { Icon = Icon, Text = Site.Name.Length > 63 ? Site.Name.Substring(0, 63) : Site.Name, ContextMenuStrip = menu, Visible = !Store.Testing };
        _tray.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) Reveal(); };
    }

    void Balloon(string text) => (_tray ?? new NotifyIcon { Icon = Icon, Visible = true }).ShowBalloonTip(5000, Site.Name, text, ToolTipIcon.Info);

    public void Reveal()
    {
        Show();
        if (WindowState == FormWindowState.Minimized) WindowState = _place.Maximized ? FormWindowState.Maximized : FormWindowState.Normal;
        Activate();
    }

    protected override void BrowserLost()
    {
        // The engine is shared, so every open site gets here at once. Each one opens itself again.
        if (_quit) return;
        _quit = true;
        if (DateTime.UtcNow - _born > TimeSpan.FromSeconds(30)) Shell.Launch(Site, $" --after {System.Diagnostics.Process.GetCurrentProcess().Id}" + (_away ? " --background" : ""));
        else MessageBox.Show(L.T("Web bileşeni beklenmedik şekilde kapandı. Programı yeniden aç.", "The web component stopped unexpectedly. Please open the program again."), Site.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        Close();
    }

    // The site's picture on its own colour, instead of an empty window, until the page is there.
    void ShowSplash()
    {
        SetBar(_place.Bar is { } bar ? Color.FromArgb(255, Color.FromArgb(bar)) : BackColor);
        var size = 72 * DeviceDpi / 96;
        _splash = new PictureBox { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.CenterImage, BackColor = BarColor };
        try
        {
            // Icon.ToBitmap spoils soft edges, so the largest picture (a PNG, always last) is read directly.
            var file = File.ReadAllBytes(Site.IconPath);
            using var big = Image.FromStream(new MemoryStream(file, BitConverter.ToInt32(file, 6 + (BitConverter.ToInt16(file, 4) - 1) * 16 + 12), BitConverter.ToInt32(file, 6 + (BitConverter.ToInt16(file, 4) - 1) * 16 + 8)));
            var small = new Bitmap(size, size);
            using (var g = Graphics.FromImage(small))
            {
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.DrawImage(big, 0, 0, size, size);
            }
            _splash.Image = small;
        }
        catch (Exception e) when (e is IOException or ArgumentException or UnauthorizedAccessException) { }
        Controls.Add(_splash);
        _splash.BringToFront();
    }

    void HideSplash()
    {
        if (_splash == null) return;
        Controls.Remove(_splash);
        _splash.Image?.Dispose();
        _splash.Dispose();
        _splash = null;
        View.Focus();
    }

    // Started before the connection was there, or it was lost: load again by itself.
    void BackOnline(object sender, EventArgs e)
    {
        if (!IsHandleCreated) return;
        try { BeginInvoke(async () => { await Task.Delay(2000); if (_offline && !IsDisposed) View.CoreWebView2?.Reload(); }); }
        catch (InvalidOperationException) { }
    }

    // Out of sight, or not used for a minute, the engine gives memory back. With "sleep" on, a page out of sight
    // then stops completely, unless it has something to tell: notifications, an unread count or sound.
    void Rest()
    {
        var away = !Visible || WindowState == FormWindowState.Minimized;
        if (View.CoreWebView2 is not { } web || away == _away) return;
        _away = away;
        try
        {
            web.MemoryUsageTargetLevel = away ? CoreWebView2MemoryUsageTargetLevel.Low : CoreWebView2MemoryUsageTargetLevel.Normal;
            _sleep.Enabled = away;
            if (away) return;
            View.Visible = true;
            if (web.IsSuspended) web.Resume();
        }
        catch (Exception e) when (e is COMException or InvalidOperationException) { }
    }

    async Task Sleep()
    {
        try
        {
            if (View.CoreWebView2 is not { } web || web.IsDocumentPlayingAudio || web.IsSuspended) return;
            web.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Low;
            if (!_away || !Site.Sleep || _place.Counts)
            {
                _sleep.Stop();
                return;
            }
            if ((await web.Profile.GetNonDefaultPermissionSettingsAsync()).Any(p => p.PermissionKind == CoreWebView2PermissionKind.Notifications && p.PermissionState == CoreWebView2PermissionState.Allow) || !_away) return;
            View.Visible = false;
            if (await web.TrySuspendAsync() && !_away) web.Resume();
            if (!_away) View.Visible = true;
        }
        catch (Exception e) when (e is COMException or InvalidOperationException) { if (!IsDisposed) View.Visible = true; }
    }

    protected override void OnDeactivate(EventArgs e)
    {
        base.OnDeactivate(e);
        _sleep.Start();
    }

    protected override void OnActivated(EventArgs e)
    {
        base.OnActivated(e);
        if (_away) return;
        _sleep.Stop();
        try { if (View.CoreWebView2 is { } web) web.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Normal; }
        catch (Exception x) when (x is COMException or InvalidOperationException) { }
    }

    protected override void OnSizeChanged(EventArgs e) { base.OnSizeChanged(e); Rest(); }
    protected override void OnVisibleChanged(EventArgs e) { base.OnVisibleChanged(e); Rest(); }

    protected override IEnumerable<(string Label, bool On, Action Run)> Commands()
    {
        foreach (var c in base.Commands()) yield return c;
        yield return (L.T("Hep üstte tut", "Keep on top"), _place.OnTop, () => TopMost = _place.OnTop = !_place.OnTop);
        yield return (L.T("Sesi kapat", "Mute"), _place.Muted, () => View.CoreWebView2.IsMuted = _place.Muted = !_place.Muted);
        yield return (L.T("Program ayarları", "Program settings"), false, () => Shell.Run("--edit " + Site.Id));
    }

    // The same commands in the menu of the title bar, because many sites replace the page menu.
    protected override void WndProc(ref Message m)
    {
        const int first = 0x1000;
        if (m.Msg == 0x0117 && (long)m.LParam >> 16 != 0 && View.CoreWebView2 != null) // the title bar menu opens
        {
            var menu = GetSystemMenu(Handle, false);
            for (var i = 0; i <= _menu.Length; i++) DeleteMenu(menu, first + i * 16, 0);
            _menu = [.. Commands()];
            AppendMenu(menu, 0x800, first, null);
            for (var i = 0; i < _menu.Length; i++) AppendMenu(menu, _menu[i].On ? 8 : 0, first + (i + 1) * 16, _menu[i].Label);
        }
        else if (m.Msg == 0x0112 && ((long)m.WParam & 0xFFF0) is >= first + 16 and < 0xF000 and var id && (id - first) / 16 - 1 < _menu.Length)
        {
            _menu[(id - first) / 16 - 1].Run();
            return;
        }
        base.WndProc(ref m);
    }

    void Restore()
    {
        var scale = DeviceDpi / 96.0;
        var area = new Rectangle(_place.X, _place.Y, _place.Width, _place.Height);
        // The screen it was on may be gone.
        if (_place.Width >= 320 && _place.Height >= 240 && Screen.AllScreens.Any(s => { var o = Rectangle.Intersect(s.WorkingArea, area); return o.Width > 100 && o.Height > 100; }))
        {
            StartPosition = FormStartPosition.Manual;
            Bounds = area;
        }
        else
        {
            var screen = Screen.PrimaryScreen.WorkingArea;
            Size = new Size(Math.Min((int)(1200 * scale), screen.Width), Math.Min((int)(800 * scale), screen.Height));
        }
        if (_place.Maximized) WindowState = FormWindowState.Maximized;
    }

    void Remember()
    {
        if (!File.Exists(Path.Combine(Site.Folder, "site.json"))) return; // being removed
        var b = RealState == FormWindowState.Normal && !IsFull ? Bounds : RestoreBounds;
        (_place.X, _place.Y, _place.Width, _place.Height, _place.Maximized) = (b.X, b.Y, b.Width, b.Height, RealState == FormWindowState.Maximized);
        try { if (View.CoreWebView2 != null) _place.Zoom = View.ZoomFactor; } catch (InvalidOperationException) { } // the engine is gone
        if (_splash == null) _place.Bar = BarColor.ToArgb() & 0xFFFFFF;
        try { Store.Write(PlaceFile, _place); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        Remember();
        if (Site.KeepRunning && !_quit && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
            if (!_hintShown) Balloon(L.T("Arka planda çalışıyor. Kapatmak için simgeye sağ tıkla.", "Still running. Right-click the icon to exit."));
            _hintShown = true;
        }
        base.OnFormClosing(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            System.Net.NetworkInformation.NetworkChange.NetworkAddressChanged -= BackOnline;
            _sleep.Dispose();
            _tray?.Dispose();
        }
        base.Dispose(disposing);
    }

    [DllImport("user32.dll")] static extern nint GetSystemMenu(nint window, bool reset);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool AppendMenu(nint menu, int flags, nint id, string? text);
    [DllImport("user32.dll")] static extern bool DeleteMenu(nint menu, int id, int flags);
    [DllImport("user32.dll")] static extern bool DestroyIcon(nint icon);
    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int process);

    [ComImport, Guid("56FDF344-FD6D-11D0-958A-006097C9A090")] class TaskbarList;

    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("EA1AFB91-9E28-4B86-90E9-9E9F8A5EEFAF")]
    interface ITaskbarList3
    {
        void HrInit();
        void AddTab(nint w);
        void DeleteTab(nint w);
        void ActivateTab(nint w);
        void SetActiveAlt(nint w);
        void MarkFullscreenWindow(nint w, bool full);
        void SetProgressValue(nint w, ulong done, ulong total);
        void SetProgressState(nint w, int state);
        void RegisterTab(nint tab, nint w);
        void UnregisterTab(nint tab);
        void SetTabOrder(nint tab, nint before);
        void SetTabActive(nint tab, nint w, uint reserved);
        void ThumbBarAddButtons(nint w, uint count, nint buttons);
        void ThumbBarUpdateButtons(nint w, uint count, nint buttons);
        void ThumbBarSetImageList(nint w, nint list);
        void SetOverlayIcon(nint w, nint icon, [MarshalAs(UnmanagedType.LPWStr)] string? text);
    }
}
