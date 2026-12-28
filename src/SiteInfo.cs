using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;

namespace SoloTab;

// Asks the site itself for its name and picture. No third-party service learns which site was added.
static class SiteInfo
{
    static readonly HttpClient Http = Client();

    static HttpClient Client()
    {
        var c = new HttpClient(new HttpClientHandler { AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate }) { Timeout = TimeSpan.FromSeconds(8) };
        c.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/140.0.0.0 Safari/537.36 Edg/140.0.0.0");
        c.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "text/html,application/xhtml+xml,image/*,*/*;q=0.8");
        c.DefaultRequestHeaders.TryAddWithoutValidation("Accept-Language", L.T("tr,en;q=0.8", "en"));
        return c;
    }

    // Asks plainly first, which is quick. The invisible browser comes in only when that was not enough.
    public static async Task<(string Name, BitmapSource? Picture)> Fetch(string url, Reader reader)
    {
        var start = new Uri(url);
        var (name, best) = ("", (BitmapSource?)null);
        try
        {
            var (bytes, page, charset) = await Get(start, 3 << 20);
            (name, best) = await Look(Decode(bytes, charset), start, page, reader);
        }
        catch (Exception e) when (Expected(e)) { }
        if ((name == "" || best == null || best.PixelWidth < 64) && await reader.Read(url) is { } seen)
        {
            var (n, p) = await Look(seen.Html, start, seen.Page, reader);
            if (name == "") name = n;
            if (p != null && (best == null || p.PixelWidth > best.PixelWidth)) best = p;
        }
        return (Store.CleanName(name == "" ? HostName(start.Host) : name), best);
    }

    static async Task<(string Name, BitmapSource? Picture)> Look(string html, Uri start, Uri page, Reader reader)
    {
        var name = "";
        var icons = new List<(Uri Address, int Size)>();
        // Sent on to a sign-in page of another host: its picture is not the picture of the site.
        var elsewhere = !string.Equals(start.Host, page.Host, StringComparison.OrdinalIgnoreCase) && Links.IsSignIn(page);
        if (!elsewhere)
        {
            icons.AddRange(Icons(html, page));
            if (Manifest(html, page) is { } address)
                try
                {
                    var (json, from, _) = await Get(address, 1 << 20);
                    (name, var more) = ReadManifest(Encoding.UTF8.GetString(json), from);
                    icons.AddRange(more);
                }
                catch (Exception e) when (Expected(e)) { }
            page = page.Host == "" ? start : page;
        }
        else page = start;
        icons.Add((new Uri(page, "/apple-touch-icon.png"), 170));
        icons.Add((new Uri(page, "/favicon.ico"), 32));
        if (name == "") name = Title(html);

        BitmapSource? best = null;
        foreach (var (address, _) in icons.GroupBy(i => i.Address).Select(g => g.First()).OrderByDescending(i => Math.Min(i.Size, 256)).Take(6))
        {
            try
            {
                var (bytes, _, _) = await Get(address, 4 << 20);
                if (await reader.Picture(bytes) is { } p && (best == null || p.PixelWidth > best.PixelWidth)) best = p;
            }
            catch (Exception e) when (Expected(e)) { }
            if (best?.PixelWidth >= 128) break;
        }
        return (name, best);
    }

    static bool Expected(Exception e) => e is HttpRequestException or TaskCanceledException or IOException or UriFormatException or InvalidOperationException or NotSupportedException;

    static async Task<(byte[] Bytes, Uri Final, string? Charset)> Get(Uri address, int limit)
    {
        if (!Links.IsWeb(address)) throw new NotSupportedException();
        using var r = await Http.GetAsync(address, HttpCompletionOption.ResponseHeadersRead);
        r.EnsureSuccessStatusCode();
        using var s = await r.Content.ReadAsStreamAsync();
        using var m = new MemoryStream();
        var buffer = new byte[32768];
        for (int n; (n = await s.ReadAsync(buffer, 0, buffer.Length)) > 0;)
        {
            m.Write(buffer, 0, n);
            if (m.Length > limit) break;
        }
        return (m.ToArray(), r.RequestMessage.RequestUri, r.Content.Headers.ContentType?.CharSet);
    }

    static string Decode(byte[] bytes, string? charset)
    {
        charset ??= Regex.Match(Encoding.ASCII.GetString(bytes, 0, Math.Min(bytes.Length, 2048)), @"charset=[""']?([\w-]+)", RegexOptions.IgnoreCase).Groups[1].Value;
        try { return Encoding.GetEncoding(charset.Trim('"', '\'')).GetString(bytes); }
        catch (ArgumentException) { return Encoding.UTF8.GetString(bytes); }
    }

    static IEnumerable<Dictionary<string, string>> Tags(string html, string tag) =>
        Regex.Matches(html, $@"<{tag}\b((?:[^>""']|""[^""]*""|'[^']*')*)>", RegexOptions.IgnoreCase, TimeSpan.FromSeconds(2)).Cast<Match>().Select(m =>
            Regex.Matches(m.Groups[1].Value, @"([\w:-]+)\s*=\s*(?:""([^""]*)""|'([^']*)'|([^\s""'>]+))").Cast<Match>()
                .GroupBy(a => a.Groups[1].Value.ToLowerInvariant())
                .ToDictionary(g => g.Key, g => WebUtility.HtmlDecode(g.First().Groups[2].Value + g.First().Groups[3].Value + g.First().Groups[4].Value)));

    static string Of(Dictionary<string, string> tag, string key) => tag.TryGetValue(key, out var v) ? v.Trim() : "";

    static int Size(string sizes) => Regex.Matches(sizes, @"(\d+)x\d+", RegexOptions.IgnoreCase).Cast<Match>().Select(m => int.TryParse(m.Groups[1].Value, out var n) ? n : 0).DefaultIfEmpty(0).Max();

    public static IEnumerable<(Uri, int)> Icons(string html, Uri page)
    {
        foreach (var t in Tags(html, "link"))
        {
            var rel = Of(t, "rel").ToLowerInvariant().Split(' ');
            var apple = rel.Any(r => r.StartsWith("apple-touch-icon"));
            if (!apple && !rel.Contains("icon") || Of(t, "href") is "" || !Uri.TryCreate(page, Of(t, "href"), out var u) || !Links.IsWeb(u)) continue;
            yield return (u, Size(Of(t, "sizes")) is > 0 and var n ? n : apple ? 180 : u.AbsolutePath.EndsWith(".svg", StringComparison.OrdinalIgnoreCase) ? 100 : 48);
        }
    }

    static Uri? Manifest(string html, Uri page) =>
        Tags(html, "link").FirstOrDefault(t => Of(t, "rel").ToLowerInvariant() == "manifest") is { } t && Uri.TryCreate(page, Of(t, "href"), out var u) && Links.IsWeb(u) ? u : null;

    public static (string Name, List<(Uri, int)> Icons) ReadManifest(string json, Uri from)
    {
        var icons = new List<(Uri, int)>();
        if (Store.Parse(json) is not Dictionary<string, object> m) return ("", icons);
        string Text(IDictionary<string, object> d, string key) => d.TryGetValue(key, out var v) ? v as string ?? "" : "";
        if (m.TryGetValue("icons", out var list) && list is object[] all)
            foreach (var i in all.OfType<Dictionary<string, object>>())
                if (Text(i, "purpose") is not ("maskable" or "monochrome") && Uri.TryCreate(from, Text(i, "src"), out var u) && Links.IsWeb(u))
                    icons.Add((u, Size(Text(i, "sizes"))));
        return (Text(m, "short_name") is { Length: > 0 } s ? s : Text(m, "name"), icons);
    }

    public static string Title(string html)
    {
        var meta = Tags(html, "meta").ToList();
        foreach (var key in new[] { "application-name", "apple-mobile-web-app-title", "og:site_name" })
            if (meta.FirstOrDefault(t => Of(t, "name") == key || Of(t, "property") == key) is { } t && Of(t, "content") is { Length: > 0 } name) return name;
        var title = WebUtility.HtmlDecode(Regex.Match(html, @"<title[^>]*>([^<]*)", RegexOptions.IgnoreCase).Groups[1].Value).Trim();
        title = Regex.Replace(title, @"^[(\[]\d+\+?[)\]]\s*", ""); // unread count
        // "Inbox | Service" and "Service - slogan" say more than a name; the shortest part is nearly always the name.
        return Regex.Split(title, @"\s+[|–—·-]\s+|:\s+").Where(p => p.Trim().Length > 1).OrderBy(p => p.Length).FirstOrDefault()?.Trim() ?? "";
    }

    public static string HostName(string host)
    {
        var name = Links.Owner(host).Split('.')[0];
        return name.Length > 0 ? char.ToUpperInvariant(name[0]) + name.Substring(1) : host;
    }
}
