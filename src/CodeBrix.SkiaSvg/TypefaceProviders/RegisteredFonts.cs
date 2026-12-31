using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using SKFontStyleSlant = SkiaSharp.SKFontStyleSlant;
using SKFontStyleWeight = SkiaSharp.SKFontStyleWeight;
using SKFontStyleWidth = SkiaSharp.SKFontStyleWidth;
using SKTypeface = SkiaSharp.SKTypeface;

namespace CodeBrix.SkiaSvg.TypefaceProviders;

/// <summary>
/// The fonts the application registered in <see cref="SKSvgSettings.TypefaceProviders" />, which are all providers but
/// the two that ask the system, and the choice among them. It never asks the system for a font.
/// </summary>
internal sealed class RegisteredFonts
{
    // A document can have any number of families and characters.
    private const int MaxWarnings = 100;
    private const int MaxNameLength = 200;
    private const int AnswerLimit = 512;

    // What a provider of the application itself is asked for when the document gives no name it knows.
    private static readonly string[] s_defaultNames = { "Default", "sans-serif", "serif" };

    private readonly SKSvgSettings _settings;
    private readonly ConcurrentDictionary<(ITypefaceProvider Provider, string Name, FaceStyle Style), SKTypeface> _answers = new();
    private readonly ConcurrentDictionary<(string Name, FaceStyle Style), SKTypeface> _answered = new();
    private readonly ConcurrentDictionary<string, bool> _warnings = new(StringComparer.Ordinal);

    public RegisteredFonts(SKSvgSettings settings)
    {
        _settings = settings;
    }

    /// <summary>Whether the application registered a font.</summary>
    public bool Any
    {
        get
        {
            foreach (var provider in Providers())
            {
                return true;
            }

            return false;
        }
    }

    /// <summary>Whether no font of the system is used.</summary>
    public bool AreTheOnlyFonts => !_settings.EnableSystemFonts && Any;

    /// <summary>Forgets what the providers answered, after a change of the settings.</summary>
    public void Clear()
    {
        _answers.Clear();
        _answered.Clear();
    }

    /// <summary>
    /// The font for a list of families: of the first one that is registered, the face with the closest style. When none
    /// is, the first registered font, in its closest style. The empty typeface, which draws nothing, when there is none.
    /// </summary>
    public SKTypeface Find(string fontFamily, SKFontStyleWeight weight, SKFontStyleWidth width, SKFontStyleSlant slant) =>
        Find(fontFamily, new FaceStyle((int)weight, (int)width, slant), out _);

    private SKTypeface Find(string fontFamily, FaceStyle style, out bool isOfFamily)
    {
        isOfFamily = true;
        foreach (var name in SkiaModel.EnumerateFontFamilyCandidates(fontFamily, browserCompatible: true))
        {
            foreach (var face in FacesOf(name, style))
            {
                return face;
            }
        }

        isOfFamily = false;
        foreach (var face in AllFaces(style))
        {
            return face;
        }

        return SKTypeface.Empty;
    }

    /// <summary>The face of a family with the closest style, or <c>null</c> when the family is not registered.</summary>
    public SKTypeface FindInFamily(string name, SKFontStyleWeight weight, SKFontStyleWidth width, SKFontStyleSlant slant)
    {
        foreach (var face in FacesOf(name, new FaceStyle((int)weight, (int)width, slant)))
        {
            return face;
        }

        return null;
    }

    /// <summary>
    /// The registered face to use instead of a font that the system chose for another name, such as a generic one, when
    /// its family is registered; otherwise the font itself. The scene keeps only the name of the family, so text would be
    /// measured with the one and drawn with the other.
    /// </summary>
    public SKTypeface InsteadOf(SKTypeface typeface, SKFontStyleWeight weight, SKFontStyleWidth width, SKFontStyleSlant slant)
    {
        if (!IsUsable(typeface) || !Any || IsRegistered(typeface))
        {
            return typeface;
        }

        return FindInFamily(typeface.FamilyName, weight, width, slant) ?? typeface;
    }

    private bool IsRegistered(SKTypeface typeface)
    {
        foreach (var provider in Providers())
        {
            if (provider is CustomTypefaceProvider custom && ReferenceEquals(custom.Typeface, typeface))
            {
                return true;
            }
        }

        foreach (var answered in _answered)
        {
            if (ReferenceEquals(answered.Value, typeface))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The font of the list of families that has the character, or <c>null</c>.</summary>
    public SKTypeface FindInFamilies(string fontFamily, SKFontStyleWeight weight, SKFontStyleWidth width, SKFontStyleSlant slant, int codepoint)
    {
        var style = new FaceStyle((int)weight, (int)width, slant);
        foreach (var name in SkiaModel.EnumerateFontFamilyCandidates(fontFamily, browserCompatible: true))
        {
            foreach (var face in FacesOf(name, style))
            {
                if (HasGlyph(face, codepoint))
                {
                    return face;
                }
            }
        }

        return null;
    }

    /// <summary>The first registered font that has the character, or <c>null</c>.</summary>
    public SKTypeface FindInAll(SKFontStyleWeight weight, SKFontStyleWidth width, SKFontStyleSlant slant, int codepoint)
    {
        foreach (var face in AllFaces(new FaceStyle((int)weight, (int)width, slant)))
        {
            if (HasGlyph(face, codepoint))
            {
                return face;
            }
        }

        return null;
    }

    /// <summary>
    /// The registered font for a character. When none has it, the font of the text, which draws its sign for a missing
    /// character. What is not there is reported here, because this is asked only for text that these fonts draw, and not
    /// for text in a font of the document itself.
    /// </summary>
    public SKTypeface FindForCharacter(string fontFamily, SKFontStyleWeight weight, SKFontStyleWidth width, SKFontStyleSlant slant, int codepoint)
    {
        var fontOfText = Find(fontFamily, new FaceStyle((int)weight, (int)width, slant), out var isOfFamily);
        if (fontOfText.IsEmpty)
        {
            Warn("no registered font can be used, so its text is not drawn.");
            return fontOfText;
        }

        if (!isOfFamily && !string.IsNullOrWhiteSpace(fontFamily))
        {
            Warn($"the font family \"{Printable(fontFamily)}\" is not registered, and \"{fontOfText.FamilyName}\" is used.");
        }

        var face = FindInFamilies(fontFamily, weight, width, slant, codepoint) ?? FindInAll(weight, width, slant, codepoint);
        if (face is null && codepoint > ' ')
        {
            Warn($"no registered font has the character U+{codepoint:X4}.");
        }

        return face ?? fontOfText;
    }

    private IEnumerable<ITypefaceProvider> Providers()
    {
        if (_settings.TypefaceProviders is not { } providers)
        {
            yield break;
        }

        foreach (var provider in providers)
        {
            if (provider is not (null or FontManagerTypefaceProvider or DefaultTypefaceProvider))
            {
                yield return provider;
            }
        }
    }

    // The faces of one family, the closest first.
    private IEnumerable<SKTypeface> FacesOf(string name, FaceStyle style)
    {
        var faces = new List<SKTypeface>();
        foreach (var provider in Providers())
        {
            if (provider is not CustomTypefaceProvider && (Ask(provider, name, style) ?? Ask(provider, name, FaceStyle.Normal)) is { } answer)
            {
                faces.Add(answer);
            }
        }

        // The name the application gave the font, then the one the font has itself: the names of fonts that were found go
        // through here again.
        AddCustomFaces(faces, custom => custom.FamilyName, name);
        AddCustomFaces(faces, custom => custom.Typeface.FamilyName, name);
        if (faces.Count == 0)
        {
            foreach (var answered in _answered)
            {
                if (string.Equals(answered.Key.Name, name, StringComparison.OrdinalIgnoreCase) && IsUsable(answered.Value))
                {
                    faces.Add(answered.Value);
                }
            }
        }

        return Sort(faces, style);
    }

    private void AddCustomFaces(List<SKTypeface> faces, Func<CustomTypefaceProvider, string> getName, string name)
    {
        if (faces.Count > 0)
        {
            return;
        }

        foreach (var provider in Providers())
        {
            if (provider is CustomTypefaceProvider custom &&
                IsUsable(custom.Typeface) &&
                string.Equals(getName(custom), name, StringComparison.OrdinalIgnoreCase))
            {
                faces.Add(custom.Typeface);
            }
        }
    }

    // The faces of the first registered family, the closest first, then those of the second one, and so on.
    private IEnumerable<SKTypeface> AllFaces(FaceStyle style)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var provider in Providers())
        {
            if (provider is CustomTypefaceProvider custom)
            {
                if (IsUsable(custom.Typeface) && names.Add(custom.FamilyName ?? custom.Typeface.FamilyName))
                {
                    foreach (var face in FacesOf(custom.FamilyName ?? custom.Typeface.FamilyName, style))
                    {
                        yield return face;
                    }
                }

                continue;
            }

            foreach (var name in s_defaultNames)
            {
                if ((Ask(provider, name, style) ?? Ask(provider, name, FaceStyle.Normal)) is { } answer)
                {
                    yield return answer;
                }
            }
        }

        // What a provider of the application answered to the name of a family.
        foreach (var answered in _answered)
        {
            if (IsUsable(answered.Value))
            {
                yield return answered.Value;
            }
        }
    }

    private SKTypeface Ask(ITypefaceProvider provider, string name, FaceStyle style)
    {
        var key = (provider, name, style);
        if (_answers.TryGetValue(key, out var known) && (known is null || IsUsable(known)))
        {
            return known;
        }

        var answer = provider.FromFamilyName(name, (SKFontStyleWeight)style.Weight, (SKFontStyleWidth)style.Width, style.Slant);
        if (!IsUsable(answer))
        {
            answer = null;
        }

        if (_answers.Count > AnswerLimit)
        {
            _answers.Clear();
        }

        _answers[key] = answer;
        if (answer is not null)
        {
            // The scene keeps the name of the font itself, which the provider may not know.
            _answered[(answer.FamilyName, FaceStyle.Of(answer))] = answer;
        }

        return answer;
    }

    // Stable, so of two equal faces the one registered first is taken.
    private static List<SKTypeface> Sort(List<SKTypeface> faces, FaceStyle style)
    {
        if (faces.Count < 2)
        {
            return faces;
        }

        var sorted = new List<(int Distance, SKTypeface Face)>(faces.Count);
        foreach (var face in faces)
        {
            var distance = style.DistanceTo(FaceStyle.Of(face));
            var index = sorted.Count;
            while (index > 0 && sorted[index - 1].Distance > distance)
            {
                index--;
            }

            sorted.Insert(index, (distance, face));
        }

        return sorted.ConvertAll(entry => entry.Face);
    }

    private static bool HasGlyph(SKTypeface typeface, int codepoint)
    {
        using var font = new SkiaSharp.SKFont(typeface);
        return font.ContainsGlyph(codepoint);
    }

    private static bool IsUsable(SKTypeface typeface) => typeface is not null && typeface.Handle != IntPtr.Zero;

    private static string Printable(string name)
    {
        var characters = name.Trim().ToCharArray();
        for (var i = 0; i < characters.Length; i++)
        {
            if (char.IsControl(characters[i]))
            {
                characters[i] = ' ';
            }
        }

        var text = new string(characters);
        return text.Length > MaxNameLength ? text.Substring(0, MaxNameLength) + "..." : text;
    }

    private void Warn(string message)
    {
        if (_warnings.Count >= MaxWarnings || !_warnings.TryAdd(message, true))
        {
            return;
        }

        try
        {
            Trace.TraceWarning("{0}", "CodeBrix.SkiaSvg: a document asks for a font that is not there: " + message);
        }
        catch (Exception)
        {
            // An exception of a trace listener must not stop the drawing.
        }
    }

    private readonly record struct FaceStyle(int Weight, int Width, SKFontStyleSlant Slant)
    {
        public static FaceStyle Normal { get; } = new((int)SKFontStyleWeight.Normal, (int)SKFontStyleWidth.Normal, SKFontStyleSlant.Upright);

        public static FaceStyle Of(SKTypeface typeface) => new(typeface.FontWeight, typeface.FontWidth, typeface.FontSlant);

        // The order of CSS Fonts (Matching font styles): first the width, then the slant, then the weight.
        public int DistanceTo(FaceStyle face) =>
            (WidthDistance(face.Width) * 100_000) + (SlantDistance(face.Slant) * 10_000) + WeightDistance(face.Weight);

        // Normal and narrower look among the narrower faces first, wider ones among the wider faces.
        private int WidthDistance(int width)
        {
            var isPreferred = Width <= (int)SKFontStyleWidth.Normal ? width <= Width : width >= Width;
            return Math.Abs(width - Width) + (isPreferred ? 0 : 10);
        }

        private int SlantDistance(SKFontStyleSlant slant)
        {
            if (slant == Slant)
            {
                return 0;
            }

            return Slant == SKFontStyleSlant.Upright
                ? (slant == SKFontStyleSlant.Oblique ? 1 : 2)
                : (slant == SKFontStyleSlant.Upright ? 2 : 1);
        }

        // 400 to 500 look up to 500 first, then below, then above. Lighter ones look below first, bolder ones above.
        private int WeightDistance(int weight)
        {
            var difference = Math.Abs(weight - Weight);
            if (Weight is >= 400 and <= 500)
            {
                return weight >= Weight && weight <= 500 ? difference : weight < Weight ? 1000 + difference : 2000 + difference;
            }

            var isPreferred = Weight < 400 ? weight <= Weight : weight >= Weight;
            return difference + (isPreferred ? 0 : 1000);
        }
    }
}
