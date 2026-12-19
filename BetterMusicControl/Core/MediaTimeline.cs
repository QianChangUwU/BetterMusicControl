namespace BetterMusicControl.Core;

public readonly record struct TimelineProjection(TimeSpan Position, TimeSpan Duration, bool HasSeekableDuration);

public static class MediaTimeline
{
    /// <summary>
    /// Converts the raw absolute timeline position to a relative position in
    /// [0, duration]. Some players report StartTime &gt; 0 (for example ads or
    /// chapters), so using Position / (EndTime - StartTime) directly is wrong.
    /// </summary>
    public static TimelineProjection Project(TimeSpan startTime, TimeSpan endTime, TimeSpan position)
    {
        if (endTime <= startTime)
        {
            return new TimelineProjection(TimeSpan.Zero, TimeSpan.Zero, false);
        }

        // Int128 avoids overflow for pathological spans such as
        // [TimeSpan.MinValue, TimeSpan.MaxValue]; real media timelines are tiny.
        var durationTicks = (Int128)endTime.Ticks - startTime.Ticks;
        var relativeTicks = (Int128)position.Ticks - startTime.Ticks;
        if (relativeTicks < 0)
        {
            relativeTicks = 0;
        }
        else if (relativeTicks > durationTicks)
        {
            relativeTicks = durationTicks;
        }

        var duration = durationTicks > long.MaxValue
            ? TimeSpan.MaxValue
            : TimeSpan.FromTicks((long)durationTicks);
        var relative = relativeTicks > long.MaxValue
            ? TimeSpan.MaxValue
            : TimeSpan.FromTicks((long)relativeTicks);

        return new TimelineProjection(relative, duration, duration > TimeSpan.Zero);
    }

    /// <summary>
    /// Converts a relative seek request (the slider's time inside the track)
    /// into the absolute ticks expected by TryChangePlaybackPositionAsync.
    /// </summary>
    public static bool TryResolveSeekPosition(
        TimeSpan startTime,
        TimeSpan endTime,
        TimeSpan requestedRelativePosition,
        out long absoluteTicks)
    {
        absoluteTicks = 0;
        if (endTime <= startTime)
        {
            return false;
        }

        TimeSpan duration;
        try
        {
            duration = endTime - startTime;
        }
        catch (OverflowException)
        {
            return false;
        }
        if (requestedRelativePosition < TimeSpan.Zero)
        {
            requestedRelativePosition = TimeSpan.Zero;
        }
        else if (requestedRelativePosition > duration)
        {
            requestedRelativePosition = duration;
        }

        try
        {
            absoluteTicks = checked(startTime.Ticks + requestedRelativePosition.Ticks);
            return absoluteTicks >= 0;
        }
        catch (OverflowException)
        {
            return false;
        }
    }

    public static string FormatTime(TimeSpan time)
    {
        if (time < TimeSpan.Zero)
        {
            time = TimeSpan.Zero;
        }

        return $"{(long)time.TotalMinutes}:{time.Seconds:D2}";
    }
}
