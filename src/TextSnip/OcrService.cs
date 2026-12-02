using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using TextSnip.Core;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;

namespace TextSnip;

/// <summary>
/// Text recognition with the OCR engine that ships with Windows (Windows.Media.Ocr).
/// It runs fully offline; the languages available depend on the language packs installed in Windows.
/// </summary>
internal static class OcrService
{
    /// <summary>
    /// Every selection is enlarged by this factor before recognition. Screen text is small, and the engine
    /// confuses accented letters (a with an acute accent read as e, and so on) when the marks are only a pixel or two tall.
    /// </summary>
    private const double TargetScale = 2.0;

    /// <summary>Below this average brightness (0-255) the image is treated as light text on a dark background.</summary>
    private const double DarkBackgroundThreshold = 110;

    /// <summary>Languages offered in the menu even when they are not in the user's Windows language list.</summary>
    private static readonly string[] CommonLanguageTags = ["en-US", "en-GB", "es-MX", "es-ES"];

    /// <summary>
    /// The OCR languages Windows reports, plus the common ones that are installed as an OCR language pack
    /// but not added to the user's language list (Windows does not always report those).
    /// </summary>
    public static IReadOnlyList<Language> AvailableLanguages
    {
        get
        {
            var languages = OcrEngine.AvailableRecognizerLanguages.ToList();

            foreach (var tag in CommonLanguageTags)
            {
                if (languages.Any(l => string.Equals(l.LanguageTag, tag, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                var language = new Language(tag);
                if (OcrEngine.IsLanguageSupported(language))
                {
                    languages.Add(language);
                }
            }

            return languages;
        }
    }

    /// <summary>
    /// Creates an engine for the given language tag, or for the user's Windows languages when the tag
    /// is empty or not supported. Returns null when no OCR language is installed at all.
    /// </summary>
    public static OcrEngine? CreateEngine(string? languageTag)
    {
        if (!string.IsNullOrWhiteSpace(languageTag))
        {
            var language = new Language(languageTag);
            if (OcrEngine.IsLanguageSupported(language))
            {
                return OcrEngine.TryCreateFromLanguage(language);
            }
        }

        return OcrEngine.TryCreateFromUserProfileLanguages();
    }

    /// <summary>
    /// Recognizes the text in the image: every visual line with the box around its words, in pixels of
    /// <paramref name="image"/> (not of the enlarged copy the engine reads).
    /// </summary>
    public static async Task<IReadOnlyList<OcrLineBox>> RecognizeAsync(Bitmap image, OcrEngine engine)
    {
        using var prepared = Prepare(image, OcrEngine.MaxImageDimension);
        var sx = image.Width / (double)prepared.Width;
        var sy = image.Height / (double)prepared.Height;
        using var memory = new MemoryStream();
        prepared.Save(memory, ImageFormat.Png);
        memory.Position = 0;

        using var randomAccess = memory.AsRandomAccessStream();
        var decoder = await BitmapDecoder.CreateAsync(randomAccess);
        using var software = await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied);
        var result = await engine.RecognizeAsync(software);

        return result.Lines
            .Where(line => line.Words.Count > 0)
            .Select(line => new OcrLineBox(
                line.Text,
                line.Words.Min(w => w.BoundingRect.Left) * sx,
                line.Words.Min(w => w.BoundingRect.Top) * sy,
                line.Words.Max(w => w.BoundingRect.Right) * sx,
                line.Words.Max(w => w.BoundingRect.Bottom) * sy))
            .ToList();
    }

    private static Bitmap Prepare(Bitmap source, uint maxDimension)
    {
        var longest = Math.Max(source.Width, source.Height);
        var scale = Math.Min(TargetScale, maxDimension / (double)longest);
        var width = Math.Max(1, (int)(source.Width * scale));
        var height = Math.Max(1, (int)(source.Height * scale));

        var prepared = new Bitmap(width, height, PixelFormat.Format32bppArgb);
        using var graphics = Graphics.FromImage(prepared);
        graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;

        // The engine reads dark text on a light background best, so dark themes are inverted.
        using var attributes = new ImageAttributes();
        if (AverageBrightness(source) < DarkBackgroundThreshold)
        {
            attributes.SetColorMatrix(new ColorMatrix(new[]
            {
                new float[] { -1, 0, 0, 0, 0 },
                new float[] { 0, -1, 0, 0, 0 },
                new float[] { 0, 0, -1, 0, 0 },
                new float[] { 0, 0, 0, 1, 0 },
                new float[] { 1, 1, 1, 0, 1 },
            }));
        }

        graphics.DrawImage(
            source,
            new Rectangle(0, 0, width, height),
            0,
            0,
            source.Width,
            source.Height,
            GraphicsUnit.Pixel,
            attributes);
        return prepared;
    }

    /// <summary>Average brightness (0-255) of the image, estimated from a 32 x 32 thumbnail.</summary>
    private static double AverageBrightness(Bitmap source)
    {
        const int size = 32;
        using var thumbnail = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using (var graphics = Graphics.FromImage(thumbnail))
        {
            graphics.InterpolationMode = InterpolationMode.HighQualityBilinear;
            graphics.DrawImage(source, 0, 0, size, size);
        }

        double total = 0;
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var pixel = thumbnail.GetPixel(x, y);
                total += 0.299 * pixel.R + 0.587 * pixel.G + 0.114 * pixel.B;
            }
        }

        return total / (size * size);
    }
}
