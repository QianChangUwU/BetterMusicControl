using System.Numerics;
using BetterMusicControl.Core;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;

namespace BetterMusicControl.Windows;

internal sealed class MusicConfigWindow : Window
{
    private static readonly Vector4 AccentGreen = new(0.10f, 0.78f, 0.46f, 1f);
    private readonly Plugin plugin;

    public MusicConfigWindow(Plugin plugin)
        : base("BetterMusicControl · 设置###BetterMusicControlConfig")
    {
        this.plugin = plugin;
        Size = new Vector2(460f, 440f);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(400f, 360f),
            MaximumSize = new Vector2(720f, 760f),
        };
    }

    public override void Draw()
    {
        var config = plugin.Config;

        ImGui.TextColored(AccentGreen, "BetterMusicControl");
        ImGui.TextDisabled("游戏内迷你音乐播放器与实时桌面歌词 · 悬停控制 / 移出显示歌词");
        ImGui.Separator();
        ImGui.Spacing();

        // --- 外观与窗口 ---
        ImGui.TextUnformatted("外观与悬浮窗");

        var isLight = config.ThemeStyle == OverlayThemeStyle.Light;
        if (ImGui.RadioButton("浅色磨砂###ThemeLight", isLight))
        {
            config.ThemeStyle = OverlayThemeStyle.Light;
            plugin.SaveConfig();
        }

        ImGui.SameLine();
        if (ImGui.RadioButton("暗夜黑胶###ThemeDark", !isLight))
        {
            config.ThemeStyle = OverlayThemeStyle.Dark;
            plugin.SaveConfig();
        }

        var overlayEnabled = config.OverlayEnabled;
        if (ImGui.Checkbox("显示悬浮窗###OverlayEnabled", ref overlayEnabled))
        {
            plugin.SetOverlayVisible(overlayEnabled);
        }

        ImGui.SameLine();
        var locked = config.OverlayLocked;
        if (ImGui.Checkbox("锁定位置与尺寸###OverlayLocked", ref locked))
        {
            config.OverlayLocked = locked;
            plugin.OverlayWindow.ApplyOptions();
            plugin.SaveConfig();
        }

        if (ImGui.IsItemHovered())
        {
            ImGui.SetTooltip("未锁定时，按住左侧黑胶封面可拖动悬浮窗位置；拖动右下角绿色角标可调整尺寸。");
        }

        var width = config.WindowWidth;
        if (ImGui.SliderInt("悬浮窗宽度###WindowWidth", ref width, 400, 900))
        {
            config.WindowWidth = Math.Clamp(width, 400, 900);
            plugin.OverlayWindow.RequestSizeApply();
        }

        SaveAfterEdit();

        var height = config.WindowHeight;
        if (ImGui.SliderInt("悬浮窗高度###WindowHeight", ref height, 110, 220))
        {
            config.WindowHeight = Math.Clamp(height, 110, 220);
            plugin.OverlayWindow.RequestSizeApply();
        }

        SaveAfterEdit();

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();

        // --- FF14 场景自动隐藏 ---
        ImGui.TextUnformatted("游戏场景自动隐藏");

        var hideCutscene = config.HideInCutscene;
        if (ImGui.Checkbox("过场动画时自动隐藏###HideCutscene", ref hideCutscene))
        {
            config.HideInCutscene = hideCutscene;
            plugin.ApplyUiVisibilityHooks();
            plugin.SaveConfig();
        }

        var hideGpose = config.HideInGpose;
        if (ImGui.Checkbox("GPose 拍照时自动隐藏###HideGpose", ref hideGpose))
        {
            config.HideInGpose = hideGpose;
            plugin.ApplyUiVisibilityHooks();
            plugin.SaveConfig();
        }

        var hideGameUi = config.HideWhenGameUiHidden;
        if (ImGui.Checkbox("隐藏游戏界面（ScrollLock）时自动隐藏###HideGameUi", ref hideGameUi))
        {
            config.HideWhenGameUiHidden = hideGameUi;
            plugin.ApplyUiVisibilityHooks();
            plugin.SaveConfig();
        }

        var hideCombat = config.HideInCombat;
        if (ImGui.Checkbox("进入战斗时自动隐藏###HideCombat", ref hideCombat))
        {
            config.HideInCombat = hideCombat;
            plugin.SaveConfig();
        }

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();

        // --- 播放器与轮询 ---
        ImGui.TextUnformatted("播放器与同步");

        using (var combo = ImRaii.Combo("优先播放器###PreferredPlayer", PlayerOption.GetDisplayName(config.PreferredPlayer)))
        {
            if (combo)
            {
                foreach (var option in PlayerOption.All)
                {
                    if (!ImGui.Selectable(option.DisplayName, string.Equals(config.PreferredPlayer, option.Key, StringComparison.OrdinalIgnoreCase)))
                    {
                        continue;
                    }

                    config.PreferredPlayer = option.Key;
                    plugin.SaveConfig();
                    plugin.RequestRefresh();
                }
            }
        }

        var refreshMs = config.RefreshIntervalMs;
        if (ImGui.InputInt("兜底刷新间隔（毫秒）###RefreshMs", ref refreshMs, 100, 500))
        {
            config.RefreshIntervalMs = Math.Clamp(refreshMs, 250, 10_000);
            plugin.RequestRefresh();
        }

        SaveAfterEdit();

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();

        // --- 快捷指令与实时状态 ---
        ImGui.TextDisabled("快捷指令：/music 或 /bmc（支持 playpause / next / prev / seek <秒> / lock / hide / config）");
        var state = plugin.Current;
        if (!string.IsNullOrWhiteSpace(state.Error))
        {
            ImGui.TextColored(new Vector4(1f, 0.54f, 0.46f, 1f), state.Error);
        }
        else if (state.HasSession)
        {
            var title = string.IsNullOrWhiteSpace(state.Title) ? "未知曲目" : state.Title;
            ImGui.TextColored(AccentGreen, $"已连接：{state.SourceDisplayName} · {title}");
        }
        else
        {
            ImGui.TextDisabled("等待 Windows 媒体会话（请在播放器设置中开启 SMTC）…");
        }
    }

    private void SaveAfterEdit()
    {
        if (ImGui.IsItemDeactivatedAfterEdit())
        {
            plugin.SaveConfig();
        }
    }
}
