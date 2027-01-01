================================================================================
MAINTAINER-README: CodeBrix.SkiaSvg
Notes for people and agents MAINTAINING this repository - not for package
consumers
================================================================================

If you are CONSUMING the NuGet package, stop reading and open AGENT-README.txt
instead. Everything below is about the repository itself: how it is laid out,
how it builds, how it is tested, how it is packaged, and the conventions the
source follows.


PURPOSE AND SCOPE
=================
This repository produces exactly one NuGet package:

    PackageId:  CodeBrix.SkiaSvg.MitLicenseForever
    Assembly:   CodeBrix.SkiaSvg
    Project:    src/CodeBrix.SkiaSvg/CodeBrix.SkiaSvg.csproj
    License:    MIT
    Consumer documentation: AGENT-README.txt (repo root)

The library is an SVG loading/rendering stack over SkiaSharp: a parser-facing
model layer, an intermediate drawing model (ShimSkiaSharp), a retained scene
graph, SMIL animation, native composition, pointer interaction, and export.
The SVG DOM itself comes from the separate CodeBrix.SvgParse package.


REPOSITORY LAYOUT
=================
    src/CodeBrix.SkiaSvg/            the library project (the only packable
                                     project in the repo)
      (root)                         SKSvg (partial across .Model, .HitTest,
                                     .SceneGraph, .NativeComposition,
                                     .Interaction, .AnimationLayers),
                                     SKSvgSettings, SKSvgDrawEventArgs,
                                     SkiaModel (+ .Caching, .TextShaping),
                                     SkiaSvgAssetLoader (+ .Caching),
                                     SKPictureExtensions, InternalsVisibleTo.cs
      Animation/                     SvgAnimationClock, SvgAnimationController,
                                     SvgAnimationParser, SvgAnimationSpline,
                                     SvgAnimationFrameState,
                                     SvgAnimationHostBackend(+Capabilities/
                                     Resolution/Resolver),
                                     SvgAnimationInvalidation,
                                     SvgNativeCompositionScene,
                                     SvgPointerEventType
      Interaction/                   SvgInteractionDispatcher and the pointer
                                     input/event/result types
      Model/                         ISvgAssetLoader and the text-shaping seam,
                                     SvgParameters, DrawAttributes,
                                     GradientMesh, filter contexts/results
      Model/Editing/                 SvgDocumentEditingExtensions
      Model/Services/                SvgService, PaintingService, PathingService,
                                     TransformsService, MaskingService,
                                     FilterEffectsService,
                                     GeometryHitTestService,
                                     GradientMeshService,
                                     SvgPatternPaintStateResolver,
                                     VectorDrawableConverter
      SceneGraph/                    SvgSceneCompiler, SvgSceneRuntime,
                                     SvgSceneRenderer, SvgSceneDocument,
                                     SvgSceneNode(+Kind), SvgSceneResource
                                     (+Kind), SvgSceneMutationResult,
                                     SvgSceneCompilationStrategy, the clip/
                                     text/filter compilers and hit-test and
                                     bounds services
      ShimSkiaSharp/                 the intermediate drawing model: value
                                     types, canvas/path command records,
                                     shaders, color/image filters, path
                                     effects, clone helpers
      ShimSkiaSharp/Editing/         EditMode and the SKPicture/SKPath/SKPaint
                                     editing extensions,
                                     CanvasCommandVisitorExtensions
      TypefaceProviders/             ITypefaceProvider + the three built-in
                                     providers; RegisteredFonts, the choice
                                     among the fonts of the application

    tests/CodeBrix.SkiaSvg.Tests/    the xUnit v3 test project
      Common/                        SvgUnitTest base, ImageHelper,
                                     OSXTheory, WindowsTheory, LinuxTestGate
      Assets/, TestAssets/,          test SVGs, fonts and reference images
      ChromeReference/
      Assets/Svg/Filters/            filter documents authored for this
                                     suite, each with the reference PNG
                                     beside it (SvgFilterRenderingTests)
      Model/, ShimSkiaSharp/         per-area test folders

    tests/Tests/                     two loose sample files (see
                                     EXTRAS-README.txt)

    externals/                       vendored third-party TEST CORPORA (see
                                     PROVENANCE AND VENDORED SOURCES)

    CodeBrix.SkiaSvg.slnx            the solution; its Solution Items folder
                                     carries .gitignore, AGENT-README.txt,
                                     EXTRAS-README.txt, global.json,
                                     icon-codebrix-128.png, LICENSE,
                                     MAINTAINER-README.txt, README-INDEX.txt,
                                     README.md and THIRD-PARTY-NOTICES.txt;
                                     its Tests folder carries the test project

    .gitattributes                   keeps every text file LF on checkout on
                                     every platform; externals/ and the
                                     third-party test assets are -text (kept
                                     byte for byte - some resvg files are CRLF
                                     upstream); images, fonts and packages
                                     are declared binary

    global.json                      selects the Microsoft.Testing.Platform
                                     test runner. Does NOT pin an SDK version.
                                     See TESTING below.

Source folders map to namespaces EXCEPT for Interaction/, SceneGraph/ and
Animation/, whose types are deliberately declared in the plain
CodeBrix.SkiaSvg namespace so that consumers need one using directive for the
whole entry-point surface. Do not "fix" this by adding sub-namespaces - the
public API depends on it.


BUILDING
========
Standard SDK build from the repo root:

    dotnet restore CodeBrix.SkiaSvg.slnx
    dotnet build   CodeBrix.SkiaSvg.slnx

Target framework: net10.0 only. GenerateDocumentationFile is ON, so every
public (and protected-on-unsealed) member must carry an XML doc comment; fix
CS1591 at the source and never add a project-wide <NoWarn>.

THE SKIASHARP / HARFBUZZSHARP LOCK-STEP RULE
--------------------------------------------
The library references SkiaSharp, HarfBuzzSharp and the three
HarfBuzzSharp.NativeAssets.* packages; the test project additionally
references SkiaSharp.NativeAssets.Linux. SkiaSharp and HarfBuzzSharp carry
INDEPENDENT version numbers but ship as a matched release pair from the same
family, and the native-asset packages must match their own parent exactly.

Durable rule: when bumping any one of them, bump ALL of them in the same
commit - SkiaSharp and SkiaSharp.NativeAssets.* to the same SkiaSharp version,
HarfBuzzSharp and every HarfBuzzSharp.NativeAssets.* to the corresponding
HarfBuzzSharp version of that same release - in BOTH the library project and
the test project. A mismatched pair typically builds cleanly and then fails at
run time inside text shaping.

Never write these pinned versions into AGENT-README.txt; the csproj files are
the single source of truth for them.


TESTING
=======
    dotnet test CodeBrix.SkiaSvg.slnx

THE TEST RUNNER IS Microsoft.Testing.Platform (MTP), selected by global.json at
the repo root:

    { "test": { "runner": "Microsoft.Testing.Platform" } }

That file does NOT pin an SDK version, so the newest installed .NET 10 SDK is
still used; it exists solely to select the runner. Because the setting lives in
global.json rather than in the csproj, it applies to every `dotnet test` run
anywhere in the repository, including CI. Keep the file committed - without it,
`dotnet test` silently falls back to the older VSTest bridge. You can tell which
one ran: MTP output ends in a "Test run summary:" block, while the VSTest bridge
invokes MSBuild with `--target:VSTest`.

The test project is xUnit v3 (with xunit.runner.visualstudio and
Microsoft.NET.Test.Sdk) and also references CodeBrix.Imaging for image
comparison. It has an InternalsVisibleTo grant from the library
(src/CodeBrix.SkiaSvg/InternalsVisibleTo.cs).

No network access, environment variables or setup steps are required: the
test assets and the external corpora are all committed.

PLATFORM GATING - the two pixel-comparison suites (resvgTests and
W3CTestSuiteTests) render SVGs and compare them against reference PNGs that
were produced by the macOS Skia rasterizer. The [OSXTheory] attribute plus
Common/LinuxTestGate.cs gate them:
  * macOS   - the canonical baseline; every resvg and W3C case runs.
  * Linux   - the resvg suite runs (geometry, paint, gradients and filters
              match exactly) with a known set of text-only cases skipped,
              because Linux rasterizes glyphs through FreeType while the
              references came from CoreText. The W3C suite is skipped
              entirely: its baselines diverge broadly off macOS.
  * Other   - both suites are skipped.
A pixel-comparison failure on Linux is therefore not automatically a
regression; reproduce it on macOS before treating it as one.

THE SKIP LIST - a skipped row of resvgTests states the reason why its picture
differs from the reference: SVG 2, undefined by the specification, a choice of
the reference, another font. A new Skip there states its reason, never "TODO",
and goes when a change makes the row pass at its threshold, so that the row
guards the fix from then on (rows that need macOS text rasterization stay gated
by LinuxTestGate, not by Skip). In W3CTestSuiteTests, Skip = "TODO" is
upstream's list of cases that did not pass yet; the same holds when a change
makes one pass. Many rows of that suite are compared with a Chrome picture
(ChromeReference/W3C). Where Chrome departs from SVG 1.1 and from the picture
of the suite itself, the row is skipped and says so, and SvgSuitePictureTests
checks the rule instead.

THE W3C SUITE ON LINUX - it is off there because many rows differ whatever the
library does. It is still the only check of many features. After a change of
the compiler or the filters run it in a copy of the repository with
LinuxTestGate.SkipSuiteOnLinux made to do nothing, before and after the change,
and compare the two lists and the error of each row: a row that is worse
afterwards is a regression until it is explained.

OWN FILTER RENDER TESTS - SvgFilterRenderingTests renders the documents in
Assets/Svg/Filters (authored for this suite, no third-party content, no text)
at scale 1 and compares each with the PNG beside it, plus pixel checks that
pin the behavior the document exists for. These run on every platform. The
PNGs were produced by this library's renderer and checked by eye; when a
deliberate rendering change moves one, regenerate it with SKSvg.Save at scale
1 on a transparent background, look at it, and say why in the commit.


PACKAGING AND PUBLISHING
========================
GeneratePackageOnBuild is true, so every build of the library project emits a
fresh .nupkg.

Versioning is the CodeBrix date-stamped scheme, computed in the csproj from
System.DateTime.UtcNow as 1.<years-since-base>.<day-of-year>.<minute-of-day>.
It is monotonically increasing but is NOT SemVer, so major/minor say nothing
about API compatibility. Two builds inside the same UTC minute produce the
SAME version - never publish two packages from one minute. To re-baseline the
minor number, change _VersionBaseYear in the csproj. Do not replace the
version block with a literal <Version>.

What ships inside the nupkg (declared as <None ... Pack="true"> in the
library csproj):
    icon-codebrix-128.png    (PackageIcon)
    README.md                (PackageReadmeFile)
    AGENT-README.txt         (the consumer guide, taken from the repo root)
    THIRD-PARTY-NOTICES.txt
MAINTAINER-README.txt, EXTRAS-README.txt and README-INDEX.txt are repo-only
and are NOT packed. The externals/ corpora are NOT packed either.

PackageLicenseExpression is MIT and PackageRequireLicenseAcceptance is true.


PROVENANCE AND VENDORED SOURCES
===============================
CodeBrix.SkiaSvg is a fork of Svg.Skia v4.2.0
(https://github.com/wieslawsoltes/Svg.Skia), MIT licensed, Copyright (c) 2020
Wieslaw Soltes. Several companion packages of that ecosystem were consolidated
into this single library. Full notices are in THIRD-PARTY-NOTICES.txt.

Namespace mapping applied to every ported file:
    Svg.Skia                  -> CodeBrix.SkiaSvg
    Svg.Model                 -> CodeBrix.SkiaSvg.Model
    Svg.Model.Services        -> CodeBrix.SkiaSvg.Model.Services
    Svg.Model.Editing         -> CodeBrix.SkiaSvg.Model.Editing
    ShimSkiaSharp             -> CodeBrix.SkiaSvg.ShimSkiaSharp
    ShimSkiaSharp.Editing     -> CodeBrix.SkiaSvg.ShimSkiaSharp.Editing
    Svg.Skia.TypefaceProviders-> CodeBrix.SkiaSvg.TypefaceProviders

Every ported file keeps its upstream copyright header and carries a
"//Was previously: namespace <upstream>;" comment on its namespace line.
Preserve both when editing; never fabricate a header on a genuinely new file.

BEHAVIOR THAT DEPARTS FROM UPSTREAM inside a ported file is marked where it
happens with a "//was previously: <upstream code or behavior>" comment, so a
diff against Svg.Skia can be read line by line. Those of the text compiler, the
structure and the invalid values are explained where they stand. In the SVG
filter compiler (SceneGraph/SvgSceneFilterContext.cs) and its drawing model
(ShimSkiaSharp/SKImageFilter.cs), among others:
  - feTurbulence stitchTiles="stitch" sets the noise shader's tile size to the
    primitive subregion (upstream: a TODO that left it empty, so stitch and
    noStitch compiled to the same shader).
  - feMorphology radii are carried as floats (DilateImageFilter /
    ErodeImageFilter RadiusX/RadiusY and the shim CreateDilate/CreateErode
    factories); upstream truncated them to whole user units, so radius 0.5
    did nothing. SkiaModel hands them to SkiaSharp's float overloads, which
    round at device scale.
  - The lighting primitives convert lighting-color to linearRGB when the
    primitive works in linearRGB (FilterEffectsService.SRGBToLinear, the same
    8-bit table the inputs are converted with); upstream used the sRGB value
    as written in every colour space.
  - kernelUnitLength of feConvolveMatrix and the lighting primitives is
    carried in the model (KernelUnitLength init property on
    MatrixConvolutionImageFilter and every lighting filter; upstream: a
    TODO). SkiaModel does not apply it - Skia's native filters have no such
    parameter.
  - feImage of an element of the same document is compiled as a use of that
    element placed at the primitive subregion's origin, in a copy of the
    document whose original content is moved into a definitions element, and
    cropped to the subregion (browser / resvg-suite behavior). Upstream
    measured the element, fitted its bounds into the subregion and recorded
    the picture at the user-space origin while cropping to the subregion, so
    any subregion away from the origin showed the wrong part or nothing. A
    thread-local depth guard stops a referenced element whose filter leads
    back to the same feImage from recursing without end.

EXTERNAL RESOURCES (not filter-specific). What a document links to outside
itself is fetched by Model/Services/SvgExternalResources.cs and nowhere else:
pictures, SVG documents and elements of other documents. Departures from
upstream, each marked "//was previously:":
  - Pictures were fetched with WebRequest, any scheme it knows, and failures
    went to Debug. Now: SKSvgSettings.EnableExternalResources, http, https and
    file only, one time limit for a resource, and one Trace warning for an
    address that could not be fetched.
  - Elements of other documents were fetched by the parser
    (SvgDocument.GetElementById(Uri), SvgMPath.TargetPath), which throws when
    it cannot. Use SvgService.GetElementByLink; never call those members of
    CodeBrix.SvgParse, nor SvgAnimationElement.TargetElement, with a link that
    can lead outside the document.
  - The state of a load (setting, failed addresses, fetched documents) belongs
    to a document. A copy of a document, or one that was fetched for it, gets
    the same state with SvgExternalResources.Share; every new way into the
    compiler calls SvgExternalResources.Use.
  - The public TryCompile and CreateModel methods begin a load of their own.
    Inside a load the library calls TryCompileInLoad, so that an address that
    does not answer is asked once.

THE SIBLING - CodeBrix.GraphicsCore.Svg is this library on another drawing API,
with other type names (its AGENT-README.txt has the rules) and otherwise the same
code and the same tests. The two draw the same pictures: make every change in
both. What differs on purpose is the engine: SkiaSharp calls a .NET stream from
native code, where an exception of the stream ends the process, and its file
stream keeps failures to itself. So ToPdf, ToXps and ToSvg write into memory
first here (SKPictureExtensions).

REFERENCE CYCLES (not filter-specific). A malformed or hostile document must
never overflow the stack - that ends the host process and cannot be caught.
Departures from upstream for this, each marked "//was previously:":
  - Pattern and marker content are compiled under SceneGraph/
    SvgSceneReferenceGuard (thread-local set of resources being compiled +
    a nesting limit + RuntimeHelpers.TryEnsureSufficientExecutionStack). A
    pattern painted inside its own content (directly or through patterns,
    masks, markers or use) is an invalid reference: fallback colour, else
    none. A marker inside its own content is not drawn.
  - The xlink:href chains of patterns (SvgPatternPaintStateResolver) and
    gradients (SvgScenePaintingService) end at the first repeat; upstream
    only stopped when the chain came back to its first element.
  - A gradient whose href chain closes a cycle is rendered from a detached,
    href-free copy carrying the first value of each attribute along the chain
    and the first stops (browser / resvg behaviour). Reason: the
    CodeBrix.SvgParse gradient property getters fall back to the referenced
    gradient's same property, evaluated eagerly, so on a cycle they recurse
    without end; this repository must never call them on a cyclic chain.
  - SvgSceneCompiler.CompileElementNode gives up on a subtree when the stack
    is nearly exhausted - the backstop for any cycle no specific guard sees.
  - SvgService.ElementReferencesUri (behind HasRecursiveReference) also ends
    when the stack is nearly exhausted: it only keeps links to elements of its
    own type, so it does not see every cycle.
  - In a cycle of clip paths, masks or markers only the use that closes it is
    left out; the ones up to it apply (upstream dropped the first one too).
Already guarded upstream and kept: use, tref and textPath
(HasRecursiveReference), filter href chains (GetLinkedFilter), external
image/feImage documents (the references set). ReferenceCycleRenderingTests covers each kind with authored documents.

externals/ - VENDORED UPSTREAM TEST CORPORA, not source code and not part of
any package. Two third-party SVG suites (a resvg corpus under MPL-2.0 and the
W3C SVG 1.1 Test Suite under the W3C Document License) are checked into the
repository at the exact commits the upstream Svg.Skia release referenced as
git submodules, so the bundled reference PNGs match the comparison thresholds
in the test code. Because they are committed, a normal clone is ready to run
the tests with no fetch or setup step. externals/README.md records the
upstream repositories, the pinned commit hashes and the licenses; regenerate
by re-downloading each upstream repository at its pinned commit and laying it
out at the same path. Do not index, refactor, reformat or otherwise treat
externals/ as project source.


CODING CONVENTIONS
==================
These are the repository-specific rules; they apply to the library and the
test project alike.

  - Nullable reference types are OFF. Never use '?' on reference types
    (string?, MyClass?) and never use the null-forgiveness '!' operator.
    Value-type nullables (int?, SKRect?, MyEnum?) are fine and are used
    throughout.
  - No <ImplicitUsings> and no global usings: every file lists its own using
    directives, System.* first.
  - File-scoped namespaces only (namespace X;), never block-scoped.
  - <GenerateDocumentationFile> is ON - XML doc comments are required on
    public and protected members. Fix CS1591 at the source; <NoWarn> is
    forbidden.
  - The two SK* type families (CodeBrix.SkiaSvg.ShimSkiaSharp.* and
    SkiaSharp.*) coexist in many files. Where both are in scope, the source
    qualifies the SkiaSharp side explicitly (SkiaSharp.SKPicture,
    SkiaSharp.SKCanvas). Keep doing that - an unqualified SKPicture in this
    codebase means the shim type.
  - Tests: xUnit v3, test files named <ClassUnderTest>Tests.cs, method names
    in snake_case or MemberName_snake_case_description, multi-statement tests
    carrying //Arrange //Act //Assert comments, and
    TestContext.Current.CancellationToken passed to every cancellable call.
  - The library project carries the canonical date-stamped version block; do
    not replace it with a literal <Version>.


NOTES
=====
  - SKSvg is split across six partial-class files by feature area
    (.Model, .HitTest, .SceneGraph, .NativeComposition, .Interaction,
    .AnimationLayers). Add new entry-point members to the file that owns the
    feature rather than growing SKSvg.Model.cs.
  - SKSvg's public `object Sync { get; }` is the instance lock. Every method
    that reads or replaces the rendered picture takes it, and the draw path
    uses Monitor.Wait/PulseAll to let disposal wait for in-flight draws.
    Preserve that discipline in new members that touch Picture, Model or the
    retained scene graph.
  - The retained scene graph is cached and invalidated by a dirty flag;
    TryEnsureRetainedSceneGraph recompiles through SvgSceneRuntime.TryCompile
    and stores null on failure rather than throwing.
  - tests/CodeBrix.SkiaSvg.Tests/Model/ArchitectureGuardTests.cs is a
    structural guard: it scans every .cs file under src/ and fails if any of
    them references the retired CodeBrix.SkiaSvg.Model.Drawables namespace. If
    a refactor trips it, fix the structure rather than the guard.
  - The AI-agent pointer stubs at the repo root (AGENTS.md, CLAUDE.md,
    .clinerules, .cursorrules, .cursor/rules/agent-readme.mdc, .windsurfrules,
    .github/copilot-instructions.md, .junie/guidelines.md) all point at
    README-INDEX.txt. Keep them in sync with the canonical family versions;
    they are not per-repo content.
  - TO FIX IN A FUTURE VERSION - SVG text in a generic font family is slow
    where many fonts are installed. On a Linux laptop with several hundred font
    families, one card with three short texts in "sans-serif" took about half a
    second to load, nine tenths of it in GetFontStyles (about 30 ms a call,
    where MatchFamily takes about 1 ms). Two causes, both in the search and not
    in the drawing:
      1. SkiaSvgAssetLoader.GetProviderTypeface stores "nothing found" (null)
         in _providerTypefaceCache, but the next lookup takes a stored null for
         invalid, removes it and searches again. So every new character
         searches again. A stored null has to count as an answer; only an entry
         whose Handle is zero is invalid.
      2. FontManagerTypefaceProvider.FromFamilyName calls GetFontStyles only to
         see whether the family has any styles. MatchFamily alone, or an answer
         that is kept for each family name, avoids the call.
    Null is the usual answer for "sans-serif": where it resolves to the default
    typeface, FromFamilyName rejects the match and the default is used later.
    Keep that result when fixing the two causes, and check that replacing
    FontManager or the list of providers still leads to a new search. The code
    is the same in CodeBrix.SkiaSvg and CodeBrix.GraphicsCore.Svg: fix both.


================================================================================
END OF MAINTAINER-README
