// the CIA's drawn art (icon 48x48, banner 200x120, a poster 264x376 for a film without one), with SkiaSharp.
// Same colours (from the same title hash), same layout as the WinForms build; the font is Inter (shipped with the app).
using SkiaSharp;

namespace MoflexStudio;

static class CiaArt
{
    public static uint Hash(string s)
    {
        uint h = 2166136261; foreach (char ch in s.ToLowerInvariant()) { h ^= ch; h *= 16777619; } return h;
    }

    public static SKBitmap NewBitmap(int w, int h)
    {
        var b = new SKBitmap(w, h, SKColorType.Rgba8888, SKAlphaType.Premul);
        b.Erase(SKColors.Transparent);
        return b;
    }

    static readonly SKSamplingOptions HQ = new(SKCubicResampler.Mitchell);

    public static SKBitmap Crop(string file, int w, int h)
    {
        using var im = Img.Load(file);
        var b = NewBitmap(w, h);
        using var g = new SKCanvas(b);
        DrawCover(g, im, new SKRect(0, 0, w, h), 0.5f);
        return b;
    }

    // draws img to fill r, cropping the overflow; fy = which part of a too-tall image stays (0 top, 0.5 middle)
    static void DrawCover(SKCanvas g, SKBitmap img, SKRect r, float fy)
    {
        float s = Math.Max(r.Width / img.Width, r.Height / img.Height);
        float w = img.Width * s, h = img.Height * s;
        g.Save(); g.ClipRect(r);
        using var si = SKImage.FromBitmap(img);
        float x = r.Left + (r.Width - w) / 2, y = r.Top + (r.Height - h) * fy;
        g.DrawImage(si, new SKRect(x, y, x + w, y + h), HQ);
        g.Restore();
    }

    public static SKColor Hue(string t)
    {
        float hue = Hash(t ?? "") % 360;   // a colour of its own per title, dark enough for white text
        return FromHsv(hue, 0.65f, 0.42f);
    }

    static SKColor FromHsv(float h, float s, float v)
    {
        float c = v * s, x = c * (1 - Math.Abs(h / 60 % 2 - 1)), m = v - c; float r = 0, g = 0, b = 0;
        if (h < 60) { r = c; g = x; } else if (h < 120) { r = x; g = c; } else if (h < 180) { g = c; b = x; }
        else if (h < 240) { g = x; b = c; } else if (h < 300) { r = x; b = c; } else { r = c; b = x; }
        return new SKColor((byte)(int)((r + m) * 255), (byte)(int)((g + m) * 255), (byte)(int)((b + m) * 255));
    }

    // ---- System.Windows.Forms.ControlPaint.Light / Dark (its HLS maths, so the gradients match)
    const int HLSMax = 240, RGBMax = 255, Undefined = HLSMax * 2 / 3, ShadowAdj = -333, HilightAdj = 500;

    static void ToHls(SKColor c, out int hue, out int lum, out int sat)
    {
        int r = c.Red, g = c.Green, b = c.Blue;
        int max = Math.Max(Math.Max(r, g), b), min = Math.Min(Math.Min(r, g), b), sum = max + min, dif = max - min;
        lum = ((sum * HLSMax) + RGBMax) / (2 * RGBMax);
        if (dif == 0) { sat = 0; hue = Undefined; return; }
        sat = lum <= HLSMax / 2 ? ((dif * HLSMax) + (sum / 2)) / sum : ((dif * HLSMax) + ((2 * RGBMax - sum) / 2)) / (2 * RGBMax - sum);
        int rd = (((max - r) * (HLSMax / 6)) + (dif / 2)) / dif;
        int gd = (((max - g) * (HLSMax / 6)) + (dif / 2)) / dif;
        int bd = (((max - b) * (HLSMax / 6)) + (dif / 2)) / dif;
        if (r == max) hue = bd - gd;
        else if (g == max) hue = (HLSMax / 3) + rd - bd;
        else hue = ((2 * HLSMax) / 3) + gd - rd;
        if (hue < 0) hue += HLSMax;
        if (hue > HLSMax) hue -= HLSMax;
    }

    static int HueToRgb(int n1, int n2, int hue)
    {
        if (hue < 0) hue += HLSMax;
        if (hue > HLSMax) hue -= HLSMax;
        if (hue < HLSMax / 6) return n1 + (((n2 - n1) * hue + (HLSMax / 12)) / (HLSMax / 6));
        if (hue < HLSMax / 2) return n2;
        if (hue < (HLSMax * 2) / 3) return n1 + (((n2 - n1) * (((HLSMax * 2) / 3) - hue) + (HLSMax / 12)) / (HLSMax / 6));
        return n1;
    }

    static SKColor FromHls(int hue, int lum, int sat)
    {
        byte r, g, b;
        if (sat == 0) { r = g = b = (byte)((lum * RGBMax) / HLSMax); }
        else
        {
            int m2 = lum <= HLSMax / 2 ? (lum * (HLSMax + sat) + (HLSMax / 2)) / HLSMax : lum + sat - ((lum * sat) + (HLSMax / 2)) / HLSMax;
            int m1 = 2 * lum - m2;
            r = (byte)((HueToRgb(m1, m2, hue + (HLSMax / 3)) * RGBMax + (HLSMax / 2)) / HLSMax);
            g = (byte)((HueToRgb(m1, m2, hue) * RGBMax + (HLSMax / 2)) / HLSMax);
            b = (byte)((HueToRgb(m1, m2, hue - (HLSMax / 3)) * RGBMax + (HLSMax / 2)) / HLSMax);
        }
        return new SKColor(r, g, b);
    }

    static int NewLuma(int lum, int n)
    {
        if (n == 0) return lum;
        if (n > 0) return (int)((lum * (1000 - n) + (HLSMax + 1L) * n) / 1000);
        return (lum * (n + 1000)) / 1000;
    }

    static SKColor Light(SKColor c, float perc)
    {
        ToHls(c, out int h, out int l, out int s);
        int one = NewLuma(l, HilightAdj);
        return FromHls(h, l + (int)((one - l) * perc), s);
    }

    static SKColor Dark(SKColor c, float perc)
    {
        ToHls(c, out int h, out int l, out int s);
        int zero = NewLuma(l, ShadowAdj);
        return FromHls(h, zero - (int)((zero - 0) * perc), s);
    }

    // GDI+'s LinearGradientBrush(rect, c1, c2, angle): c1 at the rect's corner behind the angle, c2 at the opposite one
    static void FillGradient(SKCanvas g, int W, int H, SKColor c1, SKColor c2, float angleDeg)
    {
        double a = angleDeg * Math.PI / 180;
        float dx = (float)Math.Cos(a), dy = (float)Math.Sin(a);
        var corners = new[] { new SKPoint(0, 0), new SKPoint(W, 0), new SKPoint(0, H), new SKPoint(W, H) };
        float lo = corners.Min(p => p.X * dx + p.Y * dy), hi = corners.Max(p => p.X * dx + p.Y * dy);
        using var sh = SKShader.CreateLinearGradient(new SKPoint(dx * lo, dy * lo), new SKPoint(dx * hi, dy * hi),
            new[] { c1, c2 }, SKShaderTileMode.Clamp);
        using var p = new SKPaint { Shader = sh, IsAntialias = true };
        g.DrawRect(0, 0, W, H, p);
    }

    // ---- text: word-wrapped like GDI+'s DrawString in a layout rectangle (EllipsisWord trimming)
    static SKFont Font(float px, bool bold) => new(Img.Face(bold), px) { Edging = SKFontEdging.Antialias, Subpixel = true };
    static float LineH(SKFont f) => f.Spacing;

    static List<string> Wrap(string text, SKFont f, float width)
    {
        var lines = new List<string>();
        foreach (var para in (text ?? "").Replace("\r", "").Split('\n'))
        {
            string cur = "";
            foreach (var word in para.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                string tryS = cur == "" ? word : cur + " " + word;
                if (f.MeasureText(tryS) <= width) { cur = tryS; continue; }
                if (cur != "") { lines.Add(cur); cur = ""; }
                // a word wider than the box: broken by characters
                string w = word;
                while (f.MeasureText(w) > width && w.Length > 1)
                {
                    int n = w.Length - 1;
                    while (n > 1 && f.MeasureText(w.Substring(0, n)) > width) n--;
                    lines.Add(w.Substring(0, n)); w = w.Substring(n);
                }
                cur = w;
            }
            lines.Add(cur);
        }
        return lines;
    }

    static float Measure(string text, SKFont f, float width) => Wrap(text, f, width).Count * LineH(f);

    static void DrawText(SKCanvas g, string text, SKFont f, SKColor color, SKRect r, bool center)
    {
        var lines = Wrap(text, f, r.Width);
        float lh = LineH(f);
        int max = Math.Max(1, (int)Math.Floor((r.Height + 0.5f) / lh));
        if (lines.Count > max)
        {
            lines = lines.Take(max).ToList();
            string last = lines[max - 1];
            while (last.Length > 0 && f.MeasureText(last + "...") > r.Width)
            {
                int sp = last.LastIndexOf(' ');
                last = sp > 0 ? last.Substring(0, sp) : last.Substring(0, last.Length - 1);
            }
            lines[max - 1] = last + "...";
        }
        using var p = new SKPaint { Color = color, IsAntialias = true };
        float y = r.Top - f.Metrics.Ascent;
        foreach (var l in lines)
        {
            float x = center ? r.Left + (r.Width - f.MeasureText(l)) / 2 : r.Left;
            g.DrawText(l, x, y, SKTextAlign.Left, f, p);
            y += lh;
        }
    }

    // ---- the art
    public static SKBitmap AutoIcon(SKBitmap poster, string title)
    {
        var b = NewBitmap(48, 48);
        using var g = new SKCanvas(b);
        if (poster != null) { DrawCover(g, poster, new SKRect(0, 0, 48, 48), 0.3f); return b; }   // a poster's upper part: faces, the title
        var c = Hue(title);
        FillGradient(g, 48, 48, Light(c, 0.3f), Dark(c, 0.3f), 90f);
        string ini = string.Concat((title ?? "").Split(new[] { ' ', '-', ':', '_', '.' }, StringSplitOptions.RemoveEmptyEntries)
            .Where(w => char.IsLetterOrDigit(w[0]) && !new[] { "the", "a", "an", "of", "and" }.Contains(w.ToLowerInvariant())).Take(2).Select(w => char.ToUpperInvariant(w[0])));
        if (ini == "") ini = "▶";
        using var f = Font(ini.Length > 1 ? 17f : 22f, true);
        using var p = new SKPaint { Color = SKColors.White, IsAntialias = true };
        float lh = LineH(f), top = 1 + (48 - lh) / 2;
        g.DrawText(ini, (48 - f.MeasureText(ini)) / 2, top - f.Metrics.Ascent, SKTextAlign.Left, f, p);
        return b;
    }

    // a poster for a film that has none (the CLOWNSEC Player lists it with one): its colour, title and year
    public static SKBitmap AutoPoster(string title, string sub)
    {
        const int W = 264, H = 376;                  // 2x the player's 132x188
        var b = NewBitmap(W, H);
        using var g = new SKCanvas(b);
        var c = Hue(title);
        FillGradient(g, W, H, Light(c, 0.25f), Dark(c, 0.55f), 75f);
        using (var pen = new SKPaint { Color = new SKColor(255, 255, 255, 90), StrokeWidth = 2f, Style = SKPaintStyle.Stroke, IsAntialias = true })
            g.DrawRect(10, 10, W - 21, H - 21, pen);
        var area = new SKRect(22, 24, W - 22, H - 24);
        string t = title ?? ""; sub ??= "";
        using var fs = Font(22f, false);
        float subH = sub != "" ? Measure(sub, fs, area.Width) + 10 : 0;
        SKFont ft = null; float tsH = 0;
        for (float px = 44f; px >= 18f; px -= 2f)
        {
            ft?.Dispose();
            ft = Font(px, true);
            tsH = Measure(t, ft, area.Width);
            if (tsH + subH <= area.Height) break;
        }
        float y = area.Top + Math.Max(0, (area.Height - tsH - subH) / 2);
        DrawText(g, t, ft, SKColors.White, new SKRect(area.Left, y, area.Right, y + Math.Min(tsH, area.Height - subH)), true);
        if (sub != "") DrawText(g, sub, fs, new SKColor(215, 215, 215), new SKRect(area.Left, y + tsH + 10, area.Right, y + tsH + 10 + subH), true);
        ft.Dispose();
        return b;
    }

    public static SKBitmap AutoBanner(SKBitmap poster, string title, string sub)
    {
        const int W = 200, H = 120;
        var b = NewBitmap(W, H);
        using var g = new SKCanvas(b);
        int tx = 10;
        if (poster != null)
        {
            DrawCover(g, poster, new SKRect(0, 0, W, H), 0.3f);                  // the poster, dimmed, behind
            using (var dim = new SKPaint { Color = new SKColor(0, 0, 0, 175) }) g.DrawRect(0, 0, W, H, dim);
            float s = Math.Min(80f / poster.Width, (float)(H - 12) / poster.Height);   // and whole on the left
            int pw = (int)(poster.Width * s), ph = (int)(poster.Height * s);
            using (var si = SKImage.FromBitmap(poster)) g.DrawImage(si, SKRect.Create(6, (H - ph) / 2, pw, ph), HQ);
            tx = 6 + pw + 8;
        }
        else
        {
            var c = Hue(title);
            FillGradient(g, W, H, Light(c, 0.2f), Dark(c, 0.5f), 60f);
        }
        var area = new SKRect(tx, 6, W - 6, H - 6);
        string t = title ?? ""; sub ??= "";
        // the largest bold size (17..9 px) whose wrapped title still leaves room for the second line
        using var fs = Font(10f, false);
        float subH = sub != "" ? Measure(sub, fs, area.Width) + 2 : 0;
        SKFont ft = null; float tsH = 0;
        for (float px = 17f; px >= 9f; px -= 1f)
        {
            ft?.Dispose();
            ft = Font(px, true);
            tsH = Measure(t, ft, area.Width);
            if (tsH + subH <= area.Height) break;
        }
        float y = area.Top + Math.Max(0, (area.Height - tsH - subH) / 2);
        DrawText(g, t, ft, SKColors.White, new SKRect(area.Left, y, area.Right, y + Math.Min(tsH, area.Height - subH)), false);
        if (sub != "") DrawText(g, sub, fs, new SKColor(205, 205, 205), new SKRect(area.Left, y + tsH + 2, area.Right, y + tsH + 2 + subH), false);
        ft.Dispose();
        return b;
    }
}
