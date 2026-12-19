using System.Numerics;
using BetterMusicControl.Core;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.GameFonts;
using Dalamud.Interface.ManagedFontAtlas;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;

namespace BetterMusicControl.Windows;

internal sealed class MusicOverlayWindow : Window, IDisposable
{
    private static readonly Vector4 LightInk = new(0.105f, 0.122f, 0.150f, 1f);
    private static readonly Vector4 LightMuted = new(0.42f, 0.46f, 0.52f, 1f);
    private static readonly Vector4 DarkInk = new(0.95f, 0.965f, 0.985f, 1f);
    private static readonly Vector4 DarkMuted = new(0.62f, 0.67f, 0.74f, 1f);
    private static readonly Vector4 ModernAccent = new(0.07f, 0.76f, 0.43f, 1f);

    private static readonly string[] PlaylistRowIds =
    [
        "##ModernPlaylistRow0",
        "##ModernPlaylistRow1",
        "##ModernPlaylistRow2",
        "##ModernPlaylistRow3",
        "##ModernPlaylistRow4",
    ];

    private const float ModernCoverSize = 70f;
    private const float ModernCoverArtSize = 48f;
    private const float ModernCoverLeft = 14f;
    private const float ModernCoverTop = 8f;
    private const float ModernTextX = 96f;
    private const float ModernCoverSpinSpeed = 0.24f;
    private const float ModernHoverInSeconds = 0.27f;
    private const float ModernHoverOutSeconds = 0.22f;
    private const float ModernPlaylistAnimSeconds = 0.23f;
    private const float ModernBackdropFadeSeconds = 0.40f;
    private const float ModernLyricFadeSeconds = 0.25f;

    private readonly Plugin plugin;
    private readonly Dictionary<string, ButtonVisualState> buttonVisuals = new(StringComparer.Ordinal);
    private readonly IFontHandle primaryFont;
    private readonly IFontHandle titleFont;
    private readonly IFontHandle bodyFont;
    private readonly IFontHandle smallFont;

    private bool stylePushed;
    private bool applySize = true;
    private ImGuiWindowFlags lastAppliedFlags;
    private float lastAppliedConstraintScale = -1f;

    private bool seekDragging;
    private float seekPreviewSeconds;
    private Vector2 pendingWindowDrag;
    private bool modernVolumeDragging;
    private float modernVolumePreview;
    private float modernHoverProgress;
    private bool modernHoverEntering;
    private float modernPlaylistProgress;
    private float modernPlaylistScrollVisual;
    private float modernCoverAngle;
    private float modernCoverVelocity;
    private string modernCoverSourceId = string.Empty;
    private string modernCoverTitle = string.Empty;
    private string modernCoverArtist = string.Empty;

    private string cachedModernCoverPath = string.Empty;
    private bool cachedModernCoverExists;
    private string prevModernCoverPath = string.Empty;
    private float modernCoverCrossfade = 1f;
    private string cachedModernBackdropPath = string.Empty;
    private bool cachedModernBackdropExists;
    private string prevModernBackdropPath = string.Empty;
    private float modernBackdropCrossfade = 1f;
    private Vector4 modernSurfaceTint = new(0.07f, 0.76f, 0.43f, 1f);

    private string currentLyricText = string.Empty;
    private string previousLyricText = string.Empty;
    private float lyricTransitionProgress = 1f;

    private float playPauseMorph;
    private bool lastKnownPlaying;
    private bool lastKnownPlayingInit;
    private float vinylTogglePulse;
    private float vinylTrackWave;
    private float eqActivityAnim;
    private float prevKickAnim;
    private float nextKickAnim;
    private string lastKnownPlaybackMode = string.Empty;
    private float modePopAnim = 1f;
    private bool lastKnownLocked;
    private bool lastKnownLockedInit;
    private float lockPopAnim = 1f;

    private string lastMarqueePrimary = string.Empty;
    private string lastMarqueeSecondary = string.Empty;
    private float marqueeStartedAt;
    private int cachedPosSeconds = -1;
    private string cachedPosText = "00:00";
    private int cachedDurSeconds = -1;
    private string cachedDurText = "00:00";

    private MediaSnapshot? lastTimelineSnapshot;
    private double lastTimelineAnchorTime;
    private double lastTimelineAnchorSeconds;

    private float seekHoverAnim;
    private float volumeHoverAnim;
    private float scrollHoverAnim;
    private readonly float[] playlistRowHoverAnim = new float[5];

    public bool SuppressedByGameState { get; set; }

    private bool IsDark => plugin.Config.ThemeStyle == OverlayThemeStyle.Dark;
    private Vector4 InkColor => IsDark ? DarkInk : LightInk;
    private Vector4 MutedColor => IsDark ? DarkMuted : LightMuted;

    public MusicOverlayWindow(Plugin plugin)
        : base("更好的音乐控制界面###BetterMusicControlOverlay", GetBaseFlags())
    {
        this.plugin = plugin;
        RespectCloseHotkey = false;

        var atlas = plugin.PluginInterface.UiBuilder.FontAtlas;
        primaryFont = atlas.NewGameFontHandle(new GameFontStyle(GameFontFamily.Axis, 22.5f));
        titleFont = atlas.NewGameFontHandle(new GameFontStyle(GameFontFamily.Axis, 19.2f));
        bodyFont = atlas.NewGameFontHandle(new GameFontStyle(GameFontFamily.Axis, 14.4f));
        smallFont = atlas.NewGameFontHandle(new GameFontStyle(GameFontFamily.Axis, 12.8f));
    }

    public void Dispose()
    {
        primaryFont.Dispose();
        titleFont.Dispose();
        bodyFont.Dispose();
        smallFont.Dispose();
    }

    public void RequestSizeApply() => applySize = true;

    public void ClearInteractionState()
    {
        seekDragging = false;
        seekPreviewSeconds = 0f;
        pendingWindowDrag = Vector2.Zero;
        modernVolumeDragging = false;
        modernVolumePreview = 0f;
        modernHoverProgress = 0f;
        modernHoverEntering = false;
        modernPlaylistProgress = 0f;
        modernPlaylistScrollVisual = 0f;
        modernCoverVelocity = 0f;
        modernCoverCrossfade = 1f;
        prevModernCoverPath = string.Empty;
        modernBackdropCrossfade = 1f;
        prevModernBackdropPath = string.Empty;
        lyricTransitionProgress = 1f;
        previousLyricText = string.Empty;
        vinylTogglePulse = 0f;
        vinylTrackWave = 0f;
        eqActivityAnim = 0f;
        prevKickAnim = 0f;
        nextKickAnim = 0f;
        modePopAnim = 1f;
        lockPopAnim = 1f;
        lastKnownPlayingInit = false;
        lastKnownLockedInit = false;
        seekHoverAnim = 0f;
        volumeHoverAnim = 0f;
        scrollHoverAnim = 0f;
        Array.Clear(playlistRowHoverAnim);
    }

    public void ApplyOptions()
    {
        var flags = GetBaseFlags();
        if (plugin.Config.OverlayLocked)
        {
            flags |= ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoMove;
        }

        var constraintScale = MathF.Max(ImGuiHelpers.GlobalScale, 0.01f);
        if (flags == lastAppliedFlags && MathF.Abs(constraintScale - lastAppliedConstraintScale) < 0.0001f)
        {
            return;
        }

        lastAppliedFlags = flags;
        lastAppliedConstraintScale = constraintScale;
        Flags = flags;
        var (minimum, maximum) = GetSizeBounds();
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = minimum / constraintScale,
            MaximumSize = maximum / constraintScale,
        };
    }

    public override bool DrawConditions() => !SuppressedByGameState;

    public override void PreDraw()
    {
        ApplyOptions();
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, 22f);
        ImGui.PushStyleColor(ImGuiCol.ResizeGrip, new Vector4(ModernAccent.X, ModernAccent.Y, ModernAccent.Z, 0.55f));
        ImGui.PushStyleColor(ImGuiCol.ResizeGripHovered, new Vector4(ModernAccent.X, ModernAccent.Y, ModernAccent.Z, 0.85f));
        ImGui.PushStyleColor(ImGuiCol.ResizeGripActive, new Vector4(ModernAccent.X, ModernAccent.Y, ModernAccent.Z, 1f));
        stylePushed = true;
    }

    public override void PostDraw()
    {
        if (stylePushed)
        {
            ImGui.PopStyleColor(3);
            ImGui.PopStyleVar(2);
            stylePushed = false;
        }
    }

    public override void Draw()
    {
        ApplyWindowSize();
        DrawOverlay();
        PersistWindowSize();
    }

    private static ImGuiWindowFlags GetBaseFlags() =>
        ImGuiWindowFlags.NoTitleBar
        | ImGuiWindowFlags.NoScrollbar
        | ImGuiWindowFlags.NoScrollWithMouse
        | ImGuiWindowFlags.NoBackground
        | ImGuiWindowFlags.NoDocking;

    private static (Vector2 Minimum, Vector2 Maximum) GetSizeBounds() =>
        (new Vector2(400f, 110f), new Vector2(900f, 220f));

    private void ApplyWindowSize()
    {
        var (minimum, maximum) = GetSizeBounds();
        var baseHeight = Math.Clamp(plugin.Config.WindowHeight, (int)minimum.Y, (int)maximum.Y);
        var expandT = EaseOutCubic(modernPlaylistProgress);
        var logicalHeight = baseHeight + (maximum.Y - baseHeight) * expandT;
        var animatingPlaylist = modernPlaylistProgress > 0.001f && modernPlaylistProgress < 0.999f;
        var size = new Vector2(
            Math.Clamp(plugin.Config.WindowWidth, (int)minimum.X, (int)maximum.X),
            logicalHeight);
        if (applySize || plugin.PlaylistOpen || animatingPlaylist)
        {
            ImGui.SetWindowSize(size, ImGuiCond.Always);
            applySize = false;
        }
        else
        {
            ImGui.SetWindowSize(size, ImGuiCond.FirstUseEver);
        }
    }

    private void PersistWindowSize()
    {
        if (pendingWindowDrag != Vector2.Zero)
        {
            ImGui.SetWindowPos(ImGui.GetWindowPos() + pendingWindowDrag, ImGuiCond.Always);
            pendingWindowDrag = Vector2.Zero;
        }

        if (applySize || plugin.PlaylistOpen || modernPlaylistProgress > 0.001f || plugin.Config.OverlayLocked || !ImGui.IsMouseReleased(ImGuiMouseButton.Left))
        {
            return;
        }

        var (minimum, maximum) = GetSizeBounds();
        var logical = ImGui.GetWindowSize();
        var width = Math.Clamp((int)MathF.Round(logical.X), (int)minimum.X, (int)maximum.X);
        var height = Math.Clamp((int)MathF.Round(logical.Y), (int)minimum.Y, (int)maximum.Y);
        if (Math.Abs(plugin.Config.WindowWidth - width) < 2 && Math.Abs(plugin.Config.WindowHeight - height) < 2)
        {
            return;
        }

        plugin.Config.WindowWidth = width;
        plugin.Config.WindowHeight = height;
        plugin.SaveConfig();
    }

    private static float EaseOutCubic(float t)
    {
        var c = Math.Clamp(t, 0f, 1f);
        var inv = 1f - c;
        return 1f - inv * inv * inv;
    }

    private static float EaseOutQuart(float t)
    {
        var c = Math.Clamp(t, 0f, 1f);
        var inv = 1f - c;
        return 1f - inv * inv * inv * inv;
    }

    private static float EaseOutBack(float t, float overshoot = 1.45f)
    {
        var c = Math.Clamp(t, 0f, 1f);
        var u = c - 1f;
        return 1f + (overshoot + 1f) * u * u * u + overshoot * u * u;
    }

    private static float SmoothStep(float t)
    {
        var c = Math.Clamp(t, 0f, 1f);
        return c * c * (3f - 2f * c);
    }

    private static float SubProgress(float progress, float start, float end) =>
        end <= start
            ? (progress >= end ? 1f : 0f)
            : Math.Clamp((progress - start) / (end - start), 0f, 1f);

    private static float ExpApproach(float current, float target, float speed, float dt) =>
        MathF.Abs(target - current) < 0.0005f
            ? target
            : current + (target - current) * (1f - MathF.Exp(-speed * dt));

    private void DrawOverlay()
    {
        var state = plugin.Current;
        ImGui.SetWindowFontScale(1f / MathF.Max(ImGui.GetIO().FontGlobalScale, 0.01f));
        if (plugin.PlaylistOpen && !state.HasSession)
        {
            plugin.ClosePlaylistPanel();
        }

        var cardPos = ImGui.GetCursorScreenPos();
        var cardSize = ImGui.GetContentRegionAvail();
        if (cardSize.X < 40f || cardSize.Y < 40f)
        {
            return;
        }

        const float scale = 1f;
        var mouse = ImGui.GetIO().MousePos;
        var cardEnd = cardPos + cardSize;
        var hovered = mouse.X >= cardPos.X && mouse.X <= cardEnd.X
            && mouse.Y >= cardPos.Y && mouse.Y <= cardEnd.Y;
        if (seekDragging || modernVolumeDragging)
        {
            hovered = true;
        }

        var deltaTime = Math.Clamp(ImGui.GetIO().DeltaTime, 0f, 0.05f);
        if (hovered && modernHoverProgress < 1f)
        {
            modernHoverEntering = true;
        }
        else if (!hovered && modernHoverProgress > 0f)
        {
            modernHoverEntering = false;
        }

        var hoverStep = deltaTime / (hovered ? ModernHoverInSeconds : ModernHoverOutSeconds);
        modernHoverProgress = Math.Clamp(
            modernHoverProgress + (hovered ? 1f : -1f) * hoverStep,
            0f,
            1f);
        var hoverSmooth = SmoothStep(modernHoverProgress);

        var isPlayingNow = state.HasSession && state.IsPlaying;
        if (!lastKnownPlayingInit)
        {
            lastKnownPlayingInit = true;
            lastKnownPlaying = isPlayingNow;
            playPauseMorph = isPlayingNow ? 1f : 0f;
        }
        else if (isPlayingNow != lastKnownPlaying)
        {
            lastKnownPlaying = isPlayingNow;
            vinylTogglePulse = 1f;
        }

        playPauseMorph = ExpApproach(playPauseMorph, isPlayingNow ? 1f : 0f, 15f, deltaTime);
        eqActivityAnim = ExpApproach(eqActivityAnim, isPlayingNow ? 1f : 0f, 9f, deltaTime);
        vinylTogglePulse = MathF.Max(0f, vinylTogglePulse - deltaTime * 2.8f);
        vinylTrackWave = MathF.Max(0f, vinylTrackWave - deltaTime * 2.2f);
        prevKickAnim = MathF.Max(0f, prevKickAnim - deltaTime * 5.2f);
        nextKickAnim = MathF.Max(0f, nextKickAnim - deltaTime * 5.2f);

        if (!string.Equals(state.PlaybackMode, lastKnownPlaybackMode, StringComparison.Ordinal))
        {
            if (lastKnownPlaybackMode.Length > 0 && state.PlaybackMode.Length > 0)
            {
                modePopAnim = 0f;
            }

            lastKnownPlaybackMode = state.PlaybackMode;
        }

        if (modePopAnim < 1f)
        {
            modePopAnim = Math.Clamp(modePopAnim + deltaTime / 0.24f, 0f, 1f);
        }

        if (!lastKnownLockedInit)
        {
            lastKnownLockedInit = true;
            lastKnownLocked = plugin.Config.OverlayLocked;
        }
        else if (plugin.Config.OverlayLocked != lastKnownLocked)
        {
            lastKnownLocked = plugin.Config.OverlayLocked;
            lockPopAnim = 0f;
        }

        if (lockPopAnim < 1f)
        {
            lockPopAnim = Math.Clamp(lockPopAnim + deltaTime / 0.22f, 0f, 1f);
        }

        modernPlaylistProgress = Math.Clamp(
            modernPlaylistProgress + (plugin.PlaylistOpen ? 1f : -1f) * deltaTime / ModernPlaylistAnimSeconds,
            0f,
            1f);

        DrawSurface(cardPos, cardSize, state, scale, deltaTime, hoverSmooth);

        if (plugin.PlaylistOpen || modernPlaylistProgress > 0.01f)
        {
            var playlistEased = EaseOutCubic(modernPlaylistProgress);
            var draw = ImGui.GetWindowDrawList();
            if (playlistEased < 0.999f)
            {
                var pStart = draw.VtxBuffer.Size;
                DrawPlaylist(cardPos, cardSize, scale, plugin.PlaylistOpen && hovered, deltaTime, playlistEased);
                ApplyLayerAlpha(draw, pStart, playlistEased);
            }
            else
            {
                DrawPlaylist(cardPos, cardSize, scale, hovered, deltaTime, 1f);
            }

            return;
        }

        DrawCover(cardPos, cardSize, state, scale, deltaTime, hoverSmooth);

        var drawList = ImGui.GetWindowDrawList();

        var idleFade = 1f - SubProgress(modernHoverProgress, 0.0f, 0.72f);
        if (idleFade > 0.002f)
        {
            var idleMorph = EaseOutCubic(SubProgress(modernHoverProgress, 0.0f, 0.78f));
            var idleAlpha = MathF.Pow(SmoothStep(idleFade), 1.15f);
            var idleStart = drawList.VtxBuffer.Size;
            DrawIdle(cardPos, cardSize, state, scale, deltaTime, idleMorph);
            ApplyLayerAlpha(drawList, idleStart, idleAlpha);
        }

        if (modernHoverProgress > 0.002f)
        {
            DrawControls(
                cardPos,
                cardSize,
                state,
                scale,
                interactive: hovered || seekDragging || modernVolumeDragging,
                deltaTime,
                modernHoverProgress,
                modernHoverEntering);
        }

        if (!string.IsNullOrWhiteSpace(state.Error)
            && !ImGui.IsAnyItemHovered()
            && ImGui.IsMouseHoveringRect(cardPos, cardEnd))
        {
            ImGui.SetTooltip(state.Error);
        }
    }

    private TimeSpan GetSmoothPosition(MediaSnapshot state)
    {
        var now = ImGui.GetTime();
        if (!ReferenceEquals(state, lastTimelineSnapshot))
        {
            lastTimelineSnapshot = state;
            lastTimelineAnchorTime = now;
            lastTimelineAnchorSeconds = state.Position.TotalSeconds;
        }

        if (!state.HasSession || state.Duration <= TimeSpan.Zero)
        {
            return state.Position;
        }

        var seconds = lastTimelineAnchorSeconds;
        if (state.IsPlaying && !seekDragging)
        {
            var elapsed = Math.Clamp(now - lastTimelineAnchorTime, 0.0, 2.0);
            seconds = Math.Min(state.Duration.TotalSeconds, seconds + elapsed);
        }

        return TimeSpan.FromSeconds(Math.Max(0.0, seconds));
    }

    private string FormatSecondsCached(TimeSpan value, ref int cachedSec, ref string cachedText)
    {
        var total = Math.Max(0, (int)value.TotalSeconds);
        if (total != cachedSec)
        {
            cachedSec = total;
            cachedText = MediaTimeline.FormatTime(TimeSpan.FromSeconds(total));
        }

        return cachedText;
    }

    private static unsafe void ApplyLayerAlpha(ImDrawListPtr draw, int vertexStart, float alpha)
    {
        if (alpha >= 0.999f)
        {
            return;
        }

        var clamped = Math.Clamp(alpha, 0f, 1f);
        var vertices = draw.VtxBuffer;
        var data = vertices.Data;
        var count = vertices.Size;
        if (data == null)
        {
            return;
        }

        for (var index = Math.Max(0, vertexStart); index < count; index++)
        {
            var vertex = data + index;
            var color = vertex->Col;
            var sourceAlpha = (color >> 24) & 0xFFu;
            var targetAlpha = (uint)MathF.Round(sourceAlpha * clamped);
            vertex->Col = (color & 0x00FFFFFFu) | (targetAlpha << 24);
        }
    }

    private void DrawBackdrop(ImDrawListPtr draw, string path, Vector2 min, Vector2 max, float alpha, float radius)
    {
        if (alpha <= 0.001f || string.IsNullOrEmpty(path) || max.X <= min.X || max.Y <= min.Y)
        {
            return;
        }

        try
        {
            var texture = plugin.TextureProvider.GetFromFile(path).GetWrapOrDefault();
            if (texture != null)
            {
                draw.AddImageRounded(
                    texture.Handle,
                    min,
                    max,
                    Vector2.Zero,
                    Vector2.One,
                    ImGui.GetColorU32(new Vector4(1f, 1f, 1f, Math.Clamp(alpha, 0f, 1f))),
                    radius);
            }
        }
        catch
        {
            if (string.Equals(path, cachedModernBackdropPath, StringComparison.Ordinal))
            {
                cachedModernBackdropExists = false;
            }
        }
    }

    private void DrawSurface(Vector2 pos, Vector2 size, MediaSnapshot state, float scale, float deltaTime, float hoverEased)
    {
        var radius = 22f * scale;
        var draw = ImGui.GetWindowDrawList();
        var end = pos + size;

        var nextBackdrop = state.BlurredCoverPath ?? string.Empty;
        if (!string.Equals(nextBackdrop, cachedModernBackdropPath, StringComparison.Ordinal))
        {
            if (cachedModernBackdropExists && cachedModernBackdropPath.Length > 0)
            {
                prevModernBackdropPath = cachedModernBackdropPath;
                modernBackdropCrossfade = 0f;
            }

            cachedModernBackdropPath = nextBackdrop;
            cachedModernBackdropExists = nextBackdrop.Length > 0 && File.Exists(nextBackdrop);
        }

        if (modernBackdropCrossfade < 1f)
        {
            modernBackdropCrossfade = Math.Clamp(
                modernBackdropCrossfade + deltaTime / ModernBackdropFadeSeconds,
                0f,
                1f);
            if (modernBackdropCrossfade >= 1f)
            {
                prevModernBackdropPath = string.Empty;
            }
        }

        var targetTint = state.HasSession && state.CoverAccent.W > 0.05f
            ? state.CoverAccent
            : ModernAccent;
        modernSurfaceTint = Vector4.Lerp(modernSurfaceTint, targetTint, 1f - MathF.Exp(-deltaTime * 4.5f));

        var backdropEased = SmoothStep(modernBackdropCrossfade);
        var hasBackdrop = cachedModernBackdropExists || prevModernBackdropPath.Length > 0;
        var backdropStrength = IsDark ? 0.42f : 0.56f;
        if (prevModernBackdropPath.Length > 0 && backdropEased < 0.999f)
        {
            DrawBackdrop(draw, prevModernBackdropPath, pos, end, backdropStrength * (1f - backdropEased), radius);
        }

        if (cachedModernBackdropExists)
        {
            DrawBackdrop(draw, cachedModernBackdropPath, pos, end, backdropStrength * backdropEased, radius);
        }

        if (IsDark)
        {
            var r = Math.Clamp(0.085f + modernSurfaceTint.X * 0.055f, 0f, 1f);
            var g = Math.Clamp(0.095f + modernSurfaceTint.Y * 0.055f, 0f, 1f);
            var b = Math.Clamp(0.125f + modernSurfaceTint.Z * 0.065f, 0f, 1f);
            var a = hasBackdrop ? (0.83f - hoverEased * 0.03f) : 0.92f;
            draw.AddRectFilled(pos, end, ImGui.GetColorU32(new Vector4(r, g, b, a)), radius);

            var sheenInset = radius * (0.80f - hoverEased * 0.22f);
            draw.AddLine(
                new Vector2(pos.X + sheenInset, pos.Y + 1.2f * scale),
                new Vector2(end.X - sheenInset, pos.Y + 1.2f * scale),
                ImGui.GetColorU32(new Vector4(1f, 1f, 1f, 0.16f + hoverEased * 0.12f)),
                (1.1f + hoverEased * 0.25f) * scale);

            draw.AddRect(
                pos + new Vector2(0.5f * scale),
                end - new Vector2(0.5f * scale),
                ImGui.GetColorU32(new Vector4(0.88f, 0.93f, 1f, 0.12f + hoverEased * 0.09f)),
                radius,
                ImDrawFlags.None,
                1.1f * scale);
        }
        else
        {
            var baseR = Math.Clamp(0.968f + (modernSurfaceTint.X - 0.5f) * 0.024f, 0f, 1f);
            var baseG = Math.Clamp(0.974f + (modernSurfaceTint.Y - 0.5f) * 0.024f, 0f, 1f);
            var baseB = Math.Clamp(0.985f + (modernSurfaceTint.Z - 0.5f) * 0.024f, 0f, 1f);
            var baseAlpha = hasBackdrop ? (0.86f - hoverEased * 0.03f) : 0.965f;
            draw.AddRectFilled(pos, end, ImGui.GetColorU32(new Vector4(baseR, baseG, baseB, baseAlpha)), radius);

            var sheenInset = radius * (0.80f - hoverEased * 0.22f);
            draw.AddLine(
                new Vector2(pos.X + sheenInset, pos.Y + 1.25f * scale),
                new Vector2(end.X - sheenInset, pos.Y + 1.25f * scale),
                ImGui.GetColorU32(new Vector4(1f, 1f, 1f, 0.72f + hoverEased * 0.20f)),
                (1.2f + hoverEased * 0.3f) * scale);

            var borderR = 0.16f + (modernSurfaceTint.X - 0.16f) * hoverEased * 0.25f;
            var borderG = 0.20f + (modernSurfaceTint.Y - 0.20f) * hoverEased * 0.25f;
            var borderB = 0.27f + (modernSurfaceTint.Z - 0.27f) * hoverEased * 0.25f;
            draw.AddRect(
                pos + new Vector2(0.5f * scale),
                end - new Vector2(0.5f * scale),
                ImGui.GetColorU32(new Vector4(borderR, borderG, borderB, 0.11f + hoverEased * 0.07f)),
                radius,
                ImDrawFlags.None,
                1.1f * scale);
        }
    }

    private void DrawCover(Vector2 cardPos, Vector2 cardSize, MediaSnapshot state, float scale, float deltaTime, float hoverEased)
    {
        var verticalShift = MathF.Max(0f, cardSize.Y - 110f * scale) * 0.48f;
        var position = cardPos + new Vector2(ModernCoverLeft * scale, ModernCoverTop * scale + verticalShift);
        var baseOuterSize = ModernCoverSize * scale;
        var center = position + new Vector2(baseOuterSize * 0.5f);
        var draw = ImGui.GetWindowDrawList();

        var src = state.SourceAppUserModelId ?? string.Empty;
        var title = state.Title ?? string.Empty;
        var artist = state.Artist ?? string.Empty;
        if (!string.Equals(src, modernCoverSourceId, StringComparison.Ordinal)
            || !string.Equals(title, modernCoverTitle, StringComparison.Ordinal)
            || !string.Equals(artist, modernCoverArtist, StringComparison.Ordinal))
        {
            if (modernCoverTitle.Length > 0)
            {
                vinylTrackWave = 1f;
            }

            modernCoverSourceId = src;
            modernCoverTitle = title;
            modernCoverArtist = artist;
            modernCoverAngle = 0f;
        }

        var targetSpeed = (state.HasSession && state.IsPlaying) ? ModernCoverSpinSpeed : 0f;
        modernCoverVelocity = ExpApproach(modernCoverVelocity, targetSpeed, 5.2f, deltaTime);
        if (modernCoverVelocity > 0.0005f)
        {
            modernCoverAngle += deltaTime * modernCoverVelocity;
            if (modernCoverAngle >= MathF.Tau)
            {
                modernCoverAngle -= MathF.Tau;
            }
        }

        var nextCover = state.CoverPath ?? string.Empty;
        if (!string.Equals(nextCover, cachedModernCoverPath, StringComparison.Ordinal))
        {
            if (cachedModernCoverExists && cachedModernCoverPath.Length > 0)
            {
                prevModernCoverPath = cachedModernCoverPath;
                modernCoverCrossfade = 0f;
                vinylTrackWave = 1f;
            }

            cachedModernCoverPath = nextCover;
            cachedModernCoverExists = nextCover.Length > 0 && File.Exists(nextCover);
        }

        if (modernCoverCrossfade < 1f)
        {
            modernCoverCrossfade = Math.Clamp(modernCoverCrossfade + deltaTime / 0.34f, 0f, 1f);
            if (modernCoverCrossfade >= 1f)
            {
                prevModernCoverPath = string.Empty;
            }
        }

        var coverEased = EaseOutCubic(modernCoverCrossfade);
        var toggleKick = MathF.Sin(vinylTogglePulse * MathF.PI) * 0.032f;
        var discScale = 1f + hoverEased * 0.038f + toggleKick;
        var outerRadius = baseOuterSize * 0.5f * discScale;
        var artRadius = ModernCoverArtSize * scale * 0.5f * discScale;

        if (eqActivityAnim > 0.01f)
        {
            var breath = 0.5f + 0.5f * MathF.Sin((float)ImGui.GetTime() * 2.4f);
            var auraRadius = outerRadius + (2.4f + breath * 2.2f) * scale;
            var auraAlpha = (IsDark ? 0.11f : 0.06f + breath * 0.065f) * eqActivityAnim;
            draw.AddCircleFilled(
                center,
                auraRadius,
                ImGui.GetColorU32(new Vector4(ModernAccent.X, ModernAccent.Y, ModernAccent.Z, auraAlpha)),
                72);
        }

        var waveSignal = MathF.Max(vinylTogglePulse, vinylTrackWave);
        if (waveSignal > 0.01f)
        {
            var waveProgress = 1f - waveSignal;
            var waveRadius = outerRadius + (1f + EaseOutCubic(waveProgress) * 9.5f) * scale;
            draw.AddCircle(
                center,
                waveRadius,
                ImGui.GetColorU32(new Vector4(ModernAccent.X, ModernAccent.Y, ModernAccent.Z, waveSignal * 0.34f)),
                72,
                1.5f * scale);
        }

        var shadowOffset = (2.4f + hoverEased * 1.4f) * scale;
        var shadowAlpha = IsDark ? (0.28f + hoverEased * 0.10f) : (0.10f + hoverEased * 0.05f);
        draw.AddCircleFilled(
            center + new Vector2(0f, shadowOffset),
            outerRadius + (1.4f + hoverEased * 0.8f) * scale,
            ImGui.GetColorU32(new Vector4(0.02f, 0.04f, 0.08f, shadowAlpha)),
            72);

        var cos = MathF.Cos(modernCoverAngle);
        var sin = MathF.Sin(modernCoverAngle);

        bool DrawRotatedCover(string path, float radiusScale, float alpha)
        {
            if (string.IsNullOrEmpty(path) || alpha <= 0.005f)
            {
                return false;
            }

            try
            {
                var texture = plugin.TextureProvider.GetFromFile(path).GetWrapOrDefault();
                if (texture != null)
                {
                    var r = artRadius * radiusScale;
                    var right = new Vector2(cos, sin) * r;
                    var down = new Vector2(-sin, cos) * r;
                    draw.AddImageQuad(
                        texture.Handle,
                        center - right - down,
                        center + right - down,
                        center + right + down,
                        center - right + down,
                        new Vector2(0f, 0f),
                        new Vector2(1f, 0f),
                        new Vector2(1f, 1f),
                        new Vector2(0f, 1f),
                        ImGui.GetColorU32(new Vector4(1f, 1f, 1f, alpha)));
                    return true;
                }
            }
            catch
            {
                if (string.Equals(path, cachedModernCoverPath, StringComparison.Ordinal))
                {
                    cachedModernCoverExists = false;
                }
            }

            return false;
        }

        var drewImage = false;
        if (prevModernCoverPath.Length > 0 && coverEased < 0.999f)
        {
            drewImage |= DrawRotatedCover(prevModernCoverPath, 1f + 0.06f * coverEased, 1f - coverEased);
        }

        if (cachedModernCoverExists)
        {
            var scaleIn = 0.88f + 0.12f * EaseOutBack(modernCoverCrossfade, 1.1f);
            drewImage |= DrawRotatedCover(cachedModernCoverPath, scaleIn, coverEased);
        }

        if (!drewImage)
        {
            draw.AddCircleFilled(center, artRadius, ImGui.GetColorU32(new Vector4(0.14f, 0.17f, 0.22f, 1f)), 64);
        }

        var ringThickness = outerRadius - artRadius;
        draw.AddCircle(center, (outerRadius + artRadius) * 0.5f, ImGui.GetColorU32(new Vector4(0.055f, 0.062f, 0.076f, 1f)), 96, ringThickness);

        draw.AddCircle(center, artRadius + ringThickness * 0.28f, ImGui.GetColorU32(new Vector4(1f, 1f, 1f, 0.055f)), 84, 0.8f);
        draw.AddCircle(center, artRadius + ringThickness * 0.56f, ImGui.GetColorU32(new Vector4(1f, 1f, 1f, 0.045f)), 84, 0.8f);
        draw.AddCircle(center, artRadius + ringThickness * 0.80f, ImGui.GetColorU32(new Vector4(1f, 1f, 1f, 0.032f)), 84, 0.8f);

        var sheenRadius = artRadius + ringThickness * 0.50f;
        var sheenShift = MathF.Sin(modernCoverAngle * 2f) * 0.14f + hoverEased * 0.22f;
        var sheenColor = ImGui.GetColorU32(new Vector4(1f, 1f, 1f, 0.085f + hoverEased * 0.04f));
        draw.PathClear();
        draw.PathArcTo(center, sheenRadius, -2.55f + sheenShift, -1.82f + sheenShift, 18);
        draw.PathStroke(sheenColor, ImDrawFlags.None, ringThickness * 0.52f);
        draw.PathClear();
        draw.PathArcTo(center, sheenRadius, 0.60f + sheenShift, 1.33f + sheenShift, 18);
        draw.PathStroke(sheenColor, ImDrawFlags.None, ringThickness * 0.52f);

        draw.AddCircle(center, outerRadius - 0.6f * scale, ImGui.GetColorU32(new Vector4(0.36f, 0.41f, 0.50f, (IsDark ? 0.58f : 0.48f) + hoverEased * 0.14f)), 96, 1.1f);
        draw.AddCircle(center, artRadius + 0.35f * scale, ImGui.GetColorU32(new Vector4(0f, 0f, 0f, 0.68f)), 84, 1.3f);

        draw.AddCircleFilled(center, 3.0f * scale * discScale, ImGui.GetColorU32(new Vector4(0.08f, 0.10f, 0.13f, 0.82f)), 24);
        draw.AddCircle(center, 3.0f * scale * discScale, ImGui.GetColorU32(new Vector4(1f, 1f, 1f, 0.34f)), 24, 0.9f);

        if (!drewImage)
        {
            draw.AddText(ImGui.GetFont(), 15f, center - new Vector2(7f, 11f), ImGui.GetColorU32(new Vector4(0.9f, 0.94f, 1f, 0.85f)), "♪");
        }
    }

    private void DrawIdle(Vector2 cardPos, Vector2 cardSize, MediaSnapshot state, float scale, float deltaTime, float hoverMorph)
    {
        var copy = GetModernCopy(state);
        var primary = state.HasSession && !string.IsNullOrWhiteSpace(state.LyricText)
            ? state.LyricText
            : copy.Title;
        var secondary = copy.Subtitle;

        if (!string.Equals(primary, currentLyricText, StringComparison.Ordinal))
        {
            if (currentLyricText.Length > 0)
            {
                previousLyricText = currentLyricText;
                lyricTransitionProgress = 0f;
            }

            currentLyricText = primary;
        }

        if (lyricTransitionProgress < 1f)
        {
            lyricTransitionProgress = Math.Clamp(lyricTransitionProgress + deltaTime / ModernLyricFadeSeconds, 0f, 1f);
            if (lyricTransitionProgress >= 1f)
            {
                previousLyricText = string.Empty;
            }
        }

        var lyricEased = EaseOutCubic(lyricTransitionProgress);
        var textX = ModernTextX * scale;
        var laneWidth = MathF.Max(10f, cardSize.X - 18f * scale - textX);
        var verticalShift = MathF.Max(0f, cardSize.Y - 110f * scale) * 0.48f;
        var headerShift = MathF.Max(0f, cardSize.Y - 110f * scale) * 0.22f;
        var draw = ImGui.GetWindowDrawList();
        var elapsed = UpdateMarquee(primary, secondary);

        var idlePrimaryY = 20f * scale + verticalShift;
        var targetTitleY = 8f * scale + headerShift;
        var morphedPrimaryY = idlePrimaryY + (targetTitleY - idlePrimaryY) * hoverMorph;
        var primaryScale = 1f - 0.16f * hoverMorph;
        var softenFactor = MathF.Sin(hoverMorph * MathF.PI);
        var ink = InkColor;

        using (PushFont(primaryFont))
        {
            var fontSize = ImGui.GetFontSize() * primaryScale;
            var basePos = cardPos + new Vector2(textX, morphedPrimaryY);
            var laneSize = new Vector2(laneWidth, fontSize + 6f * scale);

            if (previousLyricText.Length > 0 && lyricEased < 0.999f)
            {
                var outOffset = new Vector2(0f, -8f * scale * lyricEased);
                var outFont = fontSize * (1f - 0.04f * lyricEased);
                var outColor = ImGui.GetColorU32(new Vector4(ink.X, ink.Y, ink.Z, 1f - lyricEased));
                DrawMarqueeText(draw, previousLyricText, basePos + outOffset, laneSize, outFont, outColor, bold: true, elapsed: 0f);
            }

            var inPos = basePos + new Vector2(0f, 8f * scale * (1f - lyricEased));
            if (softenFactor > 0.05f)
            {
                var blurShift = 1.6f * scale * softenFactor;
                var blurColor = ImGui.GetColorU32(new Vector4(ink.X, ink.Y, ink.Z, 0.22f * softenFactor * lyricEased));
                DrawMarqueeText(draw, primary, inPos + new Vector2(0f, -blurShift), laneSize, fontSize, blurColor, bold: false, elapsed);
                DrawMarqueeText(draw, primary, inPos + new Vector2(0f, blurShift), laneSize, fontSize, blurColor, bold: false, elapsed);
            }

            var inColor = ImGui.GetColorU32(new Vector4(ink.X, ink.Y, ink.Z, lyricEased));
            DrawMarqueeText(draw, primary, inPos, laneSize, fontSize, inColor, bold: true, elapsed);
        }

        var idleSecondaryY = 53f * scale + verticalShift;
        var targetArtistY = 29f * scale + headerShift;
        var morphedSecondaryY = idleSecondaryY + (targetArtistY - idleSecondaryY) * hoverMorph;
        var secondaryScale = 1f - 0.11f * hoverMorph;
        var eqReserve = state.HasSession ? 24f * scale : 0f;

        using (PushFont(bodyFont))
        {
            var fontSize = ImGui.GetFontSize() * secondaryScale;
            DrawMarqueeText(
                draw,
                secondary,
                cardPos + new Vector2(textX, morphedSecondaryY),
                new Vector2(MathF.Max(10f, laneWidth - eqReserve), fontSize + 4f * scale),
                fontSize,
                ImGui.GetColorU32(MutedColor),
                bold: false,
                elapsed);

            if (state.HasSession)
            {
                DrawMiniEqualizer(
                    draw,
                    new Vector2(cardPos.X + cardSize.X - 30f * scale, cardPos.Y + morphedSecondaryY + fontSize * 0.78f),
                    scale,
                    eqActivityAnim);
            }
        }

        DrawIdleProgress(cardPos, cardSize, state, scale, hoverMorph);
    }

    private static void DrawMiniEqualizer(ImDrawListPtr draw, Vector2 basePos, float scale, float activity)
    {
        var time = (float)ImGui.GetTime();
        var barWidth = 2.4f * scale;
        var barGap = 2.2f * scale;
        var maxBarHeight = 10.5f * scale;
        var minBarHeight = 2.4f * scale;
        var color = ImGui.GetColorU32(new Vector4(
            ModernAccent.X,
            ModernAccent.Y,
            ModernAccent.Z,
            0.40f + activity * 0.56f));

        for (var i = 0; i < 3; i++)
        {
            var wave = 0.5f + 0.5f * MathF.Sin(time * (5.2f + i * 1.45f) + i * 1.9f);
            var secondaryWave = 0.5f + 0.5f * MathF.Cos(time * (3.1f + i * 0.9f) + i * 0.7f);
            var combined = wave * 0.65f + secondaryWave * 0.35f;
            var height = minBarHeight + (maxBarHeight - minBarHeight) * combined * activity;
            var x = basePos.X + i * (barWidth + barGap);
            draw.AddRectFilled(
                new Vector2(x, basePos.Y - height),
                new Vector2(x + barWidth, basePos.Y),
                color,
                barWidth * 0.5f);
        }
    }

    private void DrawIdleProgress(Vector2 cardPos, Vector2 cardSize, MediaSnapshot state, float scale, float hoverMorph)
    {
        if (!state.HasSession || state.Duration <= TimeSpan.Zero)
        {
            return;
        }

        var draw = ImGui.GetWindowDrawList();
        var sideInset = (22f + 31f * hoverMorph) * scale;
        var left = cardPos.X + sideInset;
        var right = cardPos.X + cardSize.X - sideInset;
        var thickness = 3.4f * scale;
        var y = cardPos.Y + cardSize.Y - 21f * scale;
        var smoothPos = GetSmoothPosition(state);
        var progress = Math.Clamp((float)(smoothPos / state.Duration), 0f, 1f);
        var trackColor = IsDark
            ? new Vector4(1f, 1f, 1f, 0.14f)
            : new Vector4(0.10f, 0.14f, 0.20f, 0.13f);
        var fillColor = IsDark
            ? new Vector4(ModernAccent.X, ModernAccent.Y, ModernAccent.Z, 0.85f)
            : new Vector4(0.12f, 0.16f, 0.21f, 0.78f);

        draw.AddRectFilled(new Vector2(left, y), new Vector2(right, y + thickness), ImGui.GetColorU32(trackColor), thickness);
        if (progress > 0f)
        {
            draw.AddRectFilled(
                new Vector2(left, y),
                new Vector2(left + (right - left) * progress, y + thickness),
                ImGui.GetColorU32(fillColor),
                thickness);
        }
    }

    private void DrawPlaylist(Vector2 cardPos, Vector2 cardSize, float scale, bool interactive, float deltaTime, float expandEased)
    {
        var draw = ImGui.GetWindowDrawList();
        var slideY = (1f - expandEased) * 8f * scale;
        var left = cardPos.X + 18f * scale;
        var right = cardPos.X + cardSize.X - 14f * scale;
        var closeSize = 24f * scale;
        var closePosition = new Vector2(right - closeSize, cardPos.Y + 6f * scale + slideY);
        var backSize = 24f * scale;
        var backPosition = new Vector2(left, cardPos.Y + 6f * scale + slideY);
        var headerLeft = left + backSize + 8f * scale;
        var listTop = cardPos.Y + 42f * scale + slideY;
        var listBottom = cardPos.Y + cardSize.Y - 14f * scale;
        var scrollWidth = 5f * scale;
        var scrollX = cardPos.X + cardSize.X - 14f * scale - scrollWidth;
        var rowLeft = left;
        var rowRight = scrollX - 9f * scale;

        float headerWidth;
        using (PushFont(titleFont))
        {
            draw.AddText(ImGui.GetFont(), ImGui.GetFontSize(), new Vector2(headerLeft, cardPos.Y + 10f * scale + slideY), ImGui.GetColorU32(InkColor), "播放列表");
            headerWidth = ImGui.CalcTextSize("播放列表").X;
        }

        var playlist = plugin.Playlist;
        if (playlist is not null)
        {
            var info = plugin.PlaylistBusy
                ? "正在播放所选歌曲…"
                : !string.IsNullOrWhiteSpace(plugin.PlaylistError)
                    ? plugin.PlaylistError
                    : string.IsNullOrWhiteSpace(playlist.PlaylistName)
                        ? $"{playlist.Items.Count} 首"
                        : $"{playlist.PlaylistName} · {playlist.Items.Count} 首";
            var infoColor = !plugin.PlaylistBusy && !string.IsNullOrWhiteSpace(plugin.PlaylistError)
                ? new Vector4(0.90f, 0.34f, 0.28f, 1f)
                : MutedColor;
            using (PushFont(smallFont))
            {
                var infoX = headerLeft + headerWidth + 12f * scale;
                draw.PushClipRect(new Vector2(infoX, cardPos.Y + 7f * scale + slideY), new Vector2(right - closeSize - 8f * scale, cardPos.Y + 34f * scale + slideY), true);
                draw.AddText(ImGui.GetFont(), ImGui.GetFontSize(), new Vector2(infoX, cardPos.Y + 15f * scale + slideY), ImGui.GetColorU32(infoColor), info);
                draw.PopClipRect();
            }
        }

        if (DrawIconButton("##ModernPlaylistBack", ModernIcon.Back, backPosition, backSize, scale, true, "返回播放器", interactive: interactive, deltaTime: deltaTime))
        {
            plugin.ClosePlaylistPanel();
            return;
        }

        if (DrawIconButton("##ModernPlaylistClose", ModernIcon.Close, closePosition, closeSize, scale, true, "返回播放器", interactive: interactive, deltaTime: deltaTime))
        {
            plugin.ClosePlaylistPanel();
            return;
        }

        void DrawMessage(string message)
        {
            draw.PushClipRect(new Vector2(rowLeft, listTop), new Vector2(rowRight, MathF.Max(listTop + 1f, listBottom)), true);
            using (PushFont(bodyFont))
            {
                draw.AddText(ImGui.GetFont(), ImGui.GetFontSize(), new Vector2(rowLeft + 4f * scale, listTop + 4f * scale), ImGui.GetColorU32(MutedColor), message);
            }

            draw.PopClipRect();
        }

        if (plugin.PlaylistLoading && playlist is null)
        {
            DrawMessage("正在读取播放列表…");
            return;
        }

        if (playlist is null)
        {
            DrawMessage(string.IsNullOrWhiteSpace(plugin.PlaylistError) ? "暂无播放列表数据" : plugin.PlaylistError);
            return;
        }

        var items = playlist.Items;
        if (items.Count == 0)
        {
            DrawMessage("播放列表为空");
            return;
        }

        if (listBottom - listTop < 24f * scale)
        {
            return;
        }

        var maxOffset = Math.Max(0, items.Count - 5);
        plugin.PlaylistScrollOffset = Math.Clamp(plugin.PlaylistScrollOffset, 0, maxOffset);
        modernPlaylistScrollVisual = ExpApproach(modernPlaylistScrollVisual, plugin.PlaylistScrollOffset, 16f, deltaTime);
        var rowHeight = 32f * scale;

        if (interactive && ImGui.IsMouseHoveringRect(new Vector2(rowLeft, listTop), new Vector2(scrollX + scrollWidth, listBottom)))
        {
            var wheel = ImGui.GetIO().MouseWheel;
            if (MathF.Abs(wheel) > 0.01f)
            {
                plugin.PlaylistScrollOffset = Math.Clamp(plugin.PlaylistScrollOffset - (int)MathF.Round(wheel), 0, maxOffset);
            }
        }

        draw.PushClipRect(new Vector2(rowLeft, listTop), new Vector2(rowRight, listBottom), true);
        for (var row = 0; row < 5; row++)
        {
            var index = plugin.PlaylistScrollOffset + row;
            if (index >= items.Count)
            {
                break;
            }

            var rowT = EaseOutCubic(SubProgress(modernPlaylistProgress, row * 0.055f, 0.65f + row * 0.055f));
            var rowTop = listTop + row * rowHeight + (1f - rowT) * 10f * scale;
            var rowMin = new Vector2(rowLeft, rowTop);
            var rowMax = new Vector2(rowRight, rowTop + rowHeight);
            var item = items[index];
            var isCurrent = index == playlist.CurrentIndex;

            ImGui.SetCursorScreenPos(rowMin);
            using (ImRaii.Disabled(plugin.PlaylistBusy || !interactive))
            {
                if (ImGui.InvisibleButton(PlaylistRowIds[row], new Vector2(rowMax.X - rowMin.X, rowHeight)))
                {
                    _ = plugin.PlayPlaylistItemAsync(item.Id);
                }
            }

            var rowHovered = ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled);
            playlistRowHoverAnim[row] = ExpApproach(playlistRowHoverAnim[row], rowHovered ? 1f : 0f, 18f, deltaTime);
            var hoverAmt = playlistRowHoverAnim[row];
            var rowVtxStart = draw.VtxBuffer.Size;

            if (isCurrent)
            {
                draw.AddRectFilled(rowMin, rowMax, ImGui.GetColorU32(new Vector4(ModernAccent.X, ModernAccent.Y, ModernAccent.Z, (IsDark ? 0.20f : 0.13f) + hoverAmt * 0.06f)), 9f * scale);
            }
            else if (hoverAmt > 0.01f)
            {
                var hoverBg = IsDark
                    ? new Vector4(1f, 1f, 1f, 0.08f * hoverAmt)
                    : new Vector4(0.10f, 0.14f, 0.22f, 0.065f * hoverAmt);
                draw.AddRectFilled(rowMin, rowMax, ImGui.GetColorU32(hoverBg), 9f * scale);
            }

            if (isCurrent)
            {
                var dotPulse = 0.5f + 0.5f * MathF.Sin((float)ImGui.GetTime() * 3.4f);
                var dotCenter = new Vector2(rowLeft + 8f * scale, rowTop + rowHeight * 0.5f);
                draw.AddCircleFilled(dotCenter, (2.8f + dotPulse * 1.4f) * scale, ImGui.GetColorU32(new Vector4(ModernAccent.X, ModernAccent.Y, ModernAccent.Z, 0.24f * (1f - dotPulse * 0.5f))), 20);
                draw.AddCircleFilled(dotCenter, 2.8f * scale, ImGui.GetColorU32(ModernAccent), 20);
            }

            var textX = rowLeft + 18f * scale;
            var laneWidth = MathF.Max(10f, rowRight - textX - 8f * scale);
            using (PushFont(bodyFont))
            {
                var fSize = ImGui.GetFontSize();
                DrawMarqueeText(draw, item.Title, new Vector2(textX, rowTop + 1f * scale), new Vector2(laneWidth, fSize + 2f * scale), fSize, ImGui.GetColorU32(InkColor), bold: isCurrent, elapsed: 0f);
            }

            using (PushFont(smallFont))
            {
                var fSize = ImGui.GetFontSize();
                DrawMarqueeText(draw, item.Artist, new Vector2(textX, rowTop + 17f * scale), new Vector2(laneWidth, fSize + 2f * scale), fSize, ImGui.GetColorU32(MutedColor), bold: false, elapsed: 0f);
            }

            if (rowT < 0.999f)
            {
                ApplyLayerAlpha(draw, rowVtxStart, rowT);
            }
        }

        draw.PopClipRect();

        var trackHeight = MathF.Max(1f, listBottom - listTop);
        var scrollTrack = IsDark ? new Vector4(1f, 1f, 1f, 0.10f) : new Vector4(0.10f, 0.14f, 0.20f, 0.09f);
        draw.AddRectFilled(new Vector2(scrollX, listTop), new Vector2(scrollX + scrollWidth, listBottom), ImGui.GetColorU32(scrollTrack), 2.5f * scale);
        if (maxOffset > 0)
        {
            var thumbHeight = MathF.Max(22f * scale, trackHeight * 5f / items.Count);
            var thumbTop = listTop + (trackHeight - thumbHeight) * Math.Clamp(modernPlaylistScrollVisual / maxOffset, 0f, 1f);
            var scrollHovered = false;
            var scrollActive = false;
            if (interactive)
            {
                ImGui.SetCursorScreenPos(new Vector2(scrollX - 4f * scale, listTop));
                ImGui.InvisibleButton("##ModernPlaylistScroll", new Vector2(16f * scale, trackHeight));
                scrollHovered = ImGui.IsItemHovered();
                scrollActive = ImGui.IsItemActive();
                if (scrollActive)
                {
                    var ratio = Math.Clamp((ImGui.GetIO().MousePos.Y - listTop) / MathF.Max(1f, trackHeight), 0f, 1f);
                    var usable = MathF.Max(1f, trackHeight - thumbHeight);
                    var thumbStart = Math.Clamp(ratio * trackHeight - thumbHeight * 0.5f, 0f, usable);
                    plugin.PlaylistScrollOffset = (int)MathF.Round(thumbStart / usable * maxOffset);
                    modernPlaylistScrollVisual = plugin.PlaylistScrollOffset;
                }
            }

            scrollHoverAnim = ExpApproach(scrollHoverAnim, (scrollHovered || scrollActive) ? 1f : 0f, 16f, deltaTime);
            var thumbColor = IsDark
                ? new Vector4(0.86f, 0.90f, 0.96f, 0.36f + scrollHoverAnim * 0.34f)
                : new Vector4(0.20f, 0.24f, 0.30f, 0.48f + scrollHoverAnim * 0.30f);
            draw.AddRectFilled(new Vector2(scrollX, thumbTop), new Vector2(scrollX + scrollWidth, thumbTop + thumbHeight), ImGui.GetColorU32(thumbColor), 2.5f * scale);
        }
    }

    private static (float Alpha, float OffsetY, float Scale) ComputeStaggerSpring(
        float progress,
        bool entering,
        float start,
        float end,
        float liftPixels,
        float minScale,
        float overshoot)
    {
        var raw = SubProgress(progress, start, end);
        var alpha = SmoothStep(raw);
        var motion = entering ? EaseOutBack(raw, overshoot) : EaseOutCubic(raw);
        return (alpha, (1f - motion) * liftPixels, MathF.Max(0.2f, minScale + (1f - minScale) * motion));
    }

    private void DrawControls(
        Vector2 cardPos,
        Vector2 cardSize,
        MediaSnapshot state,
        float scale,
        bool interactive,
        float deltaTime,
        float revealProgress,
        bool entering)
    {
        var copy = GetModernCopy(state);
        var draw = ImGui.GetWindowDrawList();
        var elapsed = UpdateMarquee(copy.Title, copy.Subtitle);
        var textX = ModernTextX * scale;
        var right = cardSize.X - 14f * scale;
        var hideSize = 24f * scale;
        var lockSize = 22f * scale;
        var listSize = 22f * scale;
        var buttonGap = 8f * scale;
        var headerShift = MathF.Max(0f, cardSize.Y - 110f * scale) * 0.22f;
        var headerWidth = MathF.Max(10f, right - textX - hideSize - lockSize - buttonGap - 8f * scale);

        var headerRaw = SubProgress(revealProgress, 0.14f, 0.85f);
        var headerAlpha = SmoothStep(headerRaw);
        var headerSlide = (1f - EaseOutQuart(headerRaw)) * 8f * scale;
        if (headerAlpha > 0.005f)
        {
            var headerVtx = draw.VtxBuffer.Size;
            using (PushFont(titleFont))
            {
                var fSize = ImGui.GetFontSize();
                DrawMarqueeText(draw, copy.Title, cardPos + new Vector2(textX, 8f * scale + headerShift + headerSlide), new Vector2(headerWidth, fSize + 2f * scale), fSize, ImGui.GetColorU32(InkColor), bold: true, elapsed);
            }

            using (PushFont(smallFont))
            {
                var fSize = ImGui.GetFontSize();
                DrawMarqueeText(draw, copy.Subtitle, cardPos + new Vector2(textX, 29f * scale + headerShift + headerSlide * 1.15f), new Vector2(headerWidth, fSize + 2f * scale), fSize, ImGui.GetColorU32(MutedColor), bold: false, elapsed);
            }

            ApplyLayerAlpha(draw, headerVtx, headerAlpha);
        }

        var actionsRaw = SubProgress(revealProgress, 0.16f, 0.88f);
        var actionsAlpha = SmoothStep(actionsRaw);
        var actionsSlideX = (1f - EaseOutCubic(actionsRaw)) * 6f * scale;
        var hidePosition = cardPos + new Vector2(right - hideSize + actionsSlideX, 8f * scale + headerShift);
        var lockPosition = cardPos + new Vector2(right - hideSize - buttonGap - lockSize + actionsSlideX * 1.3f, 9f * scale + headerShift);

        if (actionsAlpha > 0.005f)
        {
            var actionsVtx = draw.VtxBuffer.Size;
            var lockBounce = lockPopAnim < 1f ? (0.82f + 0.18f * EaseOutBack(lockPopAnim, 1.8f)) : 1f;
            if (DrawIconButton(
                    "##ModernLock",
                    plugin.Config.OverlayLocked ? ModernIcon.Lock : ModernIcon.Unlock,
                    lockPosition,
                    lockSize,
                    scale,
                    true,
                    plugin.Config.OverlayLocked ? "解锁窗口位置和尺寸" : "锁定窗口位置和尺寸",
                    interactive: interactive,
                    deltaTime: deltaTime,
                    toggled: plugin.Config.OverlayLocked,
                    extraScale: lockBounce))
            {
                plugin.ToggleLock();
            }

            if (DrawIconButton(
                    "##ModernHide",
                    ModernIcon.Close,
                    hidePosition,
                    hideSize,
                    scale,
                    true,
                    "隐藏悬浮窗（可用 /music 恢复）",
                    interactive: interactive,
                    deltaTime: deltaTime))
            {
                plugin.SetOverlayVisible(false);
            }

            ApplyLayerAlpha(draw, actionsVtx, actionsAlpha);
        }

        var contentWidth = MathF.Max(10f, right - textX);
        var volumeWidth = Math.Clamp(contentWidth * 0.32f, 72f * scale, 112f * scale);
        var volumeX = right - volumeWidth;
        var controlsRight = volumeX - 10f * scale;
        var previousSize = 30f * scale;
        var playSize = 40f * scale;
        var modeSize = 22f * scale;
        var verticalShift = MathF.Max(0f, cardSize.Y - 110f * scale) * 0.48f;
        var centerY = 63f * scale + verticalShift;

        var preferredModeGap = 16f * scale;
        var preferredGap = playSize * 0.45f;
        var fixedTransportWidth = modeSize + previousSize * 2f + playSize + listSize;
        var preferredGaps = preferredModeGap * 2f + preferredGap * 2f;
        var availableTransport = MathF.Max(0f, controlsRight - textX);
        var gapScale = MathF.Min(1f, MathF.Max(0f, availableTransport - fixedTransportWidth) / MathF.Max(1f, preferredGaps));
        var modeGap = preferredModeGap * gapScale;
        var gap = preferredGap * gapScale;
        var transportCenterX = (textX + controlsRight) * 0.5f;
        var transportWidth = fixedTransportWidth + modeGap * 2f + gap * 2f;
        var transportLeft = transportCenterX - transportWidth * 0.5f;
        var modeCenterX = transportLeft + modeSize * 0.5f;
        var previousCenterX = transportLeft + modeSize + modeGap + previousSize * 0.5f;
        var playCenterX = previousCenterX + previousSize * 0.5f + gap + playSize * 0.5f;
        var nextCenterX = playCenterX + playSize * 0.5f + gap + previousSize * 0.5f;
        var playlistCenterX = nextCenterX + previousSize * 0.5f + modeGap + listSize * 0.5f;

        var playSpring = ComputeStaggerSpring(revealProgress, entering, 0.04f, 0.72f, 15f * scale, 0.78f, 1.40f);
        var innerSpring = ComputeStaggerSpring(revealProgress, entering, 0.12f, 0.82f, 13f * scale, 0.84f, 1.35f);
        var outerSpring = ComputeStaggerSpring(revealProgress, entering, 0.20f, 0.92f, 11f * scale, 0.86f, 1.25f);

        var hasPlaybackMode = !string.IsNullOrEmpty(state.PlaybackMode);
        if (outerSpring.Alpha > 0.005f)
        {
            var modeVtx = draw.VtxBuffer.Size;
            var modeBounce = modePopAnim < 1f ? (0.76f + 0.24f * EaseOutBack(modePopAnim, 1.7f)) : 1f;
            if (DrawIconButton(
                    "##ModernPlaybackMode",
                    GetPlaybackModeIcon(state.PlaybackMode),
                    cardPos + new Vector2(modeCenterX - modeSize * 0.5f, centerY - modeSize * 0.5f + outerSpring.OffsetY),
                    modeSize,
                    scale,
                    hasPlaybackMode,
                    "播放模式：" + GetPlaybackModeLabel(state.PlaybackMode),
                    interactive: interactive,
                    deltaTime: deltaTime,
                    disabledTooltip: "当前播放器不可用",
                    extraScale: outerSpring.Scale * modeBounce))
            {
                _ = plugin.CyclePlaybackModeAsync();
            }

            ApplyLayerAlpha(draw, modeVtx, outerSpring.Alpha);
        }

        if (innerSpring.Alpha > 0.005f)
        {
            var prevVtx = draw.VtxBuffer.Size;
            var prevKickX = -MathF.Sin(prevKickAnim * MathF.PI) * 3.8f * scale;
            if (DrawIconButton(
                    "##ModernPrevious",
                    ModernIcon.Previous,
                    cardPos + new Vector2(previousCenterX - previousSize * 0.5f + prevKickX, centerY - previousSize * 0.5f + innerSpring.OffsetY),
                    previousSize,
                    scale,
                    state.CanPrevious,
                    "上一曲",
                    interactive: interactive,
                    deltaTime: deltaTime,
                    extraScale: innerSpring.Scale))
            {
                prevKickAnim = 1f;
                _ = plugin.ExecuteMediaCommandAsync(MediaControlKind.Previous);
            }

            ApplyLayerAlpha(draw, prevVtx, innerSpring.Alpha);
        }

        if (playSpring.Alpha > 0.005f)
        {
            var playVtx = draw.VtxBuffer.Size;
            if (DrawIconButton(
                    "##ModernPlayPause",
                    state.IsPlaying ? ModernIcon.Pause : ModernIcon.Play,
                    cardPos + new Vector2(playCenterX - playSize * 0.5f, centerY - playSize * 0.5f + playSpring.OffsetY),
                    playSize,
                    scale,
                    state.CanPlayPause,
                    state.IsPlaying ? "暂停" : "播放",
                    primary: true,
                    interactive: interactive,
                    deltaTime: deltaTime,
                    extraScale: playSpring.Scale,
                    morphPlayPause: true))
            {
                _ = plugin.ExecuteMediaCommandAsync(MediaControlKind.PlayPause);
            }

            ApplyLayerAlpha(draw, playVtx, playSpring.Alpha);
        }

        if (innerSpring.Alpha > 0.005f)
        {
            var nextVtx = draw.VtxBuffer.Size;
            var nextKickX = MathF.Sin(nextKickAnim * MathF.PI) * 3.8f * scale;
            if (DrawIconButton(
                    "##ModernNext",
                    ModernIcon.Next,
                    cardPos + new Vector2(nextCenterX - previousSize * 0.5f + nextKickX, centerY - previousSize * 0.5f + innerSpring.OffsetY),
                    previousSize,
                    scale,
                    state.CanNext,
                    "下一曲",
                    interactive: interactive,
                    deltaTime: deltaTime,
                    extraScale: innerSpring.Scale))
            {
                nextKickAnim = 1f;
                _ = plugin.ExecuteMediaCommandAsync(MediaControlKind.Next);
            }

            ApplyLayerAlpha(draw, nextVtx, innerSpring.Alpha);
        }

        var hasNetEasePlaylist = Plugin.IsNetEaseSource(state.SourceAppUserModelId);
        if (outerSpring.Alpha > 0.005f)
        {
            var listVtx = draw.VtxBuffer.Size;
            if (DrawIconButton(
                    "##ModernPlaylist",
                    ModernIcon.List,
                    cardPos + new Vector2(playlistCenterX - listSize * 0.5f, centerY - listSize * 0.5f + outerSpring.OffsetY),
                    listSize,
                    scale,
                    state.HasSession,
                    hasNetEasePlaylist ? "播放列表" : "播放记录（当前会话）",
                    interactive: interactive,
                    deltaTime: deltaTime,
                    disabledTooltip: "当前播放器不可用",
                    extraScale: outerSpring.Scale))
            {
                plugin.OpenPlaylistPanel();
                return;
            }

            ApplyLayerAlpha(draw, listVtx, outerSpring.Alpha);
        }

        var volSpring = ComputeStaggerSpring(revealProgress, entering, 0.24f, 0.96f, 11f * scale, 1f, 1.15f);
        if (volSpring.Alpha > 0.005f)
        {
            var volVtx = draw.VtxBuffer.Size;
            DrawVolume(cardPos + new Vector2(volumeX, centerY - 13f * scale + volSpring.OffsetY), volumeWidth, cardPos.Y + centerY + volSpring.OffsetY, state, scale, interactive, deltaTime);
            ApplyLayerAlpha(draw, volVtx, volSpring.Alpha);
        }

        var seekSpring = ComputeStaggerSpring(revealProgress, entering, 0.18f, 0.94f, 10f * scale, 1f, 1.10f);
        if (seekSpring.Alpha > 0.005f)
        {
            var seekVtx = draw.VtxBuffer.Size;
            DrawHoverProgress(cardPos + new Vector2(0f, seekSpring.OffsetY), cardSize, state, scale, interactive, deltaTime);
            ApplyLayerAlpha(draw, seekVtx, seekSpring.Alpha);
        }

        if (interactive)
        {
            var coverHit = cardPos + new Vector2(ModernCoverLeft * scale, ModernCoverTop * scale + verticalShift);
            DrawDragRegion(coverHit, new Vector2(ModernCoverSize * scale), "ModernDrag");
        }
    }

    private void DrawDragRegion(Vector2 pos, Vector2 size, string id)
    {
        if (plugin.Config.OverlayLocked || size.X <= 1f || size.Y <= 1f)
        {
            return;
        }

        ImGui.SetCursorScreenPos(pos);
        ImGui.InvisibleButton("##" + id, size);
        if (ImGui.IsItemActive())
        {
            pendingWindowDrag += ImGui.GetIO().MouseDelta;
        }

        if (ImGui.IsItemHovered())
        {
            ImGui.SetMouseCursor(ImGuiMouseCursor.ResizeAll);
        }
    }

    private void DrawHoverProgress(Vector2 cardPos, Vector2 cardSize, MediaSnapshot state, float scale, bool interactive, float deltaTime)
    {
        var draw = ImGui.GetWindowDrawList();
        var left = cardPos.X + 14f * scale;
        var right = cardPos.X + cardSize.X - 14f * scale;
        var shownPosition = seekDragging ? TimeSpan.FromSeconds(seekPreviewSeconds) : GetSmoothPosition(state);
        var leftText = FormatSecondsCached(shownPosition, ref cachedPosSeconds, ref cachedPosText);
        var rightText = FormatSecondsCached(state.Duration, ref cachedDurSeconds, ref cachedDurText);
        var timeCenterY = 0f;

        using (PushFont(smallFont))
        {
            var fSize = ImGui.GetFontSize();
            var timeY = cardPos.Y + cardSize.Y - 26f * scale;
            timeCenterY = timeY + fSize * 0.5f;
            draw.AddText(ImGui.GetFont(), fSize, new Vector2(left, timeY), ImGui.GetColorU32(MutedColor), leftText);
            draw.AddText(ImGui.GetFont(), fSize, new Vector2(right - ImGui.CalcTextSize(rightText).X, timeY), ImGui.GetColorU32(MutedColor), rightText);
        }

        var barLeft = left + 39f * scale;
        var barRight = right - 39f * scale;
        var seekHeight = 18f * scale;
        DrawSeek(state, new Vector2(barLeft, timeCenterY - seekHeight * 0.5f), new Vector2(MathF.Max(10f, barRight - barLeft), seekHeight), scale, interactive, shownPosition, deltaTime);
    }

    private void DrawSeek(MediaSnapshot state, Vector2 position, Vector2 size, float scale, bool interactive, TimeSpan smoothPosition, float deltaTime)
    {
        var duration = (float)Math.Max(0.0, state.Duration.TotalSeconds);
        var preview = seekDragging ? seekPreviewSeconds : (float)smoothPosition.TotalSeconds;
        var progress = duration > 0f ? Math.Clamp(preview / duration, 0f, 1f) : 0f;

        var hovered = false;
        var active = false;
        if (interactive)
        {
            ImGui.SetCursorScreenPos(position);
            using (ImRaii.Disabled(!state.CanSeek))
            {
                ImGui.InvisibleButton("##ModernSeek", size);
            }

            hovered = ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled);
            active = ImGui.IsItemActive();
        }

        if (!state.CanSeek)
        {
            seekDragging = false;
            if (hovered && state.HasSession && state.Duration > TimeSpan.Zero)
            {
                ImGui.SetTooltip("当前播放器不可用");
            }
        }

        if (state.CanSeek && interactive && active)
        {
            seekDragging = true;
            progress = Math.Clamp((ImGui.GetIO().MousePos.X - position.X) / MathF.Max(1f, size.X), 0f, 1f);
            seekPreviewSeconds = progress * duration;
        }

        if (seekDragging && ImGui.IsMouseReleased(ImGuiMouseButton.Left))
        {
            seekDragging = false;
            _ = plugin.SeekToAsync(TimeSpan.FromSeconds(seekPreviewSeconds));
        }

        seekHoverAnim = ExpApproach(seekHoverAnim, (state.CanSeek && (hovered || seekDragging)) ? 1f : 0f, 18f, deltaTime);

        var draw = ImGui.GetWindowDrawList();
        var centerY = position.Y + size.Y * 0.5f;
        var thickness = (3.6f + 1.4f * seekHoverAnim) * scale;
        var trackMin = new Vector2(position.X, centerY - thickness * 0.5f);
        var trackMax = new Vector2(position.X + size.X, centerY + thickness * 0.5f);
        var trackBg = IsDark
            ? new Vector4(1f, 1f, 1f, 0.14f + 0.05f * seekHoverAnim)
            : new Vector4(0.12f, 0.16f, 0.22f, 0.13f + 0.04f * seekHoverAnim);
        draw.AddRectFilled(trackMin, trackMax, ImGui.GetColorU32(trackBg), thickness);

        if (progress > 0f)
        {
            var baseFill = IsDark
                ? new Vector4(0.88f, 0.92f, 0.96f, state.CanSeek ? 0.85f : 0.40f)
                : new Vector4(0.15f, 0.18f, 0.22f, state.CanSeek ? 0.84f : 0.35f);
            var fillColor = state.CanSeek
                ? Vector4.Lerp(baseFill, new Vector4(ModernAccent.X, ModernAccent.Y, ModernAccent.Z, 0.96f), seekHoverAnim * 0.80f)
                : baseFill;
            draw.AddRectFilled(trackMin, new Vector2(position.X + size.X * progress, trackMax.Y), ImGui.GetColorU32(fillColor), thickness);
        }

        if (seekHoverAnim > 0.02f)
        {
            var handle = new Vector2(position.X + size.X * progress, centerY);
            var radius = (5.4f + (seekDragging ? 0.8f : 0f)) * scale * seekHoverAnim;
            draw.AddCircleFilled(handle, radius + 2.4f * scale, ImGui.GetColorU32(new Vector4(ModernAccent.X, ModernAccent.Y, ModernAccent.Z, 0.22f * seekHoverAnim)), 28);
            draw.AddCircleFilled(handle, radius, ImGui.GetColorU32(Vector4.One), 28);
            draw.AddCircle(handle, radius, ImGui.GetColorU32(IsDark ? ModernAccent : LightInk), 28, 1.8f * scale);
        }
    }

    private void DrawVolume(Vector2 position, float width, float centerY, MediaSnapshot state, float scale, bool interactive, float deltaTime)
    {
        var draw = ImGui.GetWindowDrawList();
        var iconX = position.X;
        var muted = state.HasSession && state.IsMuted;
        var displayPercent = modernVolumeDragging ? modernVolumePreview : state.HasVolume ? state.VolumePercent : 0f;
        var ratio = Math.Clamp(displayPercent / 100f, 0f, 1f);
        var ink = InkColor;

        var iconColor = state.HasSession
            ? muted ? MutedColor : ink
            : new Vector4(ink.X, ink.Y, ink.Z, 0.32f);
        DrawSpeaker(draw, new Vector2(iconX + 10f * scale, centerY), scale, iconColor, muted, ratio);

        var muteClicked = false;
        var muteHovered = false;
        if (interactive)
        {
            ImGui.SetCursorScreenPos(new Vector2(iconX + 1f * scale, centerY - 12f * scale));
            using (ImRaii.Disabled(!state.HasSession))
            {
                muteClicked = ImGui.InvisibleButton("##ModernMute", new Vector2(18f * scale, 24f * scale));
            }

            muteHovered = ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled);
        }

        if (muteClicked)
        {
            _ = plugin.SetMutedAsync(!state.IsMuted);
        }

        if (muteHovered)
        {
            ImGui.SetTooltip(state.HasSession ? (state.IsMuted ? "取消静音" : "静音") : "当前没有可静音的播放器会话");
        }

        var barLeft = iconX + 23f * scale;
        var barRight = position.X + width;
        var barWidth = MathF.Max(8f, barRight - barLeft);
        var active = false;
        var hovered = false;
        if (interactive)
        {
            ImGui.SetCursorScreenPos(new Vector2(barLeft - 3f * scale, centerY - 13f * scale));
            using (ImRaii.Disabled(!state.HasSession))
            {
                ImGui.InvisibleButton("##ModernVolume", new Vector2(barWidth + 6f * scale, 26f * scale));
            }

            active = ImGui.IsItemActive();
            hovered = ImGui.IsItemHovered();
        }

        if (state.HasSession && interactive && active)
        {
            modernVolumeDragging = true;
            modernVolumePreview = Math.Clamp((ImGui.GetIO().MousePos.X - barLeft) / barWidth, 0f, 1f) * 100f;
            displayPercent = modernVolumePreview;
            ratio = Math.Clamp(displayPercent / 100f, 0f, 1f);
        }

        volumeHoverAnim = ExpApproach(volumeHoverAnim, (state.HasSession && (hovered || modernVolumeDragging)) ? 1f : 0f, 18f, deltaTime);

        var trackHeight = (3.6f + 1.2f * volumeHoverAnim) * scale;
        var trackMin = new Vector2(barLeft, centerY - trackHeight * 0.5f);
        var trackMax = new Vector2(barRight, centerY + trackHeight * 0.5f);
        var trackBg = IsDark
            ? new Vector4(1f, 1f, 1f, 0.14f + 0.05f * volumeHoverAnim)
            : new Vector4(0.12f, 0.16f, 0.22f, 0.13f + 0.04f * volumeHoverAnim);
        draw.AddRectFilled(trackMin, trackMax, ImGui.GetColorU32(trackBg), trackHeight);

        if (ratio > 0f)
        {
            draw.AddRectFilled(
                trackMin,
                new Vector2(barLeft + barWidth * ratio, trackMax.Y),
                ImGui.GetColorU32(new Vector4(ModernAccent.X, ModernAccent.Y, ModernAccent.Z, state.HasSession && !muted ? 0.95f : 0.35f)),
                trackHeight);
        }

        if (volumeHoverAnim > 0.02f)
        {
            var handle = new Vector2(barLeft + barWidth * ratio, centerY);
            var radius = (4.8f + (modernVolumeDragging ? 0.7f : 0f)) * scale * volumeHoverAnim;
            draw.AddCircleFilled(handle, radius + 2.0f * scale, ImGui.GetColorU32(new Vector4(ModernAccent.X, ModernAccent.Y, ModernAccent.Z, 0.20f * volumeHoverAnim)), 28);
            draw.AddCircleFilled(handle, radius, ImGui.GetColorU32(Vector4.One), 28);
            draw.AddCircle(handle, radius, ImGui.GetColorU32(ModernAccent), 28, 1.8f * scale);
        }

        if (modernVolumeDragging && ImGui.IsMouseReleased(ImGuiMouseButton.Left))
        {
            modernVolumeDragging = false;
            _ = plugin.SetVolumeAsync(modernVolumePreview);
        }

        if (hovered)
        {
            ImGui.SetTooltip(state.HasSession
                ? (state.IsMuted ? $"音量：{displayPercent:F0}%（已静音）" : $"音量：{displayPercent:F0}%")
                : "当前没有可调节音量的播放器会话");
        }
    }

    private bool DrawIconButton(
        string buttonId,
        ModernIcon icon,
        Vector2 position,
        float size,
        float scale,
        bool enabled,
        string tooltip,
        bool primary = false,
        bool interactive = true,
        float deltaTime = 0.016f,
        bool toggled = false,
        string? disabledTooltip = null,
        float extraScale = 1f,
        bool morphPlayPause = false)
    {
        var clicked = false;
        var hovered = false;
        var active = false;
        if (interactive)
        {
            ImGui.SetCursorScreenPos(position);
            using (ImRaii.Disabled(!enabled))
            {
                clicked = ImGui.InvisibleButton(buttonId, new Vector2(size, size));
            }

            hovered = ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled);
            active = ImGui.IsItemActive();
        }

        if (!buttonVisuals.TryGetValue(buttonId, out var visual))
        {
            visual = buttonVisuals[buttonId] = new ButtonVisualState();
        }

        visual.Hover = ExpApproach(visual.Hover, (enabled && hovered) ? 1f : 0f, 18f, deltaTime);
        visual.Press = ExpApproach(visual.Press, (enabled && active) ? 1f : 0f, 28f, deltaTime);
        if (enabled && clicked)
        {
            visual.Pulse = 1f;
        }

        if (visual.Pulse > 0f)
        {
            visual.Pulse = MathF.Max(0f, visual.Pulse - deltaTime * 3.0f);
        }

        var draw = ImGui.GetWindowDrawList();
        var center = new Vector2(MathF.Round(position.X + size * 0.5f), MathF.Round(position.Y + size * 0.5f));
        var alpha = enabled ? 1f : 0.30f;
        var scaleFactor = (1f + visual.Hover * (primary ? 0.065f : 0.08f) - visual.Press * 0.09f) * extraScale;
        var animatedSize = size * scaleFactor;
        var ink = InkColor;

        if (primary)
        {
            var radius = animatedSize * 0.5f;
            var bright = visual.Hover * 0.04f - visual.Press * 0.04f;
            var circleColor = new Vector4(
                Math.Clamp(ModernAccent.X + bright, 0f, 1f),
                Math.Clamp(ModernAccent.Y + bright, 0f, 1f),
                Math.Clamp(ModernAccent.Z + bright, 0f, 1f),
                enabled ? (0.90f + visual.Hover * 0.07f + visual.Press * 0.03f) : 0.30f);

            if (enabled)
            {
                var breath = eqActivityAnim > 0.02f ? (0.5f + 0.5f * MathF.Sin((float)ImGui.GetTime() * 2.8f)) * eqActivityAnim : 0f;
                draw.AddCircleFilled(center, radius + (2.0f + visual.Hover * 2.4f + breath * 1.8f) * scale, ImGui.GetColorU32(new Vector4(ModernAccent.X, ModernAccent.Y, ModernAccent.Z, (IsDark ? 0.10f : 0.07f) + visual.Hover * 0.11f + breath * 0.06f)), 48);
                draw.AddCircleFilled(center + new Vector2(0f, (2.2f - visual.Press * 1.2f) * scale), radius + 0.8f * scale, ImGui.GetColorU32(new Vector4(0.04f, 0.34f, 0.19f, 0.16f + visual.Hover * 0.08f)), 48);
            }

            if (visual.Pulse > 0.01f && enabled)
            {
                var rippleProgress = EaseOutCubic(1f - visual.Pulse);
                draw.AddCircle(center, radius * (1.0f + rippleProgress * 0.48f), ImGui.GetColorU32(new Vector4(ModernAccent.X, ModernAccent.Y, ModernAccent.Z, visual.Pulse * 0.42f)), 48, (1.8f - rippleProgress * 0.6f) * scale);
            }

            draw.AddCircleFilled(center, radius, ImGui.GetColorU32(circleColor), 48);
            if (morphPlayPause)
            {
                DrawMorphingPlayPause(draw, center, animatedSize, alpha, playPauseMorph);
            }
            else
            {
                DrawIcon(draw, icon, center, animatedSize, new Vector4(1f, 1f, 1f, alpha));
            }
        }
        else
        {
            var pillRadius = size * (0.52f + visual.Hover * 0.06f - visual.Press * 0.04f) * extraScale;
            if (enabled && toggled)
            {
                var toggleBg = IsDark ? ModernAccent : new Vector4(LightInk.X, LightInk.Y, LightInk.Z, 0.90f + visual.Hover * 0.08f);
                draw.AddCircleFilled(center, pillRadius, ImGui.GetColorU32(toggleBg), 36);
            }
            else if (enabled && visual.Hover > 0.01f)
            {
                var hoverBg = IsDark
                    ? new Vector4(1f, 1f, 1f, visual.Hover * 0.12f + visual.Press * 0.08f)
                    : new Vector4(0.12f, 0.16f, 0.22f, visual.Hover * 0.08f + visual.Press * 0.06f);
                draw.AddCircleFilled(center, pillRadius, ImGui.GetColorU32(hoverBg), 36);
            }

            if (visual.Pulse > 0.01f && enabled)
            {
                var rippleProgress = EaseOutCubic(1f - visual.Pulse);
                draw.AddCircle(center, size * (0.38f + rippleProgress * 0.30f), ImGui.GetColorU32(new Vector4(ink.X, ink.Y, ink.Z, visual.Pulse * 0.24f)), 36, 1.35f * scale);
            }

            var iconColor = toggled
                ? new Vector4(1f, 1f, 1f, enabled ? 0.96f : 0.45f)
                : new Vector4(ink.X, ink.Y, ink.Z, alpha);
            DrawIcon(draw, icon, center, animatedSize, iconColor);
        }

        if (hovered && (!string.IsNullOrEmpty(tooltip) || !string.IsNullOrEmpty(disabledTooltip)))
        {
            var tip = enabled
                ? tooltip
                : !string.IsNullOrEmpty(disabledTooltip)
                    ? disabledTooltip
                    : tooltip + "（当前不可用）";
            if (!string.IsNullOrEmpty(tip))
            {
                ImGui.SetTooltip(tip);
            }
        }

        return enabled && clicked;
    }

    private static void DrawMorphingPlayPause(ImDrawListPtr draw, Vector2 center, float buttonSize, float alpha, float morph)
    {
        var t = SmoothStep(morph);
        var playAlpha = (1f - t) * alpha;
        var pauseAlpha = t * alpha;

        if (playAlpha > 0.01f)
        {
            var playScale = 1f - 0.34f * t;
            var angle = t * 0.42f;
            var unit = (buttonSize * playScale) / 24f;
            var cos = MathF.Cos(angle);
            var sin = MathF.Sin(angle);
            Vector2 Rot(float x, float y) => center + new Vector2(x * cos - y * sin, x * sin + y * cos) * unit;
            FillRoundedTriangleAA(draw, ImGui.GetColorU32(new Vector4(1f, 1f, 1f, playAlpha)), Rot(-3.9f, -7.8f), Rot(-3.9f, 7.8f), Rot(8.9f, 0f), 1.6f * unit);
        }

        if (pauseAlpha > 0.01f)
        {
            var pauseScale = 0.66f + 0.34f * t;
            var barSpread = 1f + (1f - t) * 0.25f;
            var unit = (buttonSize * pauseScale) / 24f;
            var col = ImGui.GetColorU32(new Vector4(1f, 1f, 1f, pauseAlpha));
            draw.AddRectFilled(center + new Vector2(-6.2f * barSpread * unit, -7.8f * unit), center + new Vector2(-1.8f * barSpread * unit, 7.8f * unit), col, 1.9f * unit);
            draw.AddRectFilled(center + new Vector2(1.8f * barSpread * unit, -7.8f * unit), center + new Vector2(6.2f * barSpread * unit, 7.8f * unit), col, 1.9f * unit);
        }
    }

    private void DrawMarqueeText(ImDrawListPtr draw, string text, Vector2 pos, Vector2 laneSize, float fontSize, uint color, bool bold, float elapsed)
    {
        if (laneSize.X <= 1f || string.IsNullOrEmpty(text))
        {
            return;
        }

        var boldOffset = bold ? 1f : 0f;
        var textWidth = ImGui.CalcTextSize(text).X * (fontSize / Math.Max(1f, ImGui.GetFontSize())) + boldOffset;
        var overflowing = textWidth > laneSize.X;
        var gap = Math.Max(0f, plugin.Config.MarqueeGap);
        var offset = 0f;
        if (overflowing && elapsed > 1.25f)
        {
            offset = (elapsed - 1.25f) * plugin.Config.MarqueeSpeed % Math.Max(1f, textWidth + gap);
        }

        draw.PushClipRect(pos, pos + laneSize, true);
        var origin = new Vector2(pos.X - offset, pos.Y);
        draw.AddText(ImGui.GetFont(), fontSize, origin, color, text);
        if (bold)
        {
            draw.AddText(ImGui.GetFont(), fontSize, origin + new Vector2(boldOffset, 0f), color, text);
        }

        if (overflowing)
        {
            var wrapped = new Vector2(origin.X + textWidth + gap, origin.Y);
            draw.AddText(ImGui.GetFont(), fontSize, wrapped, color, text);
            if (bold)
            {
                draw.AddText(ImGui.GetFont(), fontSize, wrapped + new Vector2(boldOffset, 0f), color, text);
            }
        }

        draw.PopClipRect();
    }

    private float UpdateMarquee(string primary, string secondary)
    {
        if (!string.Equals(primary, lastMarqueePrimary, StringComparison.Ordinal)
            || !string.Equals(secondary, lastMarqueeSecondary, StringComparison.Ordinal))
        {
            lastMarqueePrimary = primary;
            lastMarqueeSecondary = secondary;
            marqueeStartedAt = (float)ImGui.GetTime();
        }

        return MathF.Max(0f, (float)ImGui.GetTime() - marqueeStartedAt);
    }

    private static IDisposable PushFont(IFontHandle handle) =>
        handle.Available ? handle.Push() : EmptyScope.Instance;

    private static string GetPlaybackModeLabel(string mode) => mode switch
    {
        "single" => "单曲循环",
        "random" => "随机播放",
        "order" => "顺序播放",
        _ => "列表循环",
    };

    private static ModernIcon GetPlaybackModeIcon(string mode) => mode switch
    {
        "single" => ModernIcon.ModeSingle,
        "random" => ModernIcon.ModeRandom,
        "order" => ModernIcon.ModeOrder,
        _ => ModernIcon.ModeCycle,
    };

    private static (string Title, string Subtitle) GetModernCopy(MediaSnapshot state)
    {
        if (state.HasSession)
        {
            var title = string.IsNullOrWhiteSpace(state.Title) ? "未知曲目" : state.Title;
            var subtitle = string.IsNullOrWhiteSpace(state.Artist)
                ? (string.IsNullOrWhiteSpace(state.SourceDisplayName) ? "未知歌手" : state.SourceDisplayName)
                : state.Artist;
            return (title, subtitle);
        }

        if (state.Error.Contains("网易云音乐", StringComparison.Ordinal))
        {
            return ("网易云音乐未开启 SMTC", "设置 → 常规 → 系统 → 开启 SMTC");
        }

        if (state.Error.StartsWith("刷新失败", StringComparison.Ordinal))
        {
            return ("媒体控制暂时不可用", "鼠标悬停查看错误信息");
        }

        return ("未检测到媒体会话", "确认播放器已开启系统媒体控制");
    }

    // --- Anti-aliased HD vector icon primitives ---

    private static void DrawRoundCap(ImDrawListPtr draw, Vector2 point, float thickness, uint color) =>
        draw.AddCircleFilled(point, thickness * 0.5f, color, 16);

    private static void DrawSmoothLine(ImDrawListPtr draw, Vector2 p0, Vector2 p1, uint color, float thickness)
    {
        draw.AddLine(p0, p1, color, thickness);
        DrawRoundCap(draw, p0, thickness, color);
        DrawRoundCap(draw, p1, thickness, color);
    }

    private static void FillPolygonAA(ImDrawListPtr draw, uint color, ReadOnlySpan<Vector2> points)
    {
        if (points.Length < 3)
        {
            return;
        }

        draw.PathClear();
        for (var i = 0; i < points.Length; i++)
        {
            draw.PathLineTo(points[i]);
        }

        draw.PathFillConvex(color);
    }

    private static void FillRoundedTriangleAA(ImDrawListPtr draw, uint color, Vector2 p0, Vector2 p1, Vector2 p2, float cornerRadius)
    {
        if (cornerRadius <= 0.1f)
        {
            FillPolygonAA(draw, color, [p0, p1, p2]);
            return;
        }

        static (Vector2 Center, float Radius, float StartAngle, float EndAngle) ComputeCorner(Vector2 prev, Vector2 curr, Vector2 next, float radius)
        {
            var v1 = Vector2.Normalize(prev - curr);
            var v2 = Vector2.Normalize(next - curr);
            var halfAngle = MathF.Acos(Math.Clamp(Vector2.Dot(v1, v2), -0.999f, 0.999f)) * 0.5f;
            var tanHalf = MathF.Tan(halfAngle);
            var dist = radius / MathF.Max(0.15f, tanHalf);
            var maxDist = MathF.Min(Vector2.Distance(prev, curr), Vector2.Distance(next, curr)) * 0.42f;
            if (dist > maxDist)
            {
                dist = maxDist;
                radius = dist * tanHalf;
            }

            var t1 = curr + v1 * dist;
            var t2 = curr + v2 * dist;
            var c = curr + Vector2.Normalize(v1 + v2) * (radius / MathF.Max(0.15f, MathF.Sin(halfAngle)));
            var a1 = MathF.Atan2(t1.Y - c.Y, t1.X - c.X);
            var a2 = MathF.Atan2(t2.Y - c.Y, t2.X - c.X);
            var diff = a2 - a1;
            while (diff > MathF.PI) diff -= MathF.Tau;
            while (diff < -MathF.PI) diff += MathF.Tau;
            return (c, radius, a1, a1 + diff);
        }

        var c0 = ComputeCorner(p2, p0, p1, cornerRadius);
        var c1 = ComputeCorner(p0, p1, p2, cornerRadius);
        var c2 = ComputeCorner(p1, p2, p0, cornerRadius);

        draw.PathClear();
        draw.PathArcTo(c0.Center, c0.Radius, c0.StartAngle, c0.EndAngle, 8);
        draw.PathArcTo(c1.Center, c1.Radius, c1.StartAngle, c1.EndAngle, 8);
        draw.PathArcTo(c2.Center, c2.Radius, c2.StartAngle, c2.EndAngle, 8);
        draw.PathFillConvex(color);
    }

    private static void DrawArrowHead(ImDrawListPtr draw, uint colorValue, Vector2 tip, Vector2 direction, float unit, float length, float halfWidth)
    {
        var normalized = Vector2.Normalize(direction);
        var normal = new Vector2(-normalized.Y, normalized.X);
        var basePoint = tip - normalized * length * unit;
        FillRoundedTriangleAA(draw, colorValue, tip, basePoint + normal * halfWidth * unit, basePoint - normal * halfWidth * unit, 0.55f * unit);
    }

    private static void DrawModeLoop(ImDrawListPtr draw, Vector2 center, float unit, uint colorValue, bool single)
    {
        const int segments = 40;
        var stroke = MathF.Max(1.6f, 1.85f * unit);
        draw.PathClear();
        Vector2 firstPt = default;
        for (var i = 0; i <= segments; i++)
        {
            var radians = (6f + 252f * i / segments) * (MathF.PI / 180f);
            var point = center + new Vector2(MathF.Cos(radians) * 7.6f * unit, (0.2f + MathF.Sin(radians) * 7.0f) * unit);
            if (i == 0) firstPt = point;
            draw.PathLineTo(point);
        }

        draw.PathLineTo(center + new Vector2(5.2f * unit, -5.7f * unit));
        draw.PathStroke(colorValue, ImDrawFlags.None, stroke);
        DrawRoundCap(draw, firstPt, stroke, colorValue);
        DrawArrowHead(draw, colorValue, center + new Vector2(9.2f * unit, -5.0f * unit), new Vector2(1f, 0.18f), unit, 4.2f, 2.9f);

        if (single)
        {
            var top = center + new Vector2(0f, -2.7f * unit);
            var bottom = center + new Vector2(0f, 3.2f * unit);
            var serif = center + new Vector2(-1.8f * unit, -1.0f * unit);
            draw.PathClear();
            draw.PathLineTo(serif);
            draw.PathLineTo(top);
            draw.PathLineTo(bottom);
            draw.PathStroke(colorValue, ImDrawFlags.None, stroke);
            DrawRoundCap(draw, serif, stroke, colorValue);
            DrawRoundCap(draw, bottom, stroke, colorValue);
        }
    }

    private static void DrawCubic(ImDrawListPtr draw, Vector2 center, float unit, uint colorValue, Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float thickness)
    {
        var stroke = MathF.Max(1.6f, thickness * unit);
        var a0 = center + p0 * unit;
        draw.PathClear();
        draw.PathLineTo(a0);
        draw.PathBezierCubicCurveTo(center + p1 * unit, center + p2 * unit, center + p3 * unit, 24);
        draw.PathStroke(colorValue, ImDrawFlags.None, stroke);
        DrawRoundCap(draw, a0, stroke, colorValue);
    }

    private static void DrawIcon(ImDrawListPtr draw, ModernIcon icon, Vector2 center, float buttonSize, Vector4 color)
    {
        var colorValue = ImGui.GetColorU32(color);
        var unit = buttonSize / 24f;
        switch (icon)
        {
            case ModernIcon.Previous:
                FillRoundedTriangleAA(draw, colorValue, center + new Vector2(-4.8f * unit, 0f), center + new Vector2(8.6f * unit, -7.8f * unit), center + new Vector2(8.6f * unit, 7.8f * unit), 1.35f * unit);
                draw.AddRectFilled(center + new Vector2(-9.8f * unit, -7.4f * unit), center + new Vector2(-7.0f * unit, 7.4f * unit), colorValue, 1.4f * unit);
                break;

            case ModernIcon.Next:
                FillRoundedTriangleAA(draw, colorValue, center + new Vector2(-8.6f * unit, -7.8f * unit), center + new Vector2(-8.6f * unit, 7.8f * unit), center + new Vector2(4.8f * unit, 0f), 1.35f * unit);
                draw.AddRectFilled(center + new Vector2(7.0f * unit, -7.4f * unit), center + new Vector2(9.8f * unit, 7.4f * unit), colorValue, 1.4f * unit);
                break;

            case ModernIcon.Play:
                FillRoundedTriangleAA(draw, colorValue, center + new Vector2(-3.9f * unit, -7.8f * unit), center + new Vector2(-3.9f * unit, 7.8f * unit), center + new Vector2(8.9f * unit, 0f), 1.6f * unit);
                break;

            case ModernIcon.Pause:
                draw.AddRectFilled(center + new Vector2(-6.2f * unit, -7.8f * unit), center + new Vector2(-1.8f * unit, 7.8f * unit), colorValue, 1.9f * unit);
                draw.AddRectFilled(center + new Vector2(1.8f * unit, -7.8f * unit), center + new Vector2(6.2f * unit, 7.8f * unit), colorValue, 1.9f * unit);
                break;

            case ModernIcon.Back:
            {
                var stroke = MathF.Max(1.7f, 2.15f * unit);
                var tip = center + new Vector2(-5.8f * unit, 0f);
                var upper = center + new Vector2(-1.2f * unit, -4.6f * unit);
                var lower = center + new Vector2(-1.2f * unit, 4.6f * unit);
                DrawSmoothLine(draw, center + new Vector2(6.0f * unit, 0f), tip, colorValue, stroke);
                draw.PathClear();
                draw.PathLineTo(upper);
                draw.PathLineTo(tip);
                draw.PathLineTo(lower);
                draw.PathStroke(colorValue, ImDrawFlags.None, stroke);
                DrawRoundCap(draw, upper, stroke, colorValue);
                DrawRoundCap(draw, lower, stroke, colorValue);
                break;
            }

            case ModernIcon.List:
                FillRoundedTriangleAA(draw, colorValue, center + new Vector2(-9.0f * unit, -9.0f * unit), center + new Vector2(-3.8f * unit, -6.0f * unit), center + new Vector2(-9.0f * unit, -3.0f * unit), 0.75f * unit);
                draw.AddRectFilled(center + new Vector2(-2.6f * unit, -7.3f * unit), center + new Vector2(8.8f * unit, -4.8f * unit), colorValue, 1.25f * unit);
                draw.AddRectFilled(center + new Vector2(-9.0f * unit, -1.25f * unit), center + new Vector2(8.8f * unit, 1.25f * unit), colorValue, 1.25f * unit);
                draw.AddRectFilled(center + new Vector2(-9.0f * unit, 4.8f * unit), center + new Vector2(8.8f * unit, 7.3f * unit), colorValue, 1.25f * unit);
                break;

            case ModernIcon.ModeCycle:
                DrawModeLoop(draw, center, unit, colorValue, false);
                break;

            case ModernIcon.ModeSingle:
                DrawModeLoop(draw, center, unit, colorValue, true);
                break;

            case ModernIcon.ModeRandom:
                DrawCubic(draw, center, unit, colorValue, new(-8.4f, -4.2f), new(-4.4f, -4.2f), new(-0.8f, 3.8f), new(5.6f, 4.3f), 1.85f);
                DrawCubic(draw, center, unit, colorValue, new(-8.4f, 4.2f), new(-4.4f, 4.2f), new(-0.8f, -3.8f), new(5.6f, -4.3f), 1.85f);
                DrawArrowHead(draw, colorValue, center + new Vector2(9.1f * unit, 4.7f * unit), new(1f, 0.20f), unit, 3.7f, 2.8f);
                DrawArrowHead(draw, colorValue, center + new Vector2(9.1f * unit, -4.7f * unit), new(1f, -0.20f), unit, 3.7f, 2.8f);
                break;

            case ModernIcon.ModeOrder:
            {
                var stroke = MathF.Max(1.6f, 1.85f * unit);
                DrawSmoothLine(draw, center + new Vector2(-8.8f * unit, -3.8f * unit), center + new Vector2(4.8f * unit, -3.8f * unit), colorValue, stroke);
                DrawArrowHead(draw, colorValue, center + new Vector2(9.0f * unit, -3.8f * unit), new(1f, 0f), unit, 3.8f, 2.7f);
                DrawSmoothLine(draw, center + new Vector2(-8.8f * unit, 3.8f * unit), center + new Vector2(4.8f * unit, 3.8f * unit), colorValue, stroke);
                DrawArrowHead(draw, colorValue, center + new Vector2(9.0f * unit, 3.8f * unit), new(1f, 0f), unit, 3.8f, 2.7f);
                break;
            }

            case ModernIcon.Lock:
            {
                var stroke = MathF.Max(1.65f, 1.95f * unit);
                var sc = center + new Vector2(0f, -3.4f * unit);
                var sr = 3.5f * unit;
                draw.PathClear();
                draw.PathLineTo(new Vector2(sc.X - sr, center.Y - 0.5f * unit));
                draw.PathArcTo(sc, sr, MathF.PI, MathF.Tau, 20);
                draw.PathLineTo(new Vector2(sc.X + sr, center.Y - 0.5f * unit));
                draw.PathStroke(colorValue, ImDrawFlags.None, stroke);
                draw.AddRectFilled(center + new Vector2(-5.4f * unit, -0.7f * unit), center + new Vector2(5.4f * unit, 6.8f * unit), colorValue, 2.0f * unit);
                break;
            }

            case ModernIcon.Unlock:
            {
                var stroke = MathF.Max(1.65f, 1.95f * unit);
                var sc = center + new Vector2(0f, -4.0f * unit);
                var sr = 3.5f * unit;
                draw.PathClear();
                draw.PathLineTo(new Vector2(sc.X - sr, center.Y - 0.5f * unit));
                draw.PathArcTo(sc, sr, MathF.PI, MathF.Tau - 0.35f, 18);
                draw.PathStroke(colorValue, ImDrawFlags.None, stroke);
                DrawRoundCap(draw, sc + new Vector2(MathF.Cos(-0.35f) * sr, MathF.Sin(-0.35f) * sr), stroke, colorValue);
                draw.AddRectFilled(center + new Vector2(-5.4f * unit, -0.7f * unit), center + new Vector2(5.4f * unit, 6.8f * unit), colorValue, 2.0f * unit);
                break;
            }

            case ModernIcon.Close:
            {
                var stroke = MathF.Max(1.6f, 1.85f * unit);
                var d = 4.6f * unit;
                DrawSmoothLine(draw, center + new Vector2(-d, -d), center + new Vector2(d, d), colorValue, stroke);
                DrawSmoothLine(draw, center + new Vector2(d, -d), center + new Vector2(-d, d), colorValue, stroke);
                break;
            }
        }
    }

    private static void DrawSpeaker(ImDrawListPtr draw, Vector2 center, float scale, Vector4 color, bool muted, float volumeRatio)
    {
        var colorValue = ImGui.GetColorU32(color);
        var c = new Vector2(MathF.Round(center.X), MathF.Round(center.Y));
        draw.AddRectFilled(c + new Vector2(-7.2f * scale, -2.6f * scale), c + new Vector2(-3.2f * scale, 2.6f * scale), colorValue, 1.2f * scale);
        FillPolygonAA(draw, colorValue,
        [
            c + new Vector2(-3.6f * scale, -2.7f * scale),
            c + new Vector2(1.4f * scale, -6.2f * scale),
            c + new Vector2(1.4f * scale, 6.2f * scale),
            c + new Vector2(-3.6f * scale, 2.7f * scale),
        ]);

        if (muted)
        {
            var stroke = MathF.Max(1.5f, 1.7f * scale);
            DrawSmoothLine(draw, c + new Vector2(3.6f * scale, -2.8f * scale), c + new Vector2(8.4f * scale, 2.8f * scale), colorValue, stroke);
            DrawSmoothLine(draw, c + new Vector2(8.4f * scale, -2.8f * scale), c + new Vector2(3.6f * scale, 2.8f * scale), colorValue, stroke);
        }
        else if (volumeRatio > 0.01f)
        {
            var stroke = MathF.Max(1.35f, 1.45f * scale);
            var waveOrigin = c + new Vector2(1.2f * scale, 0f);
            var r1 = 3.6f * scale;
            draw.PathClear();
            draw.PathArcTo(waveOrigin, r1, -0.72f, 0.72f, 14);
            draw.PathStroke(colorValue, ImDrawFlags.None, stroke);
            DrawRoundCap(draw, waveOrigin + new Vector2(MathF.Cos(-0.72f) * r1, MathF.Sin(-0.72f) * r1), stroke, colorValue);
            DrawRoundCap(draw, waveOrigin + new Vector2(MathF.Cos(0.72f) * r1, MathF.Sin(0.72f) * r1), stroke, colorValue);

            if (volumeRatio >= 0.45f)
            {
                var r2 = 6.3f * scale;
                var outerColor = ImGui.GetColorU32(new Vector4(color.X, color.Y, color.Z, color.W * 0.78f));
                draw.PathClear();
                draw.PathArcTo(waveOrigin, r2, -0.82f, 0.82f, 18);
                draw.PathStroke(outerColor, ImDrawFlags.None, stroke);
                DrawRoundCap(draw, waveOrigin + new Vector2(MathF.Cos(-0.82f) * r2, MathF.Sin(-0.82f) * r2), stroke, outerColor);
                DrawRoundCap(draw, waveOrigin + new Vector2(MathF.Cos(0.82f) * r2, MathF.Sin(0.82f) * r2), stroke, outerColor);
            }
        }
    }

    private sealed class ButtonVisualState
    {
        public float Hover;
        public float Press;
        public float Pulse;
    }

    private sealed class EmptyScope : IDisposable
    {
        public static readonly EmptyScope Instance = new();
        public void Dispose() { }
    }

    private enum ModernIcon
    {
        Previous,
        Play,
        Pause,
        Next,
        Back,
        List,
        ModeCycle,
        ModeSingle,
        ModeRandom,
        ModeOrder,
        Lock,
        Unlock,
        Close,
    }
}
