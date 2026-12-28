using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace SoloTab;

// Ad blocking is uBlock Origin Lite, taken unchanged from its own GitHub releases when the user turns it on.
static class AdBlock
{
    const string Latest = "https://api.github.com/repos/uBlockOrigin/uBOL-home/releases/latest";
    static string Root => Path.Combine(Store.Home, "adblock");

    static IEnumerable<string> Versions() => !Directory.Exists(Root) ? [] :
        Directory.GetDirectories(Root).Where(d => Regex.IsMatch(Path.GetFileName(d), @"^\d+(\.\d+){2,3}$") && File.Exists(Path.Combine(d, "manifest.json")))
            .OrderByDescending(d => new Version(Path.GetFileName(d)));

    public static string? Folder => Versions().FirstOrDefault();

    // Checks at most once a week. Throws when nothing usable could be downloaded.
    public static async Task Update()
    {
        if (Folder is { } have && Directory.GetLastWriteTimeUtc(have) > DateTime.UtcNow.AddDays(-7)) return;
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(90) };
        http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "SoloTab");
        if (Store.Parse(await http.GetStringAsync(Latest)) is not Dictionary<string, object> release) throw new InvalidDataException();
        var version = release["tag_name"] as string ?? "";
        if (!Regex.IsMatch(version, @"^\d+(\.\d+){2,3}$")) throw new InvalidDataException();
        var target = Path.Combine(Root, version);
        if (Directory.Exists(target))
        {
            Directory.SetLastWriteTimeUtc(target, DateTime.UtcNow);
            return;
        }
        var asset = ((object[])release["assets"]).OfType<Dictionary<string, object>>().First(a => (a["name"] as string ?? "").EndsWith(".chromium.zip"));
        var address = new Uri((string)asset["browser_download_url"]);
        if (address.Scheme != "https" || address.Host != "github.com") throw new InvalidDataException();
        var zip = await http.GetByteArrayAsync(address);
        using (var sha = SHA256.Create())
            if ("sha256:" + BitConverter.ToString(sha.ComputeHash(zip)).Replace("-", "").ToLowerInvariant() != asset["digest"] as string)
                throw new InvalidDataException(L.T("İndirilen dosya bozuk.", "The download is damaged."));
        await Task.Run(() => Unpack(zip, target));
        // Sites that are open may still use the previous version, so the last two stay.
        foreach (var old in Versions().Skip(2).ToList())
            try { Directory.Delete(old, true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    static void Unpack(byte[] zip, string target)
    {
        var temp = Path.Combine(Root, "new-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        using (var archive = new ZipArchive(new MemoryStream(zip))) archive.ExtractToDirectory(temp);
        if (Directory.Exists(target)) Directory.Delete(temp, true);
        else Directory.Move(temp, target);
    }
}
