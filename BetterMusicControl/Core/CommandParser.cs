using System.Globalization;

namespace BetterMusicControl.Core;

public enum MediaUiCommandKind
{
    ToggleOverlay,
    PlayPause,
    Play,
    Pause,
    Next,
    Previous,
    Seek,
    Hide,
    Lock,
    Config,
    Help,
    Invalid,
}

public sealed record ParsedUiCommand(MediaUiCommandKind Kind, TimeSpan SeekPosition = default, string? Error = null)
{
    public bool IsValid => Kind != MediaUiCommandKind.Invalid;
}

public static class CommandParser
{
    public const string Usage = "/music [playpause|play|pause|next|prev|seek <秒>|hide|lock|config]";

    public static ParsedUiCommand Parse(string? args)
    {
        var tokens = (args ?? string.Empty).Split(
            [' ', '\t', '\r', '\n'],
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (tokens.Length == 0)
        {
            return new ParsedUiCommand(MediaUiCommandKind.ToggleOverlay);
        }

        switch (tokens[0].ToLowerInvariant())
        {
            case "playpause":
            case "toggle":
                return tokens.Length == 1
                    ? new ParsedUiCommand(MediaUiCommandKind.PlayPause)
                    : Invalid("playpause 不接受额外参数");

            case "play":
                return tokens.Length == 1
                    ? new ParsedUiCommand(MediaUiCommandKind.Play)
                    : Invalid("play 不接受额外参数");

            case "pause":
                return tokens.Length == 1
                    ? new ParsedUiCommand(MediaUiCommandKind.Pause)
                    : Invalid("pause 不接受额外参数");

            case "next":
                return tokens.Length == 1
                    ? new ParsedUiCommand(MediaUiCommandKind.Next)
                    : Invalid("next 不接受额外参数");

            case "prev":
            case "previous":
                return tokens.Length == 1
                    ? new ParsedUiCommand(MediaUiCommandKind.Previous)
                    : Invalid("prev 不接受额外参数");

            case "hide":
                return tokens.Length == 1
                    ? new ParsedUiCommand(MediaUiCommandKind.Hide)
                    : Invalid("hide 不接受额外参数");

            case "lock":
                return tokens.Length == 1
                    ? new ParsedUiCommand(MediaUiCommandKind.Lock)
                    : Invalid("lock 不接受额外参数");

            case "config":
            case "settings":
                return tokens.Length == 1
                    ? new ParsedUiCommand(MediaUiCommandKind.Config)
                    : Invalid("config 不接受额外参数");

            case "help":
                return tokens.Length == 1
                    ? new ParsedUiCommand(MediaUiCommandKind.Help)
                    : Invalid("help 不接受额外参数");

            case "seek":
                return ParseSeek(tokens);

            default:
                return Invalid("未知子命令");
        }
    }

    private static ParsedUiCommand ParseSeek(string[] tokens)
    {
        if (tokens.Length != 2)
        {
            return Invalid("seek 需要一个以秒为单位的数字");
        }

        if (!double.TryParse(
                tokens[1],
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out var seconds)
            || !double.IsFinite(seconds))
        {
            return Invalid("seek 时间必须是有限数字");
        }

        if (seconds < 0)
        {
            seconds = 0;
        }

        if (seconds > TimeSpan.MaxValue.TotalSeconds)
        {
            return Invalid("seek 时间超出可表示范围");
        }

        try
        {
            return new ParsedUiCommand(MediaUiCommandKind.Seek, TimeSpan.FromSeconds(seconds));
        }
        catch (OverflowException)
        {
            return Invalid("seek 时间超出可表示范围");
        }
    }

    private static ParsedUiCommand Invalid(string reason) =>
        new(MediaUiCommandKind.Invalid, default, reason);
}
