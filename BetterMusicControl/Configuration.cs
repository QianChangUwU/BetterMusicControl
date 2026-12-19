using BetterMusicControl.Core;
using Dalamud.Configuration;

namespace BetterMusicControl;

public enum OverlayThemeStyle
{
    Light = 0,
    Dark = 1,
}

[Serializable]
public sealed class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 1;

    public string PreferredPlayer { get; set; } = PlayerOptions.Auto;
    public bool OverlayEnabled { get; set; } = true;
    public bool OverlayLocked { get; set; }
    public OverlayThemeStyle ThemeStyle { get; set; } = OverlayThemeStyle.Light;

    public int WindowWidth { get; set; } = 460;
    public int WindowHeight { get; set; } = 128;
    public int RefreshIntervalMs { get; set; } = 500;

    public float MarqueeSpeed { get; set; } = 32f;
    public float MarqueeGap { get; set; } = 42f;

    // FF14-native automatic visibility conditions
    public bool HideInCutscene { get; set; } = true;
    public bool HideInGpose { get; set; } = true;
    public bool HideWhenGameUiHidden { get; set; } = true;
    public bool HideInCombat { get; set; }

    public void Normalize()
    {
        PreferredPlayer = PlayerOptions.Normalize(PreferredPlayer);
        if (!Enum.IsDefined(ThemeStyle))
        {
            ThemeStyle = OverlayThemeStyle.Light;
        }

        WindowWidth = Math.Clamp(WindowWidth, 400, 900);
        WindowHeight = Math.Clamp(WindowHeight, 110, 220);
        RefreshIntervalMs = Math.Clamp(RefreshIntervalMs, 250, 10_000);
        MarqueeSpeed = float.IsFinite(MarqueeSpeed) ? Math.Clamp(MarqueeSpeed, 10f, 100f) : 32f;
        MarqueeGap = float.IsFinite(MarqueeGap) ? Math.Clamp(MarqueeGap, 12f, 100f) : 42f;
    }
}
