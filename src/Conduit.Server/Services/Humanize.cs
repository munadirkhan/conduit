namespace Conduit.Server.Services;

/// <summary>Shared formatting so every page renders a duration the same way.</summary>
public static class Humanize
{
    public static string Duration(TimeSpan? duration) => duration switch
    {
        null => "—",
        { TotalSeconds: < 1 } d => $"{d.TotalMilliseconds:0} ms",
        { TotalMinutes: < 1 } d => $"{d.TotalSeconds:0.0} s",
        { TotalHours: < 1 } d => $"{d.Minutes}m {d.Seconds}s",
        { } d => $"{(int)d.TotalHours}h {d.Minutes}m"
    };

    /// <summary>Renders a byte count at the largest unit that keeps it readable.</summary>
    public static string Bytes(long bytes)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        double value = bytes;
        var unit = 0;

        while (value >= 1024 && unit < units.Length - 1)
        {
            value /= 1024;
            unit++;
        }

        return unit == 0 ? $"{bytes} B" : $"{value:0.#} {units[unit]}";
    }
}
