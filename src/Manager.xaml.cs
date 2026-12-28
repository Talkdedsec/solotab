using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace SoloTab;

sealed partial class Manager : Window
{
    readonly CheckBox Ads, Outside, Keep, Sleeps, Startup, DesktopBox;
    readonly List<(Site Site, FrameworkElement Card, UIElement Dot)> _cards = [];
    Site? _editing;
    bool _isNew, _confirmRemove, _busy;
    Reader? _reader;
    BitmapSource? _picture; // chosen or fetched, not saved yet

    static readonly (string Name, string Url, string Colour)[] Suggestions =
        [("WhatsApp", "web.whatsapp.com", "#128C4B"), ("YouTube", "youtube.com", "#D9142E"), ("ChatGPT", "chatgpt.com", "#4A4A4A"), ("Gmail", "mail.google.com", "#C5372C"), ("Spotify", "open.spotify.com", "#148A3E"), ("Instagram", "instagram.com", "#B02A86")];

    // A switch with a line below it that says what it does.
    CheckBox Switch()
    {
        var note = new TextBlock { Style = (Style)FindResource("Small"), Margin = new Thickness(0, 1, 0, 0) };
        var box = new CheckBox { Content = new StackPanel { Margin = new Thickness(0, 0, 14, 0), Children = { new TextBlock(), note } }, Margin = new Thickness(0, 12, 0, 0) };
        Switches.Children.Add(box);
        return box;
    }

    static void Describe(CheckBox box, string label, string note)
    {
        var lines = ((StackPanel)box.Content).Children;
        (((TextBlock)lines[0]).Text, ((TextBlock)lines[1]).Text) = (label, note);
        AutomationProperties.SetName(box, label);
        AutomationProperties.SetHelpText(box, note);
    }

    public Manager()
    {
        InitializeComponent();
        (Ads, Outside, Keep, Sleeps, Startup, DesktopBox) = (Switch(), Switch(), Switch(), Switch(), Switch(), Switch());
        Icon = BitmapFrame.Create(Libraries.Open("solotab.ico")!, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        foreach (var (name, url, colour) in Suggestions)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Children =
            {
                new Image { Source = Pictures.Letter(name, colour), Width = 36, Height = 36 },
                new TextBlock { Text = name, Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center },
            } };
            RenderOptions.SetBitmapScalingMode(row, BitmapScalingMode.HighQuality);
            var b = new Button { Content = row, Style = (Style)FindResource("Card"), Background = Theme.Surface, Padding = new Thickness(14, 12, 14, 12), Margin = new Thickness(6) };
            AutomationProperties.SetName(b, name);
            b.Click += (_, _) => { Address.Text = url; Add(this, new RoutedEventArgs()); };
            Ideas.Children.Add(b);
        }
        Texts();
        Refresh();
        Loaded += (_, _) => Address.Focus();
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape && _editing != null && !_busy) Close(null); };
        Closed += (_, _) => _reader?.Dispose();
        SourceInitialized += (_, _) =>
        {
            var on = 1;
            var handle = new System.Windows.Interop.WindowInteropHelper(this).Handle;
            DwmSetWindowAttribute(handle, 20, ref on, 4);
            on = 0x121212;
            DwmSetWindowAttribute(handle, 35, ref on, 4); // the title bar melts into the window (Windows 11)
        };
        var watch = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        watch.Tick += (_, _) => { if (WindowState != WindowState.Minimized) ShowOpen(); };
        watch.Start();
    }

    void Texts()
    {
        Address.Tag = L.T("Site adresi yaz ya da programlarında ara", "Type a site address or search your programs");
        AutomationProperties.SetName(Address, L.T("Site adresi", "Site address"));
        AddButton.Content = L.T("Ekle", "Add");
        LanguageButton.Content = L.T("English", "Türkçe");
        EmptyTitle.Text = L.T("Sevdiğin siteyi programa çevir", "Turn a site you love into a program");
        EmptyText.Text = L.T("Adresini yukarıya yaz ya da buradan seç. Kendi penceresi, simgesi ve Başlat menüsünde yeri olur.",
            "Type its address above or pick one here. It gets its own window, its own icon and a place in the Start menu.");
        PictureButton.Content = L.T("Resmi değiştir", "Change picture");
        NameLabel.Text = L.T("Ad", "Name");
        UrlLabel.Text = L.T("Adres", "Address");
        AutomationProperties.SetName(NameBox, NameLabel.Text);
        AutomationProperties.SetName(UrlBox, UrlLabel.Text);
        Describe(Ads, L.T("Reklamları engelle", "Block ads"), L.T("uBlock Origin Lite indirilir (9 MB)", "Downloads uBlock Origin Lite (9 MB)"));
        Describe(Outside, L.T("Başka siteleri tarayıcıda aç", "Open other sites in the browser"), L.T("Bu pencerede yalnız bu site kalır", "Only this site stays in the window"));
        Describe(Keep, L.T("Kapatınca arka planda çalışsın", "Keep running when closed"), L.T("Saatin yanındaki simgeden açılır", "Opens from the icon next to the clock"));
        Describe(Sleeps, L.T("Küçültünce uyusun", "Sleep when minimised"), L.T("Bildirim gönderen siteler uyumaz", "Sites with notifications stay awake"));
        Describe(Startup, L.T("Windows ile başlat", "Start with Windows"), L.T("Bilgisayar açılınca hazır olur", "Ready when the computer starts"));
        Describe(DesktopBox, L.T("Masaüstüne kısayol koy", "Shortcut on the desktop"), L.T("Başlat menüsünde her zaman bulunur", "It is always in the Start menu"));
        CancelButton.Content = L.T("Vazgeç", "Cancel");
        SheetTexts();
    }

    void SheetTexts()
    {
        SaveButton.Content = _isNew ? L.T("Programı oluştur", "Create program") : L.T("Kaydet", "Save");
        RemoveButton.Content = _confirmRemove ? L.T("Evet, oturumla birlikte sil", "Yes, remove with its sign-in") : L.T("Sil", "Remove");
        RemoveButton.Visibility = _isNew ? Visibility.Collapsed : Visibility.Visible;
    }

    void Say(string text, bool problem = false) => (Status.Text, Status.Foreground) = (text, problem ? Theme.Hot : Theme.Muted);

    void Busy(bool busy)
    {
        _busy = busy;
        AddButton.IsEnabled = SaveButton.IsEnabled = RemoveButton.IsEnabled = CancelButton.IsEnabled = Tiles.IsEnabled = Ideas.IsEnabled = !busy;
        Cursor = busy ? Cursors.AppStarting : null;
    }

    static BitmapSource? Load(string icon)
    {
        try { return File.Exists(icon) ? Pictures.Decode(File.ReadAllBytes(icon)) : null; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    // As it will look in the icon file.
    static BitmapSource? Preview(BitmapSource? picture) => picture == null ? null : Pictures.Decode(Pictures.Icon(picture));

    public void Refresh()
    {
        Tiles.Children.Clear();
        _cards.Clear();
        foreach (var site in Store.All()) Tiles.Children.Add(Card(site));
        ShowOpen();
        Filter(this, null);
    }

    UIElement Card(Site site)
    {
        var picture = Load(site.IconPath) ?? Pictures.Letter(site.Name);
        var tint = Pictures.Tint(picture);
        var image = new Image { Source = picture, Width = 64, Height = 64, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 18), Clip = new RectangleGeometry(new Rect(0, 0, 64, 64), 14, 14) };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
        var face = new StackPanel { Children =
        {
            image,
            new TextBlock { Text = site.Name, FontSize = 16, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis },
            new TextBlock { Text = Links.Short(site.Url), Style = (Style)FindResource("Small"), TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 2, 0, 0) },
        } };
        var glow = new RadialGradientBrush(Color.FromArgb(0x4D, tint.R, tint.G, tint.B), Color.FromArgb(0, tint.R, tint.G, tint.B)) { Center = new Point(0.2, 0.1), GradientOrigin = new Point(0.2, 0.1), RadiusX = 1.1, RadiusY = 0.9 };
        var open = new Button { Content = face, Style = (Style)FindResource("Card"), Background = glow, Padding = new Thickness(18, 18, 18, 16) };
        AutomationProperties.SetName(open, L.T($"{site.Name} programını aç", $"Open {site.Name}"));
        open.Click += (_, _) => Launch(site);
        open.MouseRightButtonUp += (_, _) => { if (!_busy) Edit(site, isNew: false, null); };
        var edit = new Button { Content = new TextBlock { Text = "\uE713", FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 16 }, Padding = new Thickness(9), Background = Brushes.Transparent, Foreground = Theme.Muted, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(8), ToolTip = L.T("Ayarlar", "Settings") };
        AutomationProperties.SetName(edit, L.T($"{site.Name} ayarları", $"{site.Name} settings"));
        edit.Click += (_, _) => Edit(site, isNew: false, null);
        var dot = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 58, 18, 0), IsHitTestVisible = false, Visibility = Visibility.Collapsed, Children =
        {
            new System.Windows.Shapes.Ellipse { Width = 8, Height = 8, Fill = Theme.Accent, VerticalAlignment = VerticalAlignment.Center },
            new TextBlock { Text = L.T("Açık", "Open"), FontSize = 13, Margin = new Thickness(6, 0, 0, 1) },
        } };
        var card = new Grid { Width = 188, Margin = new Thickness(7), Children = { new Border { Background = Theme.Surface, CornerRadius = new CornerRadius(14) }, open, edit, dot } };
        _cards.Add((site, card, dot));
        return card;
    }

    void ShowOpen()
    {
        foreach (var (site, _, dot) in _cards) dot.Visibility = Shell.IsOpen(site) ? Visibility.Visible : Visibility.Collapsed;
    }

    bool Matches(Site site) => (site.Name + " " + Links.Short(site.Url)).IndexOf(Address.Text.Trim(), StringComparison.CurrentCultureIgnoreCase) >= 0;

    // The address box also searches. An address that matches nothing leaves the list alone.
    void Filter(object sender, TextChangedEventArgs? e)
    {
        if (Heading == null) return; // still loading
        var any = _cards.Any(c => Matches(c.Site));
        foreach (var (site, card, _) in _cards) card.Visibility = !any || Matches(site) ? Visibility.Visible : Visibility.Collapsed;
        Heading.Text = _cards.Count == 0 ? "" : L.T("Programların", "Your programs");
        Empty.Visibility = _cards.Count == 0 && _editing == null ? Visibility.Visible : Visibility.Collapsed;
    }

    // A link dragged here from the browser.
    static string? Link(DragEventArgs e) => e.Data.GetData(DataFormats.UnicodeText) is string text ? Links.Normalize(text) : null;

    void Dragged(object sender, DragEventArgs e)
    {
        e.Effects = !_busy && Link(e) != null ? DragDropEffects.Copy | DragDropEffects.Link : DragDropEffects.None;
        e.Handled = true;
    }

    async void Dropped(object sender, DragEventArgs e)
    {
        if (!_busy && Link(e) is { } url) await Prepare(url);
    }

    void Launch(Site site)
    {
        try { Shell.Launch(site); }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or IOException) { Say(e.Message, true); }
    }

    void Edit(Site site, bool isNew, BitmapSource? picture)
    {
        (_editing, _isNew, _picture, _confirmRemove) = (site, isNew, picture, false);
        Picture.Source = Preview(picture) ?? Load(site.IconPath) ?? Pictures.Letter(site.Name);
        (NameBox.Text, UrlBox.Text) = (site.Name, site.Url);
        (Ads.IsChecked, Outside.IsChecked, Keep.IsChecked, Sleeps.IsChecked, Startup.IsChecked, DesktopBox.IsChecked) = (site.BlockAds, site.LinksOutside, site.KeepRunning, site.Sleep, site.Startup, site.Desktop);
        SheetTexts();
        Sheet.Visibility = Visibility.Visible;
        Empty.Visibility = Visibility.Collapsed;
        NameBox.Focus();
        NameBox.SelectAll();
    }

    public void EditSite(string id)
    {
        if (!_busy && Store.Find(id) is { } site) Edit(site, isNew: false, null);
    }

    public void EditFirst() => Edit(Store.All()[0], isNew: false, null); // for the pictures

    void Close(string? message)
    {
        (_editing, _picture) = (null, null);
        Sheet.Visibility = Visibility.Collapsed;
        Say(message ?? "");
        Refresh();
    }

    void AddressKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) Add(sender, e);
    }

    async void Add(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        if (Links.Normalize(Address.Text) is not { } url)
        {
            if (Address.Text.Trim() != "" && _cards.FirstOrDefault(c => Matches(c.Site)).Site is { } found)
            {
                Launch(found);
                Address.Text = "";
                return;
            }
            Say(L.T("Bu bir site adresine benzemiyor. Örnek: youtube.com", "That does not look like a site address. Example: youtube.com"), true);
            return;
        }
        await Prepare(url);
    }

    public async Task Prepare(string url)
    {
        Busy(true);
        Say(L.T("Sitenin adı ve simgesi alınıyor…", "Getting the site's name and icon…"));
        try
        {
            var (name, picture) = await SiteInfo.Fetch(url, _reader ??= new Reader());
            var site = new Site { Name = Store.FreeName(name, ""), Url = url };
            Edit(site, isNew: true, picture ?? Pictures.Letter(name));
            Address.Text = "";
            Say(picture == null ? L.T("Sitenin simgesi alınamadı, yerine harf kondu. İstersen resmi değiştir.", "The site's icon could not be fetched, so it got a letter. You can change the picture.") : "");
        }
        finally { Busy(false); }
    }

    async void Save(object sender, RoutedEventArgs e)
    {
        if (!_busy) await SaveSite();
    }

    public async Task SaveSite()
    {
        if (_editing is not { } old) return;
        var (name, url) = (Store.CleanName(NameBox.Text), Links.Normalize(UrlBox.Text));
        if (name == "" || url == null)
        {
            Say(name == "" ? L.T("Bir ad yaz.", "Type a name.") : L.T("Adres geçerli değil.", "The address is not valid."), true);
            return;
        }
        var site = old.Copy();
        (site.Name, site.Url) = (Store.FreeName(name, site.Id), url);
        (site.BlockAds, site.LinksOutside, site.KeepRunning, site.Sleep, site.Startup, site.Desktop) = (Ads.IsChecked == true, Outside.IsChecked == true, Keep.IsChecked == true, Sleeps.IsChecked == true, Startup.IsChecked == true, DesktopBox.IsChecked == true);
        Busy(true);
        try
        {
            if (site.BlockAds && AdBlock.Folder == null)
            {
                Say(L.T("Reklam engelleyici indiriliyor…", "Downloading the ad blocker…"));
                try { await AdBlock.Update(); }
                catch (Exception x)
                {
                    Ads.IsChecked = false;
                    Say(L.T("Reklam engelleyici indirilemedi, ayarı kapattım. Yeniden kaydedebilirsin. ", "The ad blocker could not be downloaded, so it was turned off. You can save again. ") + x.Message, true);
                    return;
                }
            }
            Directory.CreateDirectory(site.Folder);
            if (_picture != null || !File.Exists(site.IconPath)) File.WriteAllBytes(site.IconPath, Pictures.Icon(_picture ?? Pictures.Letter(site.Name)));
            Shell.Install();
            Store.Save(site);
            Shell.Register(site, _isNew ? null : old);
            var isNew = _isNew;
            Close(isNew ? L.T($"{site.Name} hazır. Başlat menüsünden de açabilirsin.", $"{site.Name} is ready. You can also open it from the Start menu.")
                : L.T("Kaydedildi. Program açıksa değişiklikler yeniden açınca geçerli olur.", "Saved. If the program is open, changes apply the next time it starts."));
            if (isNew && !Store.Testing) Launch(site);
        }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException or System.ComponentModel.Win32Exception) { Say(x.Message, true); }
        finally { Busy(false); }
    }

    async void Remove(object sender, RoutedEventArgs e)
    {
        if (_editing is not { } site || _busy) return;
        if (!_confirmRemove)
        {
            _confirmRemove = true;
            SheetTexts();
            return;
        }
        Busy(true);
        try
        {
            var clean = await Shell.Remove(site);
            Close(clean ? L.T($"{site.Name} silindi.", $"{site.Name} was removed.") : L.T($"{site.Name} silindi. Kalan dosyalar sonra temizlenecek.", $"{site.Name} was removed. Leftover files will be cleaned up later."));
        }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException) { Say(x.Message, true); }
        finally { Busy(false); }
    }

    void Cancel(object sender, RoutedEventArgs e) => Close(null);

    async void ChangePicture(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = L.T("Resim", "Picture") + "|*.png;*.jpg;*.jpeg;*.ico;*.bmp;*.gif;*.webp" };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            if (new FileInfo(dialog.FileName).Length < 20 << 20 && await (_reader ??= new Reader()).Picture(File.ReadAllBytes(dialog.FileName)) is { } p && _editing != null) (_picture, Picture.Source) = (p, Preview(p));
            else Say(L.T("Bu resim açılamadı.", "That picture could not be opened."), true);
        }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException) { Say(x.Message, true); }
    }

    void SwitchLanguage(object sender, RoutedEventArgs e)
    {
        try { Store.SaveLanguage(!L.Turkish); }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException) { Say(x.Message, true); }
        Texts();
        Refresh();
    }

    void OpenLink(object sender, RoutedEventArgs e) => Shell.OpenOutside((string)((Button)sender).Tag);

    [System.Runtime.InteropServices.DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(nint window, int attribute, ref int value, int size);
}
