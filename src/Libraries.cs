using System;
using System.IO;
using System.Reflection;

namespace SoloTab;

// The WebView2 libraries travel inside the exe.
static class Libraries
{
    public static void Hook() => AppDomain.CurrentDomain.AssemblyResolve += (_, e) =>
    {
        using var s = Open(new AssemblyName(e.Name).Name + ".dll");
        return s == null ? null : Assembly.Load(ReadAll(s));
    };

    // The native loader must be a real file. Named after the version, so an update never meets a locked file.
    public static string LoaderFolder()
    {
        var folder = Path.Combine(Store.Home, "bin", Store.Version);
        var file = Path.Combine(folder, "WebView2Loader.dll");
        using var s = Open("WebView2Loader.dll")!;
        if (File.Exists(file) && new FileInfo(file).Length == s.Length) return folder;
        Directory.CreateDirectory(folder);
        File.WriteAllBytes(file, ReadAll(s));
        return folder;
    }

    public static Stream? Open(string name) => typeof(Libraries).Assembly.GetManifestResourceStream(name);

    static byte[] ReadAll(Stream s)
    {
        using var m = new MemoryStream();
        s.CopyTo(m);
        return m.ToArray();
    }
}
