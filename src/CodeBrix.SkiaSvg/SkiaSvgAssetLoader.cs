// Copyright (c) Wiesław Šoltés. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for details.
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using CodeBrix.SkiaSvg.TypefaceProviders;

using CodeBrix.SvgParse;
namespace CodeBrix.SkiaSvg; //Was previously: namespace Svg.Skia;

/// <summary>
/// Asset loader implementation using SkiaSharp types.
/// </summary>
public partial class SkiaSvgAssetLoader : Model.ISvgAssetLoader, Model.ISvgTextReferenceRenderingOptions, Model.ISvgTextRunTypefaceResolver, Model.ISvgTextGlyphRunResolver, Model.ISvgTextDirectedGlyphRunResolver, Model.Services.ISvgExternalResourceOptions
{
    private readonly SkiaModel _skiaModel;

    /// <summary>
    /// Initializes a new instance of <see cref="SkiaSvgAssetLoader"/>.
    /// </summary>
    /// <param name="skiaModel">Model used to convert font data.</param>
    public SkiaSvgAssetLoader(SkiaModel skiaModel)
    {
        _skiaModel = skiaModel;
    }

    /// <inheritdoc />
    public bool EnableSvgFonts => _skiaModel.Settings.EnableSvgFonts;

    /// <inheritdoc />
    public bool EnableTextReferences => _skiaModel.Settings.EnableTextReferences;

    bool Model.Services.ISvgExternalResourceOptions.EnableExternalResources => _skiaModel.Settings.EnableExternalResources;

    /// <inheritdoc />
    /// <exception cref="System.IO.InvalidDataException">The data is not a picture this library can read.</exception>
    public ShimSkiaSharp.SKImage LoadImage(System.IO.Stream stream)
    {
        var data = ShimSkiaSharp.SKImage.FromStream(stream);
        using var image = SkiaSharp.SKImage.FromEncodedData(data)
            ?? throw new System.IO.InvalidDataException("The data is not a picture this library can read."); //was previously: a NullReferenceException in the next line
        return new ShimSkiaSharp.SKImage { Data = data, Width = image.Width, Height = image.Height };
    }

    /// <inheritdoc />
    public List<Model.TypefaceSpan> FindTypefaces(string text, ShimSkiaSharp.SKPaint paintPreferredTypeface)
    {
        var ret = new List<Model.TypefaceSpan>();

        if (text is null || string.IsNullOrEmpty(text))
        {
            return ret;
        }

        EnsureTypefaceProviderCaches();

        var preferredTypeface = paintPreferredTypeface.Typeface;
        var weight = GetWeight(preferredTypeface);
        var width = _skiaModel.ToSKFontStyleWidth(preferredTypeface?.FontWidth ?? ShimSkiaSharp.SKFontStyleWidth.Normal);
        var slant = _skiaModel.ToSKFontStyleSlant(preferredTypeface?.FontSlant ?? ShimSkiaSharp.SKFontStyleSlant.Upright);
        var preferredFamily = preferredTypeface?.FamilyName;
        System.Func<int, SkiaSharp.SKTypeface> matchCharacter = codepoint =>
            MatchCharacter(preferredFamily, weight, width, slant, codepoint);

        using var runningPaint = _skiaModel.ToSKPaint(paintPreferredTypeface);
        using var runningFont = _skiaModel.ToSKFont(paintPreferredTypeface);
        if (runningPaint is null)
        {
            return ret;
        }

        var currentTypefaceStartIndex = 0;
        var i = 0;

        void YieldCurrentTypefaceText()
        {
            var currentTypefaceText = text.Substring(currentTypefaceStartIndex, i - currentTypefaceStartIndex);

            ret.Add(new(currentTypefaceText, _skiaModel.GetTextAdvance(currentTypefaceText, runningPaint, runningFont),
                ToShimTypeface(runningFont.Typeface, weight, width, slant)));
        }

        for (; i < text.Length; i++)
        {
            // A joiner in front is in the font of the letter after it.
            var letterIndex = i;
            while (i == 0 && letterIndex + 1 < text.Length && IsInvisibleJoiner(text[letterIndex]))
            {
                letterIndex++;
            }

            var typeface = matchCharacter(char.ConvertToUtf32(text, letterIndex));
            if (runningFont.Typeface is { } currentTypeface &&
                char.IsWhiteSpace(text, i))
            {
                // Keep whitespace in the active span so bidi/shaping stays attached to the
                // surrounding script run instead of splitting on a font fallback for spaces.
                typeface = currentTypeface;
            }
            else if (i > 0 &&
                     runningFont.Typeface is { } markedTypeface &&
                     ExtendsPreviousCharacter(text, i) &&
                     (IsInvisibleJoiner(text[i]) || runningFont.ContainsGlyph(char.ConvertToUtf32(text, i))))
            {
                // A mark, a joiner and what it joins stay in the font of the letter they belong to.
                //was previously: a font was looked up for each of them, which broke accents and joined emoji apart
                typeface = markedTypeface;
            }

            if (i == 0)
            {
                runningFont.Typeface = typeface;
            }
            else if (runningFont.Typeface is null
                     && typeface is { } || runningFont.Typeface is { }
                     && typeface is null || runningFont.Typeface is { } l
                     && typeface is { } r
                     && (l.FamilyName, l.FontWeight, l.FontWidth, l.FontSlant) != (r.FamilyName, r.FontWeight, r.FontWidth, r.FontSlant))
            {
                YieldCurrentTypefaceText();

                currentTypefaceStartIndex = i;
                runningFont.Typeface = typeface;
            }

            if (char.IsHighSurrogate(text[i]))
            {
                i++;
            }
        }

        YieldCurrentTypefaceText();

        return ret;
    }

    private static bool ExtendsPreviousCharacter(string text, int index)
    {
        return IsInvisibleJoiner(text[index]) ||
               text[index - 1] == '\u200D' ||
               System.Globalization.CharUnicodeInfo.GetUnicodeCategory(text, index) is
                   System.Globalization.UnicodeCategory.NonSpacingMark or
                   System.Globalization.UnicodeCategory.SpacingCombiningMark or
                   System.Globalization.UnicodeCategory.EnclosingMark;
    }

    // The zero width joiner and non-joiner and the variation selectors draw nothing themselves.
    private static bool IsInvisibleJoiner(char value) => value is '\u200C' or '\u200D' or >= '\uFE00' and <= '\uFE0F';

    /// <inheritdoc />
    public ShimSkiaSharp.SKTypeface FindRunTypeface(string text, ShimSkiaSharp.SKPaint paintPreferredTypeface)
    {
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        EnsureTypefaceProviderCaches();

        var codepoints = CollectDistinctRenderableCodepoints(text);
        if (codepoints.Count == 0)
        {
            return paintPreferredTypeface.Typeface;
        }

        var preferredTypeface = paintPreferredTypeface.Typeface;
        var preferredWeight = GetWeight(preferredTypeface);
        var preferredWidth = _skiaModel.ToSKFontStyleWidth(preferredTypeface?.FontWidth ?? ShimSkiaSharp.SKFontStyleWidth.Normal);
        var preferredSlant = _skiaModel.ToSKFontStyleSlant(preferredTypeface?.FontSlant ?? ShimSkiaSharp.SKFontStyleSlant.Upright);
        var preferredFamily = preferredTypeface?.FamilyName;

        var candidates = new List<SkiaSharp.SKTypeface>();
        void AddCandidate(SkiaSharp.SKTypeface candidate)
        {
            if (candidate is null || candidate.Handle == IntPtr.Zero)
            {
                return;
            }

            for (var i = 0; i < candidates.Count; i++)
            {
                var existing = candidates[i];
                if (existing is not null &&
                    (existing.FamilyName, existing.FontWeight, existing.FontWidth, existing.FontSlant) ==
                    (candidate.FamilyName, candidate.FontWeight, candidate.FontWidth, candidate.FontSlant))
                {
                    return;
                }
            }

            candidates.Add(candidate);
        }

        using var preferredFont = _skiaModel.ToSKFont(paintPreferredTypeface);
        AddCandidate(preferredFont?.Typeface);

        var spans = FindTypefaces(text, paintPreferredTypeface);
        for (var i = 0; i < spans.Count; i++)
        {
            AddCandidate(_skiaModel.ToSKTypeface(spans[i].Typeface));
        }

        for (var i = 0; i < codepoints.Count; i++)
        {
            AddCandidate(MatchCharacter(preferredFamily, preferredWeight, preferredWidth, preferredSlant, codepoints[i]));
            AddCandidate(MatchCharacter(null, preferredWeight, preferredWidth, preferredSlant, codepoints[i]));
        }

        for (var i = 0; i < candidates.Count; i++)
        {
            var candidate = candidates[i];
            if (CanRenderAllCodepoints(candidate, codepoints))
            {
                return ToShimTypeface(candidate, preferredWeight, preferredWidth, preferredSlant);
            }
        }

        return null;
    }

    /// <inheritdoc />
    public ShimSkiaSharp.SKFontMetrics GetFontMetrics(ShimSkiaSharp.SKPaint paint)
    {
        using var font = _skiaModel.ToSKFont(paint);
        if (font is null)
        {
            return default;
        }

        font.GetFontMetrics(out var skMetrics);
        return new ShimSkiaSharp.SKFontMetrics
        {
            Top = skMetrics.Top,
            Ascent = skMetrics.Ascent,
            Descent = skMetrics.Descent,
            Bottom = skMetrics.Bottom,
            Leading = skMetrics.Leading,
            StrikeoutPosition = skMetrics.StrikeoutPosition,
            StrikeoutThickness = skMetrics.StrikeoutThickness,
            UnderlinePosition = skMetrics.UnderlinePosition,
            UnderlineThickness = skMetrics.UnderlineThickness
        };
    }

    /// <inheritdoc />
    public float MeasureText(string text, ShimSkiaSharp.SKPaint paint, ref ShimSkiaSharp.SKRect bounds)
    {
        var skPaint = GetCachedPaint(paint);
        using var font = _skiaModel.ToSKFont(paint);
        if (skPaint is null || font is null || text is null)
        {
            bounds = default;
            return 0f;
        }

        var skBounds = new SkiaSharp.SKRect();
        font.MeasureText(text, out skBounds, skPaint);
        var width = _skiaModel.GetTextAdvance(text, skPaint, font);
        bounds = new ShimSkiaSharp.SKRect(skBounds.Left, skBounds.Top, skBounds.Right, skBounds.Bottom);
        return width;
    }

    /// <inheritdoc />
    public bool TryShapeGlyphRun(string text, ShimSkiaSharp.SKPaint paint, out Model.ShapedGlyphRun shapedRun)
    {
        return _skiaModel.TryShapeGlyphRun(text, paint, out shapedRun);
    }

    /// <inheritdoc />
    public bool TryShapeGlyphRun(string text, ShimSkiaSharp.SKPaint paint, bool rightToLeft, out Model.ShapedGlyphRun shapedRun)
    {
        return _skiaModel.TryShapeGlyphRun(text, paint, rightToLeft, out shapedRun);
    }

    /// <inheritdoc />
    public ShimSkiaSharp.SKPath GetTextPath(string text, ShimSkiaSharp.SKPaint paint, float x, float y)
    {
        using var font = _skiaModel.ToSKFont(paint);
        if (font is null || text is null)
        {
            return null;
        }

        // The same glyphs at the same places as when the text is drawn.
        //was previously: font.GetTextPath, which knows neither kerning nor ligatures, so a text used as a clip
        // path was wider than the same text when drawn
        using var skPath = _skiaModel.GetShapedTextPath(text, x, y, font) ??
                           font.GetTextPath(text, new SkiaSharp.SKPoint(x, y));
        return _skiaModel.FromSKPath(skPath);
    }

    private void EnsureTypefaceProviderCaches()
    {
        var providers = _skiaModel.Settings.TypefaceProviders;
        var hash = SkiaModel.ComputeTypefaceProviderHash(_skiaModel.Settings);
        if (!ReferenceEquals(providers, _providerStateList) || hash != _providerStateHash)
        {
            _providerStateList = providers;
            _providerStateHash = hash;
            _matchCharacterCache.Clear();
            _providerTypefaceCache.Clear();
            ClearPaintCache();
        }
    }

    private void ClearPaintCache()
    {
        lock (_paintCacheLock)
        {
            foreach (var weak in _paintCacheRefs)
            {
                if (weak.TryGetTarget(out var paint) && paint.Handle != IntPtr.Zero)
                {
                    paint.Dispose();
                }
            }

            _paintCacheRefs.Clear();
            _paintCache = new ConditionalWeakTable<ShimSkiaSharp.SKPaint, CachedSkPaint>();
        }
    }

    private void TrimPaintCacheRefsIfNeeded()
    {
        if (_paintCacheRefs.Count <= PaintCacheRefTrimThreshold)
        {
            return;
        }

        for (var i = _paintCacheRefs.Count - 1; i >= 0; i--)
        {
            var weak = _paintCacheRefs[i];
            if (!weak.TryGetTarget(out var paint) || paint.Handle == IntPtr.Zero)
            {
                _paintCacheRefs.RemoveAt(i);
            }
        }
    }

    private SkiaSharp.SKPaint GetCachedPaint(ShimSkiaSharp.SKPaint paint)
    {
        EnsureTypefaceProviderCaches();

        var signature = new PaintSignature(paint);
        lock (_paintCacheLock)
        {
            if (_paintCache.TryGetValue(paint, out var cached))
            {
                if (cached.Paint.Handle != IntPtr.Zero && cached.Signature.Equals(signature))
                {
                    return cached.Paint;
                }

                cached.Dispose();
                _paintCache.Remove(paint);
            }

            var skPaint = _skiaModel.ToSKPaint(paint);
            if (skPaint is null)
            {
                return null;
            }

            _paintCache.Add(paint, new CachedSkPaint(signature, skPaint));
            _paintCacheRefs.Add(new WeakReference<SkiaSharp.SKPaint>(skPaint));
            TrimPaintCacheRefsIfNeeded();
            return skPaint;
        }
    }

    private void TrimCachesIfNeeded()
    {
        if (_matchCharacterCache.Count > MatchCharacterCacheLimit)
        {
            _matchCharacterCache.Clear();
        }

        if (_providerTypefaceCache.Count > ProviderTypefaceCacheLimit)
        {
            _providerTypefaceCache.Clear();
        }
    }

    private SkiaSharp.SKTypeface MatchCharacter(
        string familyName,
        SkiaSharp.SKFontStyleWeight weight,
        SkiaSharp.SKFontStyleWidth width,
        SkiaSharp.SKFontStyleSlant slant,
        int codepoint)
    {
        var normalizedFamily = familyName;
        var key = new MatchCharacterKey(normalizedFamily, weight, width, slant, codepoint);
        if (_matchCharacterCache.TryGetValue(key, out var cached))
        {
            // A stored null is an answer too: no font has the character. Only a disposed typeface is looked for again.
            //was previously: a stored null was looked for again, so the same character searched the fonts each time
            if (cached is null || cached.Handle != IntPtr.Zero)
            {
                return cached;
            }

            _matchCharacterCache.TryRemove(key, out _);
        }

        var registeredFonts = _skiaModel.RegisteredFonts;
        var hasRegisteredFonts = registeredFonts.Any;
        if (registeredFonts.AreTheOnlyFonts)
        {
            //was previously: a registered font counted only in exactly the style asked for, and the system had the rest
            var registered = registeredFonts.FindForCharacter(normalizedFamily, weight, width, slant, codepoint);
            _matchCharacterCache.TryAdd(key, registered);
            TrimCachesIfNeeded();
            return registered;
        }

        var typeface = hasRegisteredFonts && normalizedFamily is not null
            ? registeredFonts.FindInFamilies(normalizedFamily, weight, width, slant, codepoint)
            : null;
        typeface ??= TryMatchCharacterFromCustomProviders(normalizedFamily, weight, width, slant, codepoint);
        if (typeface is null && normalizedFamily is not null)
        {
            foreach (var candidate in SkiaModel.EnumerateFontFamilyCandidates(normalizedFamily, browserCompatible: true))
            {
                if (IsGenericFamilyName(candidate))
                {
                    continue;
                }

                var matchedFamily = SkiaSharp.SKFontManager.Default.MatchFamily(
                    candidate,
                    new SkiaSharp.SKFontStyle(weight, width, slant));
                if (matchedFamily is null ||
                    matchedFamily.Handle == IntPtr.Zero ||
                    !string.Equals(matchedFamily.FamilyName, candidate, StringComparison.OrdinalIgnoreCase))
                {
                    matchedFamily?.Dispose();
                    continue;
                }

                matchedFamily.Dispose();
                typeface = SkiaSharp.SKFontManager.Default.MatchCharacter(
                    candidate,
                    weight,
                    width,
                    slant,
                    null,
                    codepoint);

                if (typeface is { })
                {
                    break;
                }
            }

            if (typeface is null && ShouldUseSerifDefaultFallback(codepoint))
            {
                // Browsers fall back from an unresolved named family to the CSS initial serif default
                // for Latin/common text before they abandon family preferences entirely. Complex scripts
                // still rely on platform fallback so rows like the Arabic font fixtures can pick the same
                // per-script faces Chrome uses.
                foreach (var candidate in SkiaModel.EnumerateFontFamilyCandidates("serif", browserCompatible: true))
                {
                    if (IsGenericFamilyName(candidate))
                    {
                        continue;
                    }

                    var matchedFamily = SkiaSharp.SKFontManager.Default.MatchFamily(
                        candidate,
                        new SkiaSharp.SKFontStyle(weight, width, slant));
                    if (matchedFamily is null ||
                        matchedFamily.Handle == IntPtr.Zero ||
                        !string.Equals(matchedFamily.FamilyName, candidate, StringComparison.OrdinalIgnoreCase))
                    {
                        matchedFamily?.Dispose();
                        continue;
                    }

                    matchedFamily.Dispose();
                    typeface = SkiaSharp.SKFontManager.Default.MatchCharacter(
                        candidate,
                        weight,
                        width,
                        slant,
                        null,
                        codepoint);

                    if (typeface is { })
                    {
                        break;
                    }
                }
            }
        }

        if (typeface is null && hasRegisteredFonts)
        {
            typeface = registeredFonts.FindInAll(weight, width, slant, codepoint);
        }

        if (typeface is null)
        {
            typeface = SkiaSharp.SKFontManager.Default.MatchCharacter(codepoint);
        }

        if (typeface is { } && typeface.Handle == IntPtr.Zero)
        {
            typeface = null;
        }

        typeface = InsteadOfSystemFont(typeface, weight, width, slant, codepoint);
        _matchCharacterCache.TryAdd(key, typeface);
        TrimCachesIfNeeded();
        return typeface;
    }

    private SkiaSharp.SKTypeface InsteadOfSystemFont(
        SkiaSharp.SKTypeface typeface,
        SkiaSharp.SKFontStyleWeight weight,
        SkiaSharp.SKFontStyleWidth width,
        SkiaSharp.SKFontStyleSlant slant,
        int codepoint)
    {
        var registered = _skiaModel.RegisteredFonts.InsteadOf(typeface, weight, width, slant);
        return ReferenceEquals(registered, typeface) || CanRenderAllCodepoints(registered, [codepoint]) ? registered : typeface;
    }

    // A registered font can have a weight between those of the enumeration.
    private SkiaSharp.SKFontStyleWeight GetWeight(ShimSkiaSharp.SKTypeface typeface)
    {
        var weight = typeface?.FontWeight ?? ShimSkiaSharp.SKFontStyleWeight.Normal;
        return _skiaModel.RegisteredFonts.Any
            ? (SkiaSharp.SKFontStyleWeight)weight
            : _skiaModel.ToSKFontStyleWeight(weight);
    }

    private static bool IsGenericFamilyName(string familyName)
    {
        return familyName.Equals("serif", StringComparison.OrdinalIgnoreCase) ||
               familyName.Equals("sans-serif", StringComparison.OrdinalIgnoreCase) ||
               familyName.Equals("monospace", StringComparison.OrdinalIgnoreCase) ||
               familyName.Equals("cursive", StringComparison.OrdinalIgnoreCase) ||
               familyName.Equals("fantasy", StringComparison.OrdinalIgnoreCase);
    }

    private static bool ShouldUseSerifDefaultFallback(int codepoint)
    {
        if (codepoint <= 0x024F)
        {
            return true;
        }

        return codepoint is >= 0x0370 and <= 0x03FF ||
               codepoint is >= 0x1E00 and <= 0x1EFF;
    }

    private static List<int> CollectDistinctRenderableCodepoints(string text)
    {
        var codepoints = new List<int>();
        for (var i = 0; i < text.Length; i++)
        {
            var codepoint = char.ConvertToUtf32(text, i);
            if (char.IsWhiteSpace(text, i) || IsInvisibleJoiner(text[i]))
            {
                if (char.IsHighSurrogate(text[i]))
                {
                    i++;
                }

                continue;
            }

            if (!codepoints.Contains(codepoint))
            {
                codepoints.Add(codepoint);
            }

            if (char.IsHighSurrogate(text[i]))
            {
                i++;
            }
        }

        return codepoints;
    }

    private static bool CanRenderAllCodepoints(SkiaSharp.SKTypeface typeface, IReadOnlyList<int> codepoints)
    {
        if (typeface is null || typeface.Handle == IntPtr.Zero)
        {
            return false;
        }

        using var font = new SkiaSharp.SKFont(typeface);
        for (var i = 0; i < codepoints.Count; i++)
        {
            if (!font.ContainsGlyph(codepoints[i]))
            {
                return false;
            }
        }

        return true;
    }

    private ShimSkiaSharp.SKTypeface ToShimTypeface(
        SkiaSharp.SKTypeface typeface,
        SkiaSharp.SKFontStyleWeight weight,
        SkiaSharp.SKFontStyleWidth width,
        SkiaSharp.SKFontStyleSlant slant)
    {
        if (typeface is null || typeface.Handle == IntPtr.Zero)
        {
            return null;
        }

        // The style that was asked for, when it leads to the same registered face again: bold text in a face that is not
        // bold is made bold when it is drawn (SkiaModel.ApplyTypefaceAdjustments).
        if (_skiaModel.RegisteredFonts.Any &&
            ReferenceEquals(_skiaModel.RegisteredFonts.FindInFamily(typeface.FamilyName, weight, width, slant), typeface))
        {
            return ShimSkiaSharp.SKTypeface.FromFamilyName(
                typeface.FamilyName,
                (ShimSkiaSharp.SKFontStyleWeight)weight,
                (ShimSkiaSharp.SKFontStyleWidth)width,
                (ShimSkiaSharp.SKFontStyleSlant)slant);
        }

        // SkiaSharp provides int properties here. Let's just assume our
        // ShimSkiaSharp defines the same values as SkiaSharp and convert directly
        return ShimSkiaSharp.SKTypeface.FromFamilyName(
            typeface.FamilyName,
            (ShimSkiaSharp.SKFontStyleWeight)typeface.FontWeight,
            (ShimSkiaSharp.SKFontStyleWidth)typeface.FontWidth,
            (ShimSkiaSharp.SKFontStyleSlant)typeface.FontSlant);
    }

    private SkiaSharp.SKTypeface GetProviderTypeface(
        ITypefaceProvider provider,
        string familyName,
        SkiaSharp.SKFontStyleWeight weight,
        SkiaSharp.SKFontStyleWidth width,
        SkiaSharp.SKFontStyleSlant slant)
    {
        var key = new ProviderTypefaceKey(provider, familyName, weight, width, slant);
        if (_providerTypefaceCache.TryGetValue(key, out var cached))
        {
            // A stored null is an answer too: the provider has no such family. Only a disposed typeface is looked for again.
            //was previously: a stored null was looked for again, so each new character of a text searched the fonts anew
            if (cached is null || cached.Handle != IntPtr.Zero)
            {
                return cached;
            }

            _providerTypefaceCache.TryRemove(key, out _);
        }

        var typeface = provider.FromFamilyName(familyName, weight, width, slant);
        if (typeface is { } && typeface.Handle == IntPtr.Zero)
        {
            typeface = null;
        }
        _providerTypefaceCache.TryAdd(key, typeface);
        TrimCachesIfNeeded();
        return typeface;
    }

    /// <summary>
    /// Attempts to find a typeface from custom providers that can render the specified character.
    /// </summary>
    /// <param name="familyName">The preferred font family name.</param>
    /// <param name="weight">The font weight.</param>
    /// <param name="width">The font width.</param>
    /// <param name="slant">The font slant.</param>
    /// <param name="codepoint">The character codepoint to match.</param>
    /// <returns>A matching typeface from custom providers, or null if none found.</returns>
    private SkiaSharp.SKTypeface TryMatchCharacterFromCustomProviders(string familyName, SkiaSharp.SKFontStyleWeight weight, SkiaSharp.SKFontStyleWidth width, SkiaSharp.SKFontStyleSlant slant, int codepoint)
    {
        if (_skiaModel.Settings.TypefaceProviders is null || _skiaModel.Settings.TypefaceProviders.Count == 0)
        {
            return null;
        }

        var familyKey = familyName ?? "Default";
        foreach (var provider in _skiaModel.Settings.TypefaceProviders)
        {
            var typeface = GetProviderTypeface(provider, familyKey, weight, width, slant);
            if (typeface is { })
            {
                using var font = new SkiaSharp.SKFont(typeface);
                if (font.ContainsGlyph(codepoint))
                {
                    return typeface;
                }
            }
        }

        return null;
    }
}
