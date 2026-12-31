using System.IO;
using CodeBrix.SkiaSvg.TypefaceProviders;

using CodeBrix.SvgParse;
namespace CodeBrix.SkiaSvg.Tests.Common; //Was previously: namespace Svg.Skia.UnitTests.Common;

public abstract class SvgUnitTest
{
    protected static string GetFontsPath(string name)
        => Path.Combine("Assets", "Fonts", name);

    // The registered fonts, and those of the system for everything else, the generic families included.
    protected void SetTypefaceProvidersBesideSystemFonts(SKSvgSettings settings)
    {
        settings.EnableSystemFonts = true;
        AddFonts(settings);
    }

    protected void SetTypefaceProviders(SKSvgSettings settings)
    {
        AddFonts(settings);
        if (settings.TypefaceProviders is { })
        {
            // The generic families, and the font of families that are not here, as in the resvg suite.
            settings.TypefaceProviders.Insert(0, new CustomTypefaceProvider(GetFontsPath("SedgwickAveDisplay-Regular.ttf")) { FamilyName = "fantasy" });
            settings.TypefaceProviders.Insert(0, new CustomTypefaceProvider(GetFontsPath("Yellowtail-Regular.ttf")) { FamilyName = "cursive" });
            settings.TypefaceProviders.Insert(0, new CustomTypefaceProvider(GetFontsPath("NotoMono-Regular.ttf")) { FamilyName = "monospace" });
            settings.TypefaceProviders.Insert(0, new CustomTypefaceProvider(GetFontsPath("NotoSerif-Regular.ttf")) { FamilyName = "serif" });
            settings.TypefaceProviders.Insert(0, new CustomTypefaceProvider(GetFontsPath("NotoSans-Bold.ttf")) { FamilyName = "sans-serif" });
            settings.TypefaceProviders.Insert(0, new CustomTypefaceProvider(GetFontsPath("NotoSans-Regular.ttf")) { FamilyName = "sans-serif" });
        }
    }

    private static void AddFonts(SKSvgSettings settings)
    {
        if (settings.TypefaceProviders is { })
        {
            settings.TypefaceProviders.Insert(0, new CustomTypefaceProvider(GetFontsPath("Amiri-Regular.ttf")));
            settings.TypefaceProviders.Insert(0, new CustomTypefaceProvider(GetFontsPath("MPLUS1p-Regular.ttf")));
            settings.TypefaceProviders.Insert(0, new CustomTypefaceProvider(GetFontsPath("NotoEmoji-Regular.ttf")));
            settings.TypefaceProviders.Insert(0, new CustomTypefaceProvider(GetFontsPath("NotoMono-Regular.ttf")));
            settings.TypefaceProviders.Insert(0, new CustomTypefaceProvider(GetFontsPath("NotoSans-Black.ttf")));
            settings.TypefaceProviders.Insert(0, new CustomTypefaceProvider(GetFontsPath("NotoSans-Bold.ttf")));
            settings.TypefaceProviders.Insert(0, new CustomTypefaceProvider(GetFontsPath("NotoSans-Italic.ttf")));
            settings.TypefaceProviders.Insert(0, new CustomTypefaceProvider(GetFontsPath("NotoSans-Light.ttf")));
            settings.TypefaceProviders.Insert(0, new CustomTypefaceProvider(GetFontsPath("NotoSans-Regular.ttf")));
            settings.TypefaceProviders.Insert(0, new CustomTypefaceProvider(GetFontsPath("NotoSans-Thin.ttf")));
            settings.TypefaceProviders.Insert(0, new CustomTypefaceProvider(GetFontsPath("NotoSerif-Regular.ttf")));
            settings.TypefaceProviders.Insert(0, new CustomTypefaceProvider(GetFontsPath("SedgwickAveDisplay-Regular.ttf")));
            settings.TypefaceProviders.Insert(0, new CustomTypefaceProvider(GetFontsPath("SourceSansPro-Regular.ttf")));
            settings.TypefaceProviders.Insert(0, new CustomTypefaceProvider(GetFontsPath("Yellowtail-Regular.ttf")));
        }
    }
}
