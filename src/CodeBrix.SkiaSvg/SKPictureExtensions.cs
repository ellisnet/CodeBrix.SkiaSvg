// Copyright (c) Wiesław Šoltés. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for details.
using System.IO;

using CodeBrix.SvgParse;
namespace CodeBrix.SkiaSvg; //Was previously: namespace Svg.Skia;

/// <summary>Provides extension methods for <see cref="SkiaSharp.SKPicture"/> rendering and export.</summary>
public static class SKPictureExtensions
{
    /// <summary>
    /// The size of a picture that is drawn with the scale. A picture that does not begin at (0,0), which is one of a
    /// document without a size and a viewBox, gets whole pixels, so that its last row and column are not lost.
    /// </summary>
    internal static (float Width, float Height) GetSize(SkiaSharp.SKRect cullRect, float scaleX, float scaleY)
    {
        var width = cullRect.Width * scaleX;
        var height = cullRect.Height * scaleY;
        return cullRect.Left == 0f && cullRect.Top == 0f
            ? (width, height)
            : (RoundUp(width), RoundUp(height));
    }

    // Not for a difference that is only the rounding of the multiplication.
    private static float RoundUp(float value) => System.MathF.Ceiling(value - 0.001f);

    /// <summary>Draws the picture onto the specified canvas with a background color and scale. The left top corner of its <see cref="SkiaSharp.SKPicture.CullRect"/> comes to (0,0) of the canvas.</summary>
    /// <param name="skPicture">The picture to draw.</param>
    /// <param name="background">The background color.</param>
    /// <param name="scaleX">The horizontal scale factor.</param>
    /// <param name="scaleY">The vertical scale factor.</param>
    /// <param name="skCanvas">The canvas to draw on.</param>
    public static void Draw(this SkiaSharp.SKPicture skPicture, SkiaSharp.SKColor background, float scaleX, float scaleY, SkiaSharp.SKCanvas skCanvas)
    {
        skCanvas.Clear(background);
        skCanvas.Save();
        skCanvas.Scale(scaleX, scaleY);
        var cullRect = skPicture.CullRect;
        if (cullRect.Left != 0f || cullRect.Top != 0f)
        {
            //was previously: not moved, so what was left of or above (0,0) was cut off, and the rest stood too far right or down
            skCanvas.Translate(-cullRect.Left, -cullRect.Top);
        }
        skCanvas.DrawPicture(skPicture);
        skCanvas.Restore();
    }

    /// <summary>Converts the picture to a bitmap with the specified settings.</summary>
    /// <param name="skPicture">The picture to convert.</param>
    /// <param name="background">The background color.</param>
    /// <param name="scaleX">The horizontal scale factor.</param>
    /// <param name="scaleY">The vertical scale factor.</param>
    /// <param name="skColorType">The color type for the bitmap.</param>
    /// <param name="skAlphaType">The alpha type for the bitmap.</param>
    /// <param name="skColorSpace">The color space for the bitmap.</param>
    /// <returns>The bitmap, or <c>null</c> if dimensions are invalid.</returns>
    public static SkiaSharp.SKBitmap ToBitmap(this SkiaSharp.SKPicture skPicture, SkiaSharp.SKColor background, float scaleX, float scaleY, SkiaSharp.SKColorType skColorType, SkiaSharp.SKAlphaType skAlphaType, SkiaSharp.SKColorSpace skColorSpace)
    {
        var (width, height) = GetSize(skPicture.CullRect, scaleX, scaleY);
        if (!(width > 0) || !(height > 0))
        {
            return null;
        }
        var skImageInfo = new SkiaSharp.SKImageInfo((int)width, (int)height, skColorType, skAlphaType, skColorSpace);
        var skBitmap = new SkiaSharp.SKBitmap(skImageInfo);
        using var skCanvas = new SkiaSharp.SKCanvas(skBitmap);
        Draw(skPicture, background, scaleX, scaleY, skCanvas);
        return skBitmap;
    }

    /// <summary>Encodes the picture as an image and writes it to a stream.</summary>
    /// <param name="skPicture">The picture to encode.</param>
    /// <param name="stream">The stream to write to.</param>
    /// <param name="background">The background color.</param>
    /// <param name="format">The image encoding format.</param>
    /// <param name="quality">The encoding quality.</param>
    /// <param name="scaleX">The horizontal scale factor.</param>
    /// <param name="scaleY">The vertical scale factor.</param>
    /// <param name="skColorType">The color type.</param>
    /// <param name="skAlphaType">The alpha type.</param>
    /// <param name="skColorSpace">The color space.</param>
    /// <returns><c>true</c> if the image was written successfully; otherwise, <c>false</c>.</returns>
    public static bool ToImage(this SkiaSharp.SKPicture skPicture, Stream stream, SkiaSharp.SKColor background, SkiaSharp.SKEncodedImageFormat format, int quality, float scaleX, float scaleY, SkiaSharp.SKColorType skColorType, SkiaSharp.SKAlphaType skAlphaType, SkiaSharp.SKColorSpace skColorSpace)
    {
        using var skBitmap = skPicture.ToBitmap(background, scaleX, scaleY, skColorType, skAlphaType, skColorSpace);
        if (skBitmap is null)
        {
            return false;
        }
        using var skImage = SkiaSharp.SKImage.FromBitmap(skBitmap);
        using var skData = skImage.Encode(format, quality);
        if (skData is { })
        {
            skData.SaveTo(stream);
            return true;
        }
        return false;
    }

    /// <summary>Exports the picture as SVG to the specified file path.</summary>
    /// <param name="skPicture">The picture to export.</param>
    /// <param name="path">The file path to write to.</param>
    /// <param name="background">The background color.</param>
    /// <param name="scaleX">The horizontal scale factor.</param>
    /// <param name="scaleY">The vertical scale factor.</param>
    /// <returns><c>true</c> if the SVG was written successfully; otherwise (also when the file could not be opened), <c>false</c>.</returns>
    /// <exception cref="IOException">The file could not be written completely, for example on a full disk.</exception>
    public static bool ToSvg(this SkiaSharp.SKPicture skPicture, string path, SkiaSharp.SKColor background, float scaleX, float scaleY)
    {
        var (width, height) = GetSize(skPicture.CullRect, scaleX, scaleY);
        if (width <= 0 || height <= 0)
        {
            return false;
        }
        // Written in memory first, so that no half file is left and the return value says what happened.
        //was previously: written straight into an SKFileWStream on the path, which keeps its failures to itself, so true came back when nothing was written
        using var memory = new MemoryStream();
        if (!ToSvg(skPicture, memory, background, scaleX, scaleY))
        {
            return false;
        }
        return TryWriteFile(path, memory);
    }

    // False when the file cannot be opened; an exception when it cannot take the whole document.
    private static bool TryWriteFile(string path, MemoryStream document)
    {
        FileStream file;
        try
        {
            file = File.Create(path);
        }
        catch (System.Exception exception) when (exception is IOException or System.UnauthorizedAccessException)
        {
            return false;
        }

        using (file)
        {
            document.WriteTo(file);
        }
        return true;
    }

    /// <summary>Exports the picture as SVG to the specified stream.</summary>
    /// <param name="skPicture">The picture to export.</param>
    /// <param name="stream">The stream to write to.</param>
    /// <param name="background">The background color.</param>
    /// <param name="scaleX">The horizontal scale factor.</param>
    /// <param name="scaleY">The vertical scale factor.</param>
    /// <returns><c>true</c> if the SVG was written successfully; otherwise, <c>false</c>.</returns>
    /// <exception cref="System.Exception">The exception of the stream when it cannot take the document, for example an <see cref="IOException" />.</exception>
    public static bool ToSvg(this SkiaSharp.SKPicture skPicture, Stream stream, SkiaSharp.SKColor background, float scaleX, float scaleY)
    {
        var (width, height) = GetSize(skPicture.CullRect, scaleX, scaleY);
        if (width <= 0 || height <= 0)
        {
            return false;
        }
        // The canvas writes its last part when it is disposed, where an exception of the stream cannot come through.
        //was previously: the canvas wrote straight into the stream, and true came back when the stream did not take it
        using var memory = new MemoryStream();
        using (var skCanvas = SkiaSharp.SKSvgCanvas.Create(SkiaSharp.SKRect.Create(0, 0, width, height), memory))
        {
            Draw(skPicture, background, scaleX, scaleY, skCanvas);
        }
        memory.WriteTo(stream);
        return true;
    }

    /// <summary>Exports the picture as PDF to the specified file path.</summary>
    /// <param name="skPicture">The picture to export.</param>
    /// <param name="path">The file path to write to.</param>
    /// <param name="background">The background color.</param>
    /// <param name="scaleX">The horizontal scale factor.</param>
    /// <param name="scaleY">The vertical scale factor.</param>
    /// <returns><c>true</c> if the PDF was written successfully; otherwise (also when the file could not be opened), <c>false</c>.</returns>
    /// <exception cref="IOException">The file could not be written completely, for example on a full disk.</exception>
    public static bool ToPdf(this SkiaSharp.SKPicture skPicture, string path, SkiaSharp.SKColor background, float scaleX, float scaleY)
    {
        var (width, height) = GetSize(skPicture.CullRect, scaleX, scaleY);
        if (width <= 0 || height <= 0)
        {
            return false;
        }
        //was previously: written straight into an SKFileWStream on the path, which keeps its failures to itself, so true came back when nothing was written
        using var memory = new MemoryStream();
        if (!ToPdf(skPicture, memory, background, scaleX, scaleY))
        {
            return false;
        }
        return TryWriteFile(path, memory);
    }

    /// <summary>Exports the picture as PDF to the specified stream.</summary>
    /// <param name="skPicture">The picture to export.</param>
    /// <param name="stream">The stream to write to.</param>
    /// <param name="background">The background color.</param>
    /// <param name="scaleX">The horizontal scale factor.</param>
    /// <param name="scaleY">The vertical scale factor.</param>
    /// <returns><c>true</c> if the PDF was written successfully; otherwise, <c>false</c>.</returns>
    /// <exception cref="System.Exception">The exception of the stream when it cannot take the document, for example an <see cref="IOException" />.</exception>
    public static bool ToPdf(this SkiaSharp.SKPicture skPicture, Stream stream, SkiaSharp.SKColor background, float scaleX, float scaleY)
    {
        var (width, height) = GetSize(skPicture.CullRect, scaleX, scaleY);
        if (width <= 0 || height <= 0)
        {
            return false;
        }
        // SkiaSharp calls the stream from native code, where an exception of the stream ends the process.
        //was previously: the document wrote straight into the stream
        using var memory = new MemoryStream();
        using (var skDocument = SkiaSharp.SKDocument.CreatePdf(memory, SkiaSharp.SKDocument.DefaultRasterDpi))
        {
            using var skCanvas = skDocument.BeginPage(width, height);
            Draw(skPicture, background, scaleX, scaleY, skCanvas);
            skDocument.Close();
        }
        memory.WriteTo(stream);
        return true;
    }

    /// <summary>Exports the picture as XPS to the specified file path.</summary>
    /// <param name="skPicture">The picture to export.</param>
    /// <param name="path">The file path to write to.</param>
    /// <param name="background">The background color.</param>
    /// <param name="scaleX">The horizontal scale factor.</param>
    /// <param name="scaleY">The vertical scale factor.</param>
    /// <returns><c>true</c> if the XPS was written successfully; otherwise (also where Skia has no XPS backend - every platform but Windows), <c>false</c>.</returns>
    public static bool ToXps(this SkiaSharp.SKPicture skPicture, string path, SkiaSharp.SKColor background, float scaleX, float scaleY)
    {
        var (width, height) = GetSize(skPicture.CullRect, scaleX, scaleY);
        if (width <= 0 || height <= 0)
        {
            return false;
        }
        // Written in memory first: Skia has an XPS backend on Windows only, and where it has none no file is created.
        //was previously: the document was written straight into an SKFileWStream on the path, so where Skia has no XPS backend the file was created empty and the null document threw
        using var memory = new MemoryStream();
        if (!ToXps(skPicture, memory, background, scaleX, scaleY))
        {
            return false;
        }
        File.WriteAllBytes(path, memory.ToArray());
        return true;
    }

    /// <summary>Exports the picture as XPS to the specified stream.</summary>
    /// <param name="skPicture">The picture to export.</param>
    /// <param name="stream">The stream to write to.</param>
    /// <param name="background">The background color.</param>
    /// <param name="scaleX">The horizontal scale factor.</param>
    /// <param name="scaleY">The vertical scale factor.</param>
    /// <returns><c>true</c> if the XPS was written successfully; otherwise (also where Skia has no XPS backend - every platform but Windows), <c>false</c>.</returns>
    /// <exception cref="System.Exception">The exception of the stream when it cannot take the document, for example an <see cref="IOException" />.</exception>
    public static bool ToXps(this SkiaSharp.SKPicture skPicture, Stream stream, SkiaSharp.SKColor background, float scaleX, float scaleY)
    {
        var (width, height) = GetSize(skPicture.CullRect, scaleX, scaleY);
        if (width <= 0 || height <= 0)
        {
            return false;
        }
        // In memory first, for the same reason as in ToPdf.
        using var memory = new MemoryStream();
        using var skDocument = SkiaSharp.SKDocument.CreateXps(memory, SkiaSharp.SKDocument.DefaultRasterDpi);
        if (skDocument is null) //was previously: no check - SKDocument.CreateXps returns null where Skia has no XPS backend (everywhere but Windows), and BeginPage then threw
        {
            return false;
        }
        using var skCanvas = skDocument.BeginPage(width, height);
        Draw(skPicture, background, scaleX, scaleY, skCanvas);
        skDocument.Close();
        memory.WriteTo(stream);
        return true;
    }
}
