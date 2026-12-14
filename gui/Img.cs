// images: decoded with SkiaSharp (PNG, JPEG, WebP, BMP, GIF), shown as Avalonia bitmaps
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using SkiaSharp;

namespace MoflexStudio;

static class Img
{
    public static SKBitmap Load(string file)
    {
        using var fs = File.OpenRead(file);
        return Decode(fs) ?? throw new Exception("not an image Studio can read");
    }

    public static SKBitmap Decode(Stream s)
    {
        using var ms = new MemoryStream();
        s.CopyTo(ms);
        return Decode(ms.ToArray());
    }

    public static SKBitmap Decode(byte[] data)
    {
        var b = SKBitmap.Decode(data);
        if (b == null) return null;
        if (b.ColorType != SKColorType.Rgba8888 && b.ColorType != SKColorType.Bgra8888)
        {
            var c = b.Copy(SKColorType.Rgba8888); b.Dispose(); b = c;
        }
        return b;
    }

    public static Bitmap ToAvalonia(SKBitmap b)
    {
        if (b == null) return null;
        using var img = SKImage.FromBitmap(b);
        using var data = img.Encode(SKEncodedImageFormat.Png, 100);
        using var ms = new MemoryStream(data.ToArray());
        return new Bitmap(ms);
    }

    public static void SavePng(SKBitmap b, string file)
    {
        using var img = SKImage.FromBitmap(b);
        using var data = img.Encode(SKEncodedImageFormat.Png, 100);
        using var fs = File.Create(file);
        data.SaveTo(fs);
    }

    // stretched to exactly w x h (as new Bitmap(src, w, h) did)
    public static SKBitmap Stretch(SKBitmap src, int w, int h)
    {
        var b = new SKBitmap(w, h, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var c = new SKCanvas(b);
        c.Clear(SKColors.Transparent);
        using var img = SKImage.FromBitmap(src);
        c.DrawImage(img, new SKRect(0, 0, w, h), new SKSamplingOptions(SKCubicResampler.Mitchell));
        return b;
    }

    // ---- fonts: Inter (shipped with the app) so the drawn art is the same on every system
    static SKTypeface regular, bold;
    public static SKTypeface Face(bool isBold)
    {
        if (isBold ? bold == null : regular == null)
        {
            SKTypeface tf = null;
            try
            {
                using var s = AssetLoader.Open(new Uri("avares://Avalonia.Fonts.Inter/Assets/Inter-" + (isBold ? "Bold" : "Regular") + ".ttf"));
                using var ms = new MemoryStream(); s.CopyTo(ms); ms.Position = 0;
                tf = SKTypeface.FromStream(new SKManagedStream(new MemoryStream(ms.ToArray()), true));
            }
            catch { }
            tf ??= SKTypeface.FromFamilyName(null, isBold ? SKFontStyle.Bold : SKFontStyle.Normal) ?? SKTypeface.Default;
            if (isBold) bold = tf; else regular = tf;
        }
        return isBold ? bold : regular;
    }
}
