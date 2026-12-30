// Copyright (c) Wiesław Šoltés. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for details.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using HarfBuzzSharp;
using CodeBrix.SkiaSvg.Model.Services;
using CodeBrix.SkiaSvg.ShimSkiaSharp;
using CodeBrix.SkiaSvg.Model;
using Buffer = HarfBuzzSharp.Buffer;

using CodeBrix.SvgParse;
namespace CodeBrix.SkiaSvg; //Was previously: namespace Svg.Skia;

public partial class SkiaModel
{
    private const int HarfBuzzFontScale = 512;
    private const float MinimumStableTextMeasureSize = 16f;

    private bool TryDrawShapedText(
        SkiaSharp.SKCanvas canvas,
        string text,
        float x,
        float y,
        SkiaSharp.SKPaint paint,
        SkiaSharp.SKFont font,
        SkiaSharp.SKTextAlign textAlign)
    {
        if (!TryShapeText(text, x, y, font, rightToLeft: null, out var result))
        {
            return false;
        }

        using var builder = new SkiaSharp.SKTextBlobBuilder();

        var glyphs = new ushort[result.Codepoints.Length];
        for (var i = 0; i < result.Codepoints.Length; i++)
        {
            glyphs[i] = result.Codepoints[i];
        }

        builder.AddPositionedRun(glyphs, font, result.Points);
        using var textBlob = builder.Build();
        if (textBlob is null)
        {
            return false;
        }

        var xOffset = textAlign switch
        {
            SkiaSharp.SKTextAlign.Center => -(result.Width * 0.5f),
            SkiaSharp.SKTextAlign.Right => -result.Width,
            _ => 0f
        };

        canvas.DrawText(textBlob, xOffset, 0, paint);
        return true;
    }

    // The outline of the text as TryDrawShapedText draws it, or null when it cannot be shaped.
    internal SkiaSharp.SKPath GetShapedTextPath(string text, float x, float y, SkiaSharp.SKFont font)
    {
        if (!TryShapeText(text, x, y, font, rightToLeft: null, out var result))
        {
            return null;
        }

        using var builder = new SkiaSharp.SKPathBuilder();
        for (var i = 0; i < result.Codepoints.Length; i++)
        {
            using var glyphPath = font.GetGlyphPath(result.Codepoints[i]);
            if (glyphPath is not null)
            {
                builder.AddPath(glyphPath, result.Points[i].X, result.Points[i].Y);
            }
        }

        return builder.Detach();
    }

    internal float GetTextAdvance(string text, SkiaSharp.SKPaint paint, SkiaSharp.SKFont font)
    {
        if (TryCreateStableMeasureFont(font, out var stableFont, out var scaleDown))
        {
            using (stableFont)
            {
                if (TryShapeText(text, 0f, 0f, stableFont, rightToLeft: null, out var stableResult))
                {
                    return stableResult.Width * scaleDown;
                }

                return stableFont.MeasureText(text, paint) * scaleDown;
            }
        }

        if (TryShapeText(text, 0f, 0f, font, rightToLeft: null, out var result))
        {
            return result.Width;
        }

        return font.MeasureText(text, paint);
    }

    private static bool TryCreateStableMeasureFont(
        SkiaSharp.SKFont font,
        out SkiaSharp.SKFont stableFont,
        out float scaleDown)
    {
        stableFont = null!;
        scaleDown = 1f;
        if (font.Size <= 0f || font.Size >= MinimumStableTextMeasureSize)
        {
            return false;
        }

        var scaleUp = MinimumStableTextMeasureSize / font.Size;
        scaleDown = 1f / scaleUp;
        stableFont = new SkiaSharp.SKFont(font.Typeface, MinimumStableTextMeasureSize)
        {
            ScaleX = font.ScaleX,
            SkewX = font.SkewX,
            Subpixel = font.Subpixel,
            Edging = font.Edging,
            Embolden = font.Embolden
        };
        return true;
    }

    internal bool TryShapeGlyphRun(string text, SKPaint paint, out ShapedGlyphRun shapedRun)
    {
        return TryShapeGlyphRun(text, paint, rightToLeft: null, out shapedRun);
    }

    internal bool TryShapeGlyphRun(string text, SKPaint paint, bool? rightToLeft, out ShapedGlyphRun shapedRun)
    {
        shapedRun = default;
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        using var font = ToSKFont(paint);
        if (font is null || !TryShapeText(text, 0f, 0f, font, rightToLeft, out var result))
        {
            return false;
        }

        var points = new SKPoint[result.Points.Length];
        for (var i = 0; i < result.Points.Length; i++)
        {
            points[i] = new SKPoint(result.Points[i].X, result.Points[i].Y);
        }

        shapedRun = new ShapedGlyphRun(result.Codepoints, points, result.Clusters, result.Width);
        return true;
    }

    private bool TryShapeText(
        string text,
        float x,
        float y,
        SkiaSharp.SKFont font,
        bool? rightToLeft,
        out ShapedTextResult result)
    {
        if (string.IsNullOrEmpty(text) ||
            font.Typeface is null)
        {
            result = default;
            return false;
        }

        if (!HarfBuzzTextShaper.TryCreate(font.Typeface, out var shaper))
        {
            result = default;
            return false;
        }

        using (shaper)
        {
            result = shaper.Shape(text, x, y, font, rightToLeft);
        }

        return result.Codepoints.Length > 0;
    }

    private static Blob ToHarfBuzzBlob(SkiaSharp.SKStreamAsset asset)
    {
        if (asset is null)
        {
            throw new ArgumentNullException(nameof(asset));
        }

        var size = asset.Length;
        Blob blob;

        var memoryBase = asset.GetMemoryBase();
        if (memoryBase != IntPtr.Zero)
        {
            blob = new Blob(memoryBase, size, MemoryMode.ReadOnly, asset.Dispose);
        }
        else
        {
            var ptr = Marshal.AllocCoTaskMem(size);
            asset.Read(ptr, size);
            blob = new Blob(ptr, size, MemoryMode.ReadOnly, () =>
            {
                Marshal.FreeCoTaskMem(ptr);
                asset.Dispose();
            });
        }

        blob.MakeImmutable();
        return blob;
    }

    private readonly record struct ShapedTextResult(
        ushort[] Codepoints,
        SkiaSharp.SKPoint[] Points,
        int[] Clusters,
        float Width);

    private sealed class HarfBuzzTextShaper : IDisposable
    {
        private readonly Font _font;

        private HarfBuzzTextShaper(SkiaSharp.SKTypeface typeface, Font font)
        {
            Typeface = typeface ?? throw new ArgumentNullException(nameof(typeface));
            _font = font ?? throw new ArgumentNullException(nameof(font));
        }

        public static bool TryCreate(SkiaSharp.SKTypeface typeface, out HarfBuzzTextShaper shaper)
        {
            if (typeface is null)
            {
                throw new ArgumentNullException(nameof(typeface));
            }

            int index;
            var stream = typeface.OpenStream(out index);
            if (stream is null)
            {
                shaper = null!;
                return false;
            }

            using var blob = ToHarfBuzzBlob(stream);
            using var face = new Face(blob, index);
            face.Index = index;
            face.UnitsPerEm = typeface.UnitsPerEm;

            var font = new Font(face);
            font.SetScale(HarfBuzzFontScale, HarfBuzzFontScale);
            font.SetFunctionsOpenType();

            shaper = new HarfBuzzTextShaper(typeface, font);
            return true;
        }

        public SkiaSharp.SKTypeface Typeface { get; }

        public void Dispose()
        {
            _font.Dispose();
        }

        public ShapedTextResult Shape(string text, float xOffset, float yOffset, SkiaSharp.SKFont font, bool? rightToLeft)
        {
            if (string.IsNullOrEmpty(text))
            {
                return default;
            }

            var textSizeY = font.Size / HarfBuzzFontScale;
            var textSizeX = textSizeY * font.ScaleX;
            var startX = xOffset;

            var glyphs = new List<ushort>(text.Length);
            var points = new List<SkiaSharp.SKPoint>(text.Length);
            var clusters = new List<int>(text.Length);

            // HarfBuzz shapes one direction and one script at a time.
            //was previously: the whole text at once, by the script of its first letter, so the Arabic in a Latin text
            // was not joined and ran from left to right
            foreach (var (start, count, isRightToLeft) in GetRuns(text, rightToLeft))
            {
                using var buffer = new Buffer();
                buffer.ClusterLevel = ClusterLevel.Characters;
                buffer.AddUtf16(text, start, count);
                buffer.GuessSegmentProperties();
                if (isRightToLeft.HasValue)
                {
                    buffer.Direction = isRightToLeft.Value ? Direction.RightToLeft : Direction.LeftToRight;
                }

                _font.Shape(buffer);

                var length = buffer.Length;
                var glyphInfos = buffer.GlyphInfos;
                var glyphPositions = buffer.GlyphPositions;
                for (var i = 0; i < length; i++)
                {
                    glyphs.Add((ushort)glyphInfos[i].Codepoint);
                    clusters.Add((int)glyphInfos[i].Cluster);
                    points.Add(new SkiaSharp.SKPoint(
                        xOffset + (glyphPositions[i].XOffset * textSizeX),
                        yOffset - (glyphPositions[i].YOffset * textSizeY)));

                    xOffset += glyphPositions[i].XAdvance * textSizeX;
                    yOffset += glyphPositions[i].YAdvance * textSizeY;
                }
            }

            return new ShapedTextResult(glyphs.ToArray(), points.ToArray(), clusters.ToArray(), xOffset - startX);
        }

        private static List<(int Start, int Length, bool? IsRightToLeft)> GetRuns(string text, bool? rightToLeft)
        {
            var runs = new List<(int Start, int Length, bool? IsRightToLeft)>();
            var visualRuns = rightToLeft.HasValue ? null : BidiText.GetVisualRuns(text);
            if (visualRuns is null)
            {
                AddRunsByScript(runs, text, 0, text.Length, rightToLeft);
                return runs;
            }

            foreach (var run in visualRuns)
            {
                AddRunsByScript(runs, text, run.Start, run.Length, run.IsRightToLeft);
            }

            return runs;
        }

        // Cuts where a script begins that is shaped by rules of its own, for example Devanagari after Latin.
        private static void AddRunsByScript(List<(int Start, int Length, bool? IsRightToLeft)> runs, string text, int start, int length, bool? isRightToLeft)
        {
            var first = runs.Count;
            var runStart = start;
            Script? runScript = null;
            for (var i = start; i < start + length; i++)
            {
                var scalar = i + 1 < start + length && char.IsSurrogatePair(text[i], text[i + 1])
                    ? char.ConvertToUtf32(text[i], text[i + 1])
                    : text[i];
                var script = scalar < 0x0300 ? Script.Latin : UnicodeFunctions.Default.GetScript(scalar);
                if (scalar > char.MaxValue)
                {
                    i++;
                }

                if (script == Script.Common || script == Script.Inherited || script == Script.Unknown || (scalar < 0x0300 && !char.IsLetter((char)scalar)))
                {
                    continue;
                }

                if (IsSimple(script))
                {
                    script = Script.Latin;
                }

                if (runScript is { } current && current != script)
                {
                    var end = scalar > char.MaxValue ? i - 1 : i;
                    runs.Add((runStart, end - runStart, isRightToLeft));
                    runStart = end;
                }

                runScript = script;
            }

            runs.Add((runStart, start + length - runStart, isRightToLeft));
            if (isRightToLeft == true)
            {
                runs.Reverse(first, runs.Count - first);
            }
        }

        private static bool IsSimple(Script script)
        {
            return script == Script.Latin || script == Script.Greek || script == Script.Cyrillic || script == Script.Han ||
                   script == Script.Hiragana || script == Script.Katakana;
        }
    }
}
