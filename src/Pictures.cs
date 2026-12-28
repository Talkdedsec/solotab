using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SoloTab;

static class Pictures
{
    // The best picture in the file. Icon files hold several, and the largest may be an old one with 16 colours.
    public static BitmapSource? Decode(byte[] bytes)
    {
        try
        {
            var d = BitmapDecoder.Create(new MemoryStream(bytes), BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            var frame = d.Frames.OrderByDescending(f => f.Format.BitsPerPixel >= 24).ThenByDescending(f => f.PixelWidth).First();
            if (frame.PixelWidth is < 8 or > 8192 || frame.PixelHeight is < 8 or > 8192) return null;
            frame.Freeze();
            return frame;
        }
        catch (Exception e) when (e is NotSupportedException or IOException or ArgumentException or InvalidOperationException or OverflowException or System.Runtime.InteropServices.COMException) { return null; }
    }

    // For sites without a usable picture: the first letter on a colour that always belongs to that name.
    public static BitmapSource Letter(string name, string? colour = null)
    {
        string[] colors = ["#2F6FED", "#C2410C", "#0F766E", "#A21CAF", "#B91C1C", "#4D7C0F", "#6D28D9", "#0369A1"];
        var hash = name.Aggregate(17, (h, c) => unchecked(h * 31 + c)) & int.MaxValue;
        return Draw(256, dc =>
        {
            dc.DrawRoundedRectangle(new SolidColorBrush((Color)ColorConverter.ConvertFromString(colour ?? colors[hash % colors.Length])), null, new Rect(0, 0, 256, 256), 56, 56);
            var letter = StringInfo.GetNextTextElement(name == "" ? "?" : name).ToUpper(CultureInfo.CurrentCulture);
            var text = new FormattedText(letter, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), 150, Brushes.White, 1);
            dc.DrawText(text, new Point((256 - text.Width) / 2, (256 - text.Height) / 2));
        });
    }

    static BitmapSource Draw(int size, Action<DrawingContext> paint)
    {
        var v = new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(v, BitmapScalingMode.HighQuality);
        using (var dc = v.RenderOpen()) paint(dc);
        var b = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        b.Render(v);
        b.Freeze();
        return b;
    }

    static byte[] Png(BitmapSource picture, int size)
    {
        // A tiny picture stretched to a large icon is a blur; smaller on a light plate it stays readable.
        var plate = picture.PixelWidth < 64 && size >= 48;
        var scale = Math.Min((double)size / picture.PixelWidth, (double)size / picture.PixelHeight) * (plate ? 0.6 : 1);
        var (w, h) = (picture.PixelWidth * scale, picture.PixelHeight * scale);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(Draw(size, dc =>
        {
            if (plate) dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(0xF2, 0xF2, 0xEE)), null, new Rect(0, 0, size, size), size * 0.22, size * 0.22);
            dc.DrawImage(picture, new Rect((size - w) / 2, (size - h) / 2, w, h));
        })));
        using var m = new MemoryStream();
        enc.Save(m);
        return m.ToArray();
    }

    public static byte[] Icon(BitmapSource picture)
    {
        int[] sizes = [16, 20, 24, 32, 48, 64, 256];
        var images = sizes.Select(s => Png(picture, s)).ToArray();
        using var m = new MemoryStream();
        using var w = new BinaryWriter(m);
        w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
        var offset = 6 + 16 * sizes.Length;
        for (var i = 0; i < sizes.Length; i++)
        {
            w.Write((byte)sizes[i]); w.Write((byte)sizes[i]); // 256 is written as 0
            w.Write((short)0); w.Write((short)1); w.Write((short)32);
            w.Write(images[i].Length); w.Write(offset);
            offset += images[i].Length;
        }
        foreach (var image in images) w.Write(image);
        return m.ToArray();
    }

    // The strongest colour of a picture, for the background of its card.
    public static Color Tint(BitmapSource picture)
    {
        var small = new FormatConvertedBitmap(new TransformedBitmap(picture, new ScaleTransform(24.0 / picture.PixelWidth, 24.0 / picture.PixelHeight)), PixelFormats.Bgra32, null, 0);
        var stride = small.PixelWidth * 4;
        var p = new byte[stride * small.PixelHeight];
        small.CopyPixels(p, stride, 0);
        double r = 0, g = 0, b = 0, sum = 1e-6;
        for (var i = 0; i < p.Length; i += 4)
        {
            double weight = (Math.Max(p[i], Math.Max(p[i + 1], p[i + 2])) - Math.Min(p[i], Math.Min(p[i + 1], p[i + 2]))) / 255.0;
            weight *= weight * p[i + 3] / 255.0;
            (r, g, b, sum) = (r + p[i + 2] * weight, g + p[i + 1] * weight, b + p[i] * weight, sum + weight);
        }
        return sum < 1 ? Color.FromRgb(0x8C, 0x8C, 0x88) : Color.FromRgb((byte)(r / sum), (byte)(g / sum), (byte)(b / sum));
    }
}
