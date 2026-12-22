using System.Text.Unicode;
using BetterMusicControl.Core;
using Dalamud;
using Dalamud.Interface;
using Dalamud.Interface.GameFonts;
using Dalamud.Interface.ManagedFontAtlas;

namespace BetterMusicControl.Windows;

/// <summary>
/// Manages an isolated, non-global-scaled Dalamud FontAtlas so text and vector
/// icons are rasterized at exact 1:1 target pixel sizes with PixelSnapH = true.
/// Rebuilding fonts here never impacts FF14 or other plugins.
/// </summary>
internal sealed class OverlayFontManager : IDisposable
{
    private static readonly ushort[] MusicGlyphRanges = BuildMusicGlyphRanges();

    private static readonly string[] ValidFontExtensions = [".ttf", ".otf", ".ttc"];

    private readonly IFontAtlas isolatedAtlas;

    private IFontHandle? primaryFont;
    private IFontHandle? titleFont;
    private IFontHandle? bodyFont;
    private IFontHandle? smallFont;

    private FontSignature currentSignature;
    private bool pendingRebuild;
    private double pendingRebuildAt;
    private bool disposed;

    public OverlayFontManager(IUiBuilder uiBuilder)
    {
        isolatedAtlas = uiBuilder.CreateFontAtlas(
            FontAtlasAutoRebuildMode.Async,
            false,
            "BetterMusicControl.HD");
    }

    public IFontHandle? PrimaryFont => primaryFont;
    public IFontHandle? TitleFont => titleFont;
    public IFontHandle? BodyFont => bodyFont;
    public IFontHandle? SmallFont => smallFont;

    public bool IsReady =>
        primaryFont?.Available == true
        && titleFont?.Available == true
        && bodyFont?.Available == true
        && smallFont?.Available == true;

    public string StatusMessage { get; private set; } = "初始化中…";

    public void EnsureBuilt(Configuration config)
    {
        var signature = FontSignature.FromConfig(config);
        if (primaryFont is null)
        {
            ApplySignature(signature);
            return;
        }

        if (!signature.Equals(currentSignature))
        {
            ApplySignature(signature);
        }
        else
        {
            pendingRebuild = false;
        }
    }

    public void RequestRebuildDebounced(Configuration config, double nowSeconds, double delaySeconds = 0.25)
    {
        var signature = FontSignature.FromConfig(config);
        if (signature.Equals(currentSignature))
        {
            pendingRebuild = false;
            return;
        }

        pendingRebuild = true;
        pendingRebuildAt = nowSeconds + delaySeconds;
    }

    public void Tick(Configuration config, double nowSeconds)
    {
        if (pendingRebuild && nowSeconds >= pendingRebuildAt)
        {
            pendingRebuild = false;
            ApplySignature(FontSignature.FromConfig(config));
        }

        var loadEx = primaryFont?.LoadException
            ?? titleFont?.LoadException
            ?? bodyFont?.LoadException
            ?? smallFont?.LoadException;
        if (loadEx is { } ex)
        {
            StatusMessage = "字体加载失败：" + ex.Message;
        }
        else if (IsReady)
        {
            StatusMessage = currentSignature.Source switch
            {
                OverlayFontSource.SystemFont when string.IsNullOrEmpty(currentSignature.ResolvedFilePath)
                    => "未找到所选系统字体，已自动回退到思源黑体",
                OverlayFontSource.CustomFile when string.IsNullOrEmpty(currentSignature.ResolvedFilePath)
                    => "自定义字体路径无效，已自动回退到思源黑体",
                _ => "文字渲染已完成",
            };
        }
        else
        {
            StatusMessage = "正在渲染文字…";
        }
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        DisposeHandles();
        isolatedAtlas.Dispose();
    }

    private void ApplySignature(FontSignature signature)
    {
        if (disposed)
        {
            return;
        }

        currentSignature = signature;
        pendingRebuild = false;
        StatusMessage = "正在后台构建高清字体图集…";

        using (isolatedAtlas.SuppressAutoRebuild())
        {
            DisposeHandles();

            var scale = signature.UiScale;
            var primaryPx = MathF.Round(signature.PrimarySizePx * scale);
            var titlePx = MathF.Round(Math.Clamp(signature.PrimarySizePx * 0.86f, 12f, 32f) * scale);
            var bodyPx = MathF.Round(signature.SecondarySizePx * scale);
            var smallPx = MathF.Round(Math.Clamp(signature.SecondarySizePx * 0.86f, 10f, 20f) * scale);

            primaryFont = CreateTextHandle(signature, primaryPx, preferMediumFallback: true);
            titleFont = CreateTextHandle(signature, titlePx, preferMediumFallback: true);
            bodyFont = CreateTextHandle(signature, bodyPx, preferMediumFallback: false);
            smallFont = CreateTextHandle(signature, smallPx, preferMediumFallback: false);
        }

        _ = isolatedAtlas.BuildFontsAsync();
    }

    private IFontHandle CreateTextHandle(FontSignature signature, float sizePx, bool preferMediumFallback)
    {
        if (signature.Source == OverlayFontSource.GameAxis)
        {
            // Build inside our isolated non-global-scaled atlas so GameAxis never
            // pollutes or triggers rebuilds on Dalamud's shared global FontAtlas.
            return isolatedAtlas.NewGameFontHandle(new GameFontStyle(GameFontFamily.Axis, sizePx));
        }

        var fontPath = signature.ResolvedFilePath;
        var primaryAsset = signature.Source == OverlayFontSource.NotoSansCjkRegular
            ? DalamudAsset.NotoSansCjkRegular
            : DalamudAsset.NotoSansCjkMedium;
        var fallbackAsset = preferMediumFallback
            ? DalamudAsset.NotoSansCjkMedium
            : DalamudAsset.NotoSansCjkRegular;

        return isolatedAtlas.NewDelegateFontHandle(e => e.OnPreBuild(tk =>
        {
            var cfg = new SafeFontConfig
            {
                SizePx = sizePx,
                PixelSnapH = true,
                OversampleH = 1,
                OversampleV = 1,
                GlyphRanges = MusicGlyphRanges,
            };

            if ((signature.Source is OverlayFontSource.SystemFont or OverlayFontSource.CustomFile)
                && IsValidFontFile(fontPath))
            {
                try
                {
                    var mainFont = tk.AddFontFromFile(fontPath, cfg);

                    // Merge Dalamud's built-in Noto Sans CJK as fallback so Japanese,
                    // Korean, Traditional Chinese, and symbols never show missing boxes.
                    var mergeCfg = new SafeFontConfig
                    {
                        SizePx = sizePx,
                        PixelSnapH = true,
                        OversampleH = 1,
                        OversampleV = 1,
                        FontNo = 2, // Simplified Chinese face in TTC
                        GlyphRanges = MusicGlyphRanges,
                        MergeFont = mainFont,
                    };
                    tk.AddDalamudAssetFont(fallbackAsset, mergeCfg);
                    tk.Font = mainFont;
                    return;
                }
                catch
                {
                    // Fall through cleanly to built-in NotoSansCjk if custom font file is corrupt.
                }
            }

            cfg.FontNo = 2; // Simplified Chinese face in NotoSansCjk TTC
            tk.Font = tk.AddDalamudAssetFont(primaryAsset, cfg);
        }));
    }

    public static bool IsValidFontFile(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        var trimmed = path.Trim();
        var ext = Path.GetExtension(trimmed);
        return ValidFontExtensions.Contains(ext, StringComparer.OrdinalIgnoreCase) && File.Exists(trimmed);
    }

    private void DisposeHandles()
    {
        primaryFont?.Dispose();
        titleFont?.Dispose();
        bodyFont?.Dispose();
        smallFont?.Dispose();

        primaryFont = null;
        titleFont = null;
        bodyFont = null;
        smallFont = null;
    }

    private static ushort[] BuildMusicGlyphRanges()
    {
        return new FluentGlyphRangeBuilder()
            .With(
                UnicodeRanges.BasicLatin,
                UnicodeRanges.Latin1Supplement,
                UnicodeRanges.GeneralPunctuation,
                UnicodeRanges.CjkSymbolsandPunctuation,
                UnicodeRanges.Hiragana,
                UnicodeRanges.Katakana,
                UnicodeRanges.HalfwidthandFullwidthForms)
            .WithLanguage("zh-CN")
            .WithLanguage("zh-TW")
            .WithLanguage("ja-JP")
            .WithLanguage("ko-KR")
            .With("♪♫•·…—–「」『』【】（）《》〈〉、，。！？：；“”‘’～★☆♥♡→←↑↓×÷±°")
            .Build();
    }

    private readonly record struct FontSignature(
        OverlayFontSource Source,
        string ResolvedFilePath,
        float PrimarySizePx,
        float SecondarySizePx,
        float UiScale)
    {
        public static FontSignature FromConfig(Configuration config)
        {
            var resolved = config.FontSource switch
            {
                OverlayFontSource.SystemFont => SystemFontCatalog.ResolveSystemFontPath(config.SystemFontFile) ?? string.Empty,
                OverlayFontSource.CustomFile => IsValidFontFile(config.CustomFontPath)
                    ? config.CustomFontPath.Trim()
                    : string.Empty,
                _ => string.Empty,
            };

            return new FontSignature(
                config.FontSource,
                resolved,
                MathF.Round(config.PrimaryFontSize, 1),
                MathF.Round(config.SecondaryFontSize, 1),
                MathF.Round(config.UiScale, 2));
        }
    }
}
