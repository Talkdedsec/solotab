using System;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;

namespace SoloTab;

// Decides what belongs to a site and what should open in the normal browser.
static class Links
{
    public static string? Normalize(string? text)
    {
        text = text?.Trim() ?? "";
        if (text.Length is 0 or > 2000) return null;
        if (!Regex.IsMatch(text, "^[a-z][a-z0-9+.-]*://", RegexOptions.IgnoreCase)) text = "https://" + text;
        return Uri.TryCreate(text, UriKind.Absolute, out var u) && IsWeb(u) && u.UserInfo == "" && (u.Host.Contains(".") || u.IsLoopback) ? u.AbsoluteUri : null;
    }

    public static bool IsWeb(Uri u) => u.Scheme == Uri.UriSchemeHttp || u.Scheme == Uri.UriSchemeHttps;

    static readonly string[] SecondLevel = ["com", "co", "net", "org", "gov", "edu", "ac", "gen", "web", "or", "ne", "bel", "k12"];
    // Every subdomain here belongs to someone else.
    static readonly string[] Shared = ["github.io", "gitlab.io", "vercel.app", "netlify.app", "pages.dev", "web.app", "herokuapp.com", "blogspot.com", "wordpress.com", "azurewebsites.net"];

    // The part of a host name that has one owner: "mail.google.com" is "google.com", "a.com.tr" stays "a.com.tr".
    public static string Owner(string host)
    {
        host = host.TrimEnd('.').ToLowerInvariant();
        if (IPAddress.TryParse(host.Trim('[', ']'), out _)) return host;
        var parts = host.Split('.');
        if (parts.Length <= 2) return host;
        var last = parts.Skip(parts.Length - 2).ToArray();
        var three = Shared.Contains(string.Join(".", last)) || last[1].Length == 2 && SecondLevel.Contains(last[0]);
        return string.Join(".", parts.Skip(parts.Length - (three ? 3 : 2)));
    }

    // Signing in with another account passes through a foreign site and must come back to the same window.
    public static bool IsSignIn(Uri u) =>
        Regex.IsMatch(u.Host, @"^(accounts?|login|signin|auth|sso|id|idp|oauth|passport|appleid|identity)\.", RegexOptions.IgnoreCase)
        || Regex.IsMatch(u.AbsolutePath, @"/(oauth2?|authorize|login|log-in|signin|sign-in|sso|saml2?|openid)([/.]|$)", RegexOptions.IgnoreCase);

    public static bool StaysInside(string home, string target)
    {
        if (!Uri.TryCreate(target, UriKind.Absolute, out var t) || !IsWeb(t)) return true;
        return Owner(new Uri(home).Host) == Owner(t.Host) || IsSignIn(t);
    }

    // Google, YouTube and Facebook wrap outgoing links in an address of their own; the real one is inside.
    public static string Unwrap(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var u) || !IsWeb(u)) return url;
        var owner = Owner(u.Host);
        var key = owner.StartsWith("google.") && u.AbsolutePath == "/url" ? "q|url"
            : owner == "youtube.com" && u.AbsolutePath == "/redirect" ? "q"
            : owner is "facebook.com" or "instagram.com" or "messenger.com" && u.Host.StartsWith("l.") ? "u" : null;
        if (key == null) return url;
        var m = Regex.Match(u.Query, $"[?&](?:{key})=([^&]+)");
        return m.Success && Uri.TryCreate(Uri.UnescapeDataString(m.Groups[1].Value.Replace('+', ' ')), UriKind.Absolute, out var real) && IsWeb(real) ? real.AbsoluteUri : url;
    }

    // Unread count as sites put it in the title: "(3) Inbox".
    public static int Unread(string title)
    {
        var m = Regex.Match(title, @"^\s*[(\[](\d{1,5})\+?[)\]]");
        return m.Success ? int.Parse(m.Groups[1].Value) : 0;
    }

    // "youtube.com" for people to read.
    public static string Short(string url) => Uri.TryCreate(url, UriKind.Absolute, out var u) ? Regex.Replace(u.Host, @"^www\.", "") : url;
}
