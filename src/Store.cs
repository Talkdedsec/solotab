using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace SoloTab;

static class L
{
    public static bool Turkish { get; set; } = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "tr";
    public static string T(string tr, string en) => Turkish ? tr : en;
}

public sealed class Site
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N").Substring(0, 12);
    public string Name { get; set; } = "";
    public string Url { get; set; } = "";
    public bool BlockAds { get; set; }
    public bool LinksOutside { get; set; } = true;
    public bool KeepRunning { get; set; }
    public bool Sleep { get; set; } // off: measured gain is small, and it stops pages that work in the background
    public bool Startup { get; set; }
    public bool Desktop { get; set; } = true;

    [ScriptIgnore] public string Folder => Path.Combine(Store.Sites, Id);
    [ScriptIgnore] public string IconPath => Path.Combine(Folder, "icon.ico");
    [ScriptIgnore] public string AppId => "Talkdedsec.SoloTab." + Id;
    public Site Copy() => (Site)MemberwiseClone();
}

// Written by the site's own window, apart from site.json, which only the manager writes.
public sealed class Place
{
    public int X { get; set; }
    public int Y { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public bool Maximized { get; set; }
    public double Zoom { get; set; } = 1;
    public bool OnTop { get; set; }
    public bool Muted { get; set; }
    public bool Counts { get; set; } // the title has shown an unread count
    public int? Bar { get; set; } // last title bar colour, 0xRRGGBB
}

public sealed class Preferences
{
    public bool? Turkish { get; set; }
}

static class Store
{
    static readonly string? Override = Environment.GetEnvironmentVariable("SOLOTAB_HOME");
    // A redirected home means a test run: nothing outside that folder may be touched.
    public static readonly bool Testing = Override != null;
    public static readonly string Home = Override ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SoloTab");
    public static readonly string Sites = Path.Combine(Home, "sites");
    public static readonly string Version = typeof(Store).Assembly.GetName().Version.ToString(3);

    static readonly JavaScriptSerializer Json = new() { MaxJsonLength = 8 << 20 };

    public static T? Read<T>(string file) where T : class
    {
        try { return File.Exists(file) ? Json.Deserialize<T>(File.ReadAllText(file)) : null; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException) { return null; }
    }

    // Through a temporary file, so a crash never leaves half a file behind.
    public static void Write(string file, object value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var temp = file + ".new";
        File.WriteAllText(temp, Json.Serialize(value), new UTF8Encoding(false));
        if (File.Exists(file)) File.Replace(temp, file, null);
        else File.Move(temp, file);
    }

    public static object? Parse(string json)
    {
        try { return Json.DeserializeObject(json); }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException) { return null; }
    }

    public static bool IsId(string id) => Regex.IsMatch(id, "^[0-9a-f]{12}$");

    public static Site? Find(string id)
    {
        if (!IsId(id)) return null;
        var site = Read<Site>(Path.Combine(Sites, id, "site.json"));
        return site != null && site.Id == id && Links.Normalize(site.Url) != null ? site : null;
    }

    public static List<Site> All() => !Directory.Exists(Sites) ? [] :
        [.. Directory.GetDirectories(Sites).Select(d => Find(Path.GetFileName(d))).OfType<Site>().OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase)];

    public static void Save(Site site) => Write(Path.Combine(site.Folder, "site.json"), site);

    static string PreferencesFile => Path.Combine(Home, "settings.json");

    public static void LoadLanguage() => L.Turkish = Read<Preferences>(PreferencesFile)?.Turkish ?? L.Turkish;

    public static void SaveLanguage(bool turkish)
    {
        L.Turkish = turkish;
        Write(PreferencesFile, new Preferences { Turkish = turkish });
    }

    // Shortcut files carry the name, so it must be a valid file name.
    public static string CleanName(string name)
    {
        var bad = Path.GetInvalidFileNameChars();
        var clean = Regex.Replace(new string([.. name.Select(c => bad.Contains(c) ? ' ' : c)]), @"\s+", " ").Trim(' ', '.');
        if (clean.Length > 60) clean = clean.Substring(0, 60).Trim();
        return Regex.IsMatch(clean, @"^(con|prn|aux|nul|com\d|lpt\d)$", RegexOptions.IgnoreCase) ? clean + " app" : clean;
    }

    public static string FreeName(string name, string exceptId)
    {
        var taken = new HashSet<string>(All().Where(s => s.Id != exceptId).Select(s => s.Name), StringComparer.CurrentCultureIgnoreCase);
        var result = name;
        for (var i = 2; taken.Contains(result); i++) result = $"{name} {i}";
        return result;
    }
}
