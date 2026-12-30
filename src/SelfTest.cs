using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using WF = System.Windows.Forms;

namespace SoloTab;

// Runs with SOLOTAB_HOME set to an empty folder. "--net" also uses the real internet and the real ad blocker.
static class SelfTest
{
    static readonly StringBuilder Out = new();
    static int _failed;

    static void Check(bool ok, string what)
    {
        if (!ok) _failed++;
        Out.AppendLine((ok ? "ok   " : "FAIL ") + what);
    }

    public static int Run(string report, string[] more)
    {
        if (!Store.Testing || Directory.Exists(Store.Home) && Directory.EnumerateFileSystemEntries(Store.Home).Any())
        {
            File.WriteAllText(report, "SOLOTAB_HOME must name an empty folder.");
            return 2;
        }
        try
        {
            Rules();
            Files();
            Shortcuts();
            Window(more.Contains("--net"));
        }
        catch (Exception e) { Check(false, e.ToString()); }
        File.WriteAllText(report, Out.ToString());
        return _failed == 0 ? 0 : 1;
    }

    static void Rules()
    {
        Check(Links.Normalize("youtube.com") == "https://youtube.com/", "address without https");
        Check(Links.Normalize(" http://localhost:8080/a ") == "http://localhost:8080/a", "local address");
        Check(new[] { "", "merhaba", "javascript:alert(1)", "file:///c:/x", "https://a@b.com/", "ftp://x.com" }.All(x => Links.Normalize(x) == null), "bad addresses are refused");
        Check(Links.Owner("mail.google.com") == "google.com" && Links.Owner("www.a.com.tr") == "a.com.tr" && Links.Owner("x.github.io") == "x.github.io" && Links.Owner("127.0.0.1") == "127.0.0.1", "site owner");
        Check(Links.StaysInside("https://mail.google.com/", "https://drive.google.com/x") && !Links.StaysInside("https://mail.google.com/", "https://example.com/"), "own and foreign links");
        Check(Links.StaysInside("https://notion.so/", "https://accounts.google.com/o/oauth2/auth") && Links.StaysInside("https://notion.so/", "https://github.com/login/oauth/authorize?x=1"), "sign-in stays inside");
        Check(!Links.StaysInside("https://a.com/", "https://a.com.evil.net/") && !Links.StaysInside("https://a.github.io/", "https://b.github.io/"), "look-alike hosts are foreign");
        Check(Links.Unwrap("https://www.google.com/url?q=https%3A%2F%2Fexample.com%2Fa&sa=D") == "https://example.com/a" && Links.Unwrap("https://www.youtube.com/redirect?event=v&q=https%3A%2F%2Fexample.com") == "https://example.com/", "wrapped links");
        Check(Links.Unwrap("https://www.google.com/url?q=javascript:alert(1)").StartsWith("https://www.google.com/"), "wrapped scripts are ignored");
        Check(Links.Unread("(3) Inbox") == 3 && Links.Unread("[12+] x") == 12 && Links.Unread("Top (5)") == 0, "unread count");
        Check(Store.CleanName(" A/B: \"C\" . ") == "A B C" && Store.CleanName("con") == "con app" && Store.CleanName(new string('x', 200)).Length == 60, "names are valid file names");
        Check(!Store.IsId("..\\..\\x") && Store.Find("../../etc") == null, "ids cannot leave the folder");

        const string html = "<head><title>Inbox | Örnek</title><link rel='shortcut icon' href=/f.ico><link rel=\"apple-touch-icon\" sizes=\"180x180\" href=\"/t.png\"><link rel=icon type=image/svg+xml href=x.svg></head>";
        var icons = SiteInfo.Icons(html, new Uri("https://a.com/b/")).ToList();
        Check(SiteInfo.Title(html) is "Inbox" or "Örnek" && SiteInfo.Title("<meta property=\"og:site_name\" content=\"A &amp; B\"><title>x</title>") == "A & B", "site name");
        Check(icons.Count == 3 && icons[1].Item1.AbsoluteUri == "https://a.com/t.png" && icons[1].Item2 == 180, "icon links");
        var (name, more) = SiteInfo.ReadManifest("{\"name\":\"Long\",\"short_name\":\"S\",\"icons\":[{\"src\":\"i.png\",\"sizes\":\"192x192 512x512\"},{\"src\":\"m.png\",\"sizes\":\"512x512\",\"purpose\":\"maskable\"}]}", new Uri("https://a.com/x/m.json"));
        Check(name == "S" && more.Count == 1 && more[0].Item1.AbsolutePath == "/x/i.png" && more[0].Item2 == 512, "manifest");
        Check(SiteInfo.ReadManifest("[broken", new Uri("https://a.com")).Name == "" && SiteInfo.HostName("web.whatsapp.com") == "Whatsapp", "broken manifest, name from the address");
    }

    static Site Make(string name, string url)
    {
        var s = new Site { Name = name, Url = url };
        Directory.CreateDirectory(s.Folder);
        File.WriteAllBytes(s.IconPath, Pictures.Icon(Pictures.Letter(name)));
        Shell.Install();
        Store.Save(s);
        Shell.Register(s, null);
        return s;
    }

    static void Files()
    {
        var icon = Pictures.Icon(Pictures.Letter("Şeker"));
        using (var small = new Icon(new MemoryStream(icon), 16, 16)) Check(small.Width == 16 && Pictures.Decode(icon)?.PixelWidth == 256, "icon file has small and large pictures");
        Check(Pictures.Decode([1, 2, 3]) == null && Pictures.Decode([]) == null, "broken pictures are refused");

        Shell.Update();
        Check(!File.Exists(Shell.InstalledExe), "opening SoloTab without any programs installs nothing");
        var site = Make("Deneme Ş", "https://example.com/");
        string Link(string folder, string name) => Path.Combine(Store.Home, "links", folder, name + ".lnk");
        Check(Store.All().Count == 1 && Store.Find(site.Id)?.Name == "Deneme Ş", "site is stored");
        Check(File.Exists(Shell.InstalledExe) && Shell.ReadLink(Link("Programs", site.Name)) == "--app " + site.Id && File.Exists(Link("DesktopDirectory", site.Name)), "exe and shortcuts are in place");
        var bytes = File.ReadAllBytes(Shell.InstalledExe);
        File.WriteAllText(Shell.InstalledExe, "an older version");
        Shell.Update();
        Check(File.ReadAllBytes(Shell.InstalledExe).SequenceEqual(bytes) && !File.Exists(Shell.InstalledExe + ".new"), "opening a new version updates the installed copy");
        Check(Store.FreeName("deneme ş", "") == "deneme ş 2" && Store.FreeName("Deneme Ş", site.Id) == "Deneme Ş", "names do not clash");
        var changed = site.Copy();
        (changed.Name, changed.Desktop) = ("Yeni", false);
        Store.Save(changed);
        Shell.Register(changed, site);
        Check(!File.Exists(Link("Programs", site.Name)) && File.Exists(Link("Programs", "Yeni")) && !File.Exists(Link("DesktopDirectory", "Yeni")) && !File.Exists(Link("DesktopDirectory", site.Name)), "renaming moves the shortcuts");
        File.WriteAllText(Path.Combine(changed.Folder, "site.json"), "{broken");
        Check(Store.All().Count == 0, "a damaged site file is skipped");
        Check(Shell.Remove(changed).Result && !Directory.Exists(changed.Folder) && !File.Exists(Link("Programs", "Yeni")), "removing leaves nothing behind");
    }

    // Another program already has a shortcut with the name of the site.
    static void Shortcuts()
    {
        const string url = "https://example.com/";
        string Link(string folder, string name) => Path.Combine(Store.Home, "links", folder, name + ".lnk");
        string[] folders = ["DesktopDirectory", "Programs"];
        string Of(Site s) => string.Join(", ", folders.SelectMany(f => Directory.GetFiles(Path.GetDirectoryName(Link(f, ""))).Where(x => Shell.ReadLink(x) == "--app " + s.Id).Select(x => f[0] + ":" + Path.GetFileNameWithoutExtension(x)).OrderBy(x => x, StringComparer.Ordinal)));
        var other = Make("Başka", url);
        void Taken() { foreach (var f in folders) File.Copy(Link(f, "Başka"), Link(f, "Aynı"), true); }
        Taken();
        const string untouched = "D:Aynı, D:Başka, P:Aynı, P:Başka";

        var site = Make("Aynı", url);
        Check(Of(site) == "D:Aynı (SoloTab), P:Aynı (SoloTab)" && Of(other) == untouched, "a shortcut of another program is not replaced: " + Of(site));
        var changed = site.Copy();
        changed.Desktop = false;
        Shell.Register(changed, site);
        Check(Of(site) == "P:Aynı (SoloTab)" && Of(other) == untouched, "the desktop shortcut goes when it is turned off: " + Of(site));
        Shell.Register(site, changed);
        var renamed = site.Copy();
        renamed.Name = "Yeni ad";
        Shell.Register(renamed, site);
        Check(Of(site) == "D:Yeni ad, P:Yeni ad" && Of(other) == untouched, "renaming leaves no second shortcut: " + Of(site));
        Shell.Register(site, renamed);
        foreach (var f in folders) File.Delete(Link(f, "Aynı"));
        Shell.Register(site, site);
        Check(Of(site) == "D:Aynı, P:Aynı", "the plain name is used once it is free: " + Of(site));
        foreach (var f in folders) File.Copy(Link(f, "Başka"), Link(f, "Aynı (SoloTab)"));
        Shell.Register(site, site);
        Check(Of(site) == "D:Aynı, P:Aynı" && Of(other) == "D:Aynı (SoloTab), D:Başka, P:Aynı (SoloTab), P:Başka", "saving again changes nothing: " + Of(site));
        foreach (var f in folders) File.Delete(Link(f, "Aynı (SoloTab)"));
        Taken();
        Shell.Register(site, site);
        Check(Shell.Remove(site).Result && Of(site) == "" && Of(other) == untouched, "removing deletes only the site's own shortcuts: " + Of(site));
        Check(Shell.Remove(other).Result, "the other site is removed");
        foreach (var f in folders) File.Delete(Link(f, "Aynı"));
    }

    static void Window(bool net)
    {
        var port = 20000 + new Random().Next(20000);
        var home = $"http://localhost:{port}/";
        using var server = new HttpListener();
        server.Prefixes.Add(home);
        server.Start();
        var icon = Pictures.Icon(Pictures.Letter("T"));
        new Thread(() =>
        {
            while (true)
            {
                HttpListenerContext c;
                try { c = server.GetContext(); } catch (Exception) { return; }
                try
                {
                    var path = c.Request.Url.AbsolutePath;
                    var body = path == "/favicon.ico" ? icon : Encoding.UTF8.GetBytes(path switch
                    {
                        "/" => "<!doctype html><meta charset=utf-8><meta name=theme-color content='#123456'><title>(7) Test sitesi</title><body style='margin:0'><a href='https://example.com/x' style='display:block;height:100px'>out</a><a href='/two' style='display:block;height:100px'>in</a><a href='https://example.org/y' target=_blank style='display:block;height:100px'>tab</a><button style='display:block;height:100px;width:300px' onclick=\"window.p=window.open('/pop','p','width=400,height=400')\">pop</button>",
                        "/pop" => "<title>pop</title><script>opener.postMessage('hi','*');opener.got=1</script>",
                        _ => "<title>two</title>",
                    });
                    c.Response.ContentType = path == "/favicon.ico" ? "image/x-icon" : "text/html; charset=utf-8";
                    c.Response.OutputStream.Write(body, 0, body.Length);
                    c.Response.Close();
                }
                catch (Exception) { }
            }
        }) { IsBackground = true }.Start();

        var site = Make("Pencere", home);
        using var reader = new Reader();
        var outside = new List<string>();
        Browser.OpenOutside = outside.Add;
        Pump(async () =>
        {
            var (name, picture) = await SiteInfo.Fetch(home, reader);
            Check(name == "Test sitesi" && picture?.PixelWidth == 256, "name and icon come from the site: " + name);

            var w = Open(site);
            await w.Ready;
            await Until(() => w.UnreadCount == 7 && w.BarColor.B == 0x56);
            Check(w.UnreadCount == 7 && w.Text == "(7) Test sitesi", "title and unread badge");
            Check(w.BarColor.ToArgb() == Color.FromArgb(0x12, 0x34, 0x56).ToArgb(), "title bar takes the site's colour");
            await Click(w, 50);
            await Until(() => outside.Count > 0);
            Check(outside.SequenceEqual(["https://example.com/x"]) && w.View.Source.AbsoluteUri == home, "foreign link opens outside, the site stays");
            await Click(w, 250);
            await Until(() => outside.Count > 1);
            Check(outside.LastOrDefault() == "https://example.org/y", "foreign new tab opens outside");
            await Click(w, 350);
            await Until(() => WF.Application.OpenForms.Count == 2);
            string got = "";
            for (var i = 0; i < 40 && got != "1"; i++) { await Task.Delay(100); got = await w.View.CoreWebView2.ExecuteScriptAsync("window.got"); }
            Check(WF.Application.OpenForms.Count == 2 && got == "1", "sign-in window opens and can talk to the page");
            foreach (var f in WF.Application.OpenForms.Cast<WF.Form>().Where(f => f != w).ToList()) f.Close();
            await Click(w, 150);
            await Until(() => w.View.Source.AbsolutePath == "/two");
            Check(w.View.Source.AbsolutePath == "/two" && outside.Count == 2, "own link stays inside");
            await w.View.CoreWebView2.ExecuteScriptAsync("localStorage.x='kept'");
            w.View.ZoomFactor = 1.25;
            w.Bounds = new Rectangle(w.Left, w.Top, 900, 700);
            await Task.Delay(300);
            w.Close();

            var again = Open(site);
            await again.Ready;
            await Until(() => again.UnreadCount == 7);
            Check(Math.Abs(again.View.ZoomFactor - 1.25) < 0.01 && again.Width == 900 && again.Height == 700, "size and zoom are remembered");
            Check(await again.View.CoreWebView2.ExecuteScriptAsync("localStorage.x") == "\"kept\"", "site data is kept");
            var other = Make("Diğer hesap", home);
            var second = Open(other);
            await second.Ready;
            await Until(() => second.UnreadCount == 7);
            Check(await second.View.CoreWebView2.ExecuteScriptAsync("String(localStorage.x)") == "\"undefined\"", "the same site twice keeps separate data");
            var code = await again.View.CoreWebView2.ExecuteScriptAsync("(()=>{const c=document.createElement('canvas');c.width=c.height=64;c.getContext('2d').fillRect(0,0,8,8);return c.toDataURL('image/webp').split(',')[1]})()");
            var webp = await reader.Picture(Convert.FromBase64String(code.Trim('"')));
            var pixel = new byte[4];
            webp?.CopyPixels(new System.Windows.Int32Rect(40, 40, 1, 1), pixel, 4, 0);
            Check(webp?.PixelWidth == 64 && webp.Format == System.Windows.Media.PixelFormats.Bgra32 && pixel[3] == 0, "webp pictures keep their transparency");
            Check(again.View.CoreWebView2.BrowserProcessId == second.View.CoreWebView2.BrowserProcessId, "sites share one web engine");
            again.Close();
            second.Close();
            await Task.Delay(500);
            Check(await Shell.Remove(other), "a site can be removed right after closing");
            // Until the engine stops, a deleted profile exists only as "being deleted" and cannot be opened.
            var back = Make("Yine", home);
            back.Id = other.Id;
            var third = Open(back);
            var gone = "";
            try { await third.Ready; }
            catch (System.Runtime.InteropServices.COMException e) { gone = e.HResult.ToString("X"); }
            Check(gone == "8007012F", "the data of a removed site is deleted from the engine " + gone);
            third.Close();

            SiteWindow.SleepAfter = 300;
            var sleepy = Make("Uykulu", home + "two");
            sleepy.Sleep = site.Sleep = true;
            var tired = Open(sleepy);
            var busy = Open(site); // shows an unread count
            await tired.Ready;
            await busy.Ready;
            await Until(() => tired.Text == "two" && busy.UnreadCount == 7);
            await tired.View.CoreWebView2.ExecuteScriptAsync("window.x='kept'");
            tired.WindowState = busy.WindowState = WF.FormWindowState.Minimized;
            await Until(() => tired.Asleep);
            await Task.Delay(700);
            Check(tired.Asleep, "a minimised site falls asleep");
            Check(!busy.Asleep, "a site with an unread count stays awake");
            tired.Reveal();
            await Until(() => !tired.Asleep);
            Check(!tired.Asleep && await tired.View.CoreWebView2.ExecuteScriptAsync("window.x") == "\"kept\"", "it wakes up where it was");
            await tired.View.CoreWebView2.Profile.SetPermissionStateAsync(Microsoft.Web.WebView2.Core.CoreWebView2PermissionKind.Notifications, home, Microsoft.Web.WebView2.Core.CoreWebView2PermissionState.Allow);
            tired.WindowState = WF.FormWindowState.Minimized;
            await Task.Delay(1500);
            Check(!tired.Asleep, "a site that may send notifications stays awake");
            tired.Close();
            busy.Close();
            var svg = await reader.Convert(Encoding.UTF8.GetBytes("<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 10 10'><rect width='10' height='10' fill='red'/></svg>"));
            Check(svg?.PixelWidth == 256 && await reader.Convert([1, 2, 3]) == null, "svg icons are converted");
            if (net) await Net(reader);
        });
    }

    static async Task Net(Reader reader)
    {
        foreach (var (url, want) in new[] { ("https://www.youtube.com/", "YouTube"), ("https://github.com/", "GitHub"), ("https://web.whatsapp.com/", "WhatsApp"), ("https://open.spotify.com/", "Spotify"), ("https://chatgpt.com/", "ChatGPT"), ("https://mail.google.com/", "Gmail"), ("https://www.instagram.com/", "Instagram"), ("https://www.hepsiburada.com/", "Hepsiburada") })
        {
            var (name, picture) = await SiteInfo.Fetch(url, reader);
            Out.AppendLine($"info {url} -> \"{name}\" {(picture == null ? "no icon" : picture.PixelWidth + " px")}{(name.IndexOf(want, StringComparison.OrdinalIgnoreCase) < 0 ? "  (expected " + want + ")" : "")}");
        }
        await AdBlock.Update();
        Check(AdBlock.Folder != null, "ad blocker is downloaded and verified");
        var site = Make("Engel", "https://example.com/");
        foreach (var block in new[] { false, true, false })
        {
            site.BlockAds = block; // the same site, so turning it off again is tested too
            var w = Open(site);
            await w.Ready;
            await Until(() => w.Text.Contains("Example"));
            await w.View.CoreWebView2.ExecuteScriptAsync("window.r=[];for(const u of ['https://static.criteo.net/js/ld/publishertag.js','https://static.ads-twitter.com/uwt.js','https://cdn.jsdelivr.net/npm/jquery@3.7.1/dist/jquery.min.js']){const s=document.createElement('script');s.src=u;s.onload=()=>r.push(1);s.onerror=()=>r.push(0);document.head.append(s)}");
            var r = "";
            for (var i = 0; i < 80 && r.Count(c => c == ',') < 2; i++) { await Task.Delay(100); r = await w.View.CoreWebView2.ExecuteScriptAsync("r"); }
            Check(r.Count(c => c == '1') == (block ? 1 : 3), (block ? "ads are blocked, other files load " : "without the blocker everything loads ") + r);
            w.Close();
        }
    }

    static SiteWindow Open(Site site)
    {
        var w = SiteWindow.Create(site);
        w.ShowInTaskbar = false;
        w.Show();
        return w;
    }

    static async Task Click(Browser w, int y)
    {
        foreach (var type in new[] { "mousePressed", "mouseReleased" })
            await w.View.CoreWebView2.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent", $"{{\"type\":\"{type}\",\"x\":60,\"y\":{y},\"button\":\"left\",\"clickCount\":1}}");
        await Task.Delay(200);
    }

    static async Task Until(Func<bool> done)
    {
        for (var i = 0; i < 100 && !done(); i++) await Task.Delay(100);
    }

    static void Pump(Func<Task> work)
    {
        WF.Application.EnableVisualStyles();
        var context = new WF.ApplicationContext();
        var start = new WF.Timer { Interval = 1, Enabled = true };
        start.Tick += async (_, _) =>
        {
            start.Stop();
            try { await work(); }
            catch (Exception e) { Check(false, e.ToString()); }
            context.ExitThread();
        };
        WF.Application.Run(context);
    }

    // Pictures of the manager for the README. Uses the network for names and icons.
    public static int Shots(string folder)
    {
        L.Turkish = Environment.GetEnvironmentVariable("SOLOTAB_LANG") != "en";
        var app = new System.Windows.Application();
        var m = new Manager { ShowInTaskbar = false };
        void Save(string name)
        {
            m.UpdateLayout();
            var page = (System.Windows.FrameworkElement)m.Content;
            var (w, h) = (page.ActualWidth + page.Margin.Left + page.Margin.Right, page.ActualHeight + page.Margin.Top + page.Margin.Bottom);
            var v = new System.Windows.Media.DrawingVisual();
            using (var dc = v.RenderOpen())
            {
                dc.DrawRectangle(Theme.Bg, null, new System.Windows.Rect(0, 0, w, h));
                dc.DrawRectangle(new System.Windows.Media.VisualBrush(page) { Stretch = System.Windows.Media.Stretch.None, ViewboxUnits = System.Windows.Media.BrushMappingMode.Absolute, Viewbox = new System.Windows.Rect(0, 0, w, h) }, null, new System.Windows.Rect(0, 0, w, h));
            }
            var b = new RenderTargetBitmap((int)(w * 1.5), (int)(h * 1.5), 144, 144, System.Windows.Media.PixelFormats.Pbgra32);
            b.Render(v);
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(b));
            using var f = File.Create(Path.Combine(folder, name + ".png"));
            png.Save(f);
        }
        m.Loaded += async (_, _) =>
        {
            await Task.Delay(500);
            Save("empty");
            foreach (var url in new[] { "https://www.youtube.com/", "https://web.whatsapp.com/", "https://github.com/", "https://open.spotify.com/", "https://chatgpt.com/", "https://mail.google.com/" })
            {
                await m.Prepare(url);
                if (url.Contains("whatsapp")) { await Task.Delay(300); Save("new"); }
                await m.SaveSite();
            }
            await Task.Delay(300);
            Save("list");
            m.EditFirst();
            await Task.Delay(300);
            Save("edit");
            app.Shutdown();
        };
        app.Run(m);
        return 0;
    }
}
