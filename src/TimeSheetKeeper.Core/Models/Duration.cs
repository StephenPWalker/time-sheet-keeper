namespace TimeSheetKeeper.Core.Models;

/// <summary>
/// Durations are stored as decimal hours (so rates and totals stay simple), but entered and shown
/// as hours + minutes, e.g. 1h 40m = 100/60 hours.
/// </summary>
public static class Duration
{
    public static int ToMinutes(decimal hours) => (int)Math.Round(hours * 60m, MidpointRounding.AwayFromZero);

    public static decimal FromMinutes(int minutes) => minutes / 60m;

    /// <summary>"1h 40m", "3h", "45m", "0m".</summary>
    public static string Format(decimal hours)
    {
        int total = ToMinutes(hours);
        string sign = total < 0 ? "-" : "";
        total = Math.Abs(total);
        int h = total / 60, m = total % 60;
        return sign + (h, m) switch
        {
            (0, _) => $"{m}m",
            (_, 0) => $"{h}h",
            _ => $"{h}h {m}m",
        };
    }
}
