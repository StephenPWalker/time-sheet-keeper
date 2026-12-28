namespace TimeSheetKeeper.Core.Models;

/// <summary>A single slot of work ("card") on a given day.</summary>
public class TimeEntry
{
    public int Id { get; set; }

    public DateOnly Date { get; set; }

    /// <summary>Optional start time. When set, the end time is derived from <see cref="Hours"/>.</summary>
    public TimeOnly? StartTime { get; set; }

    public decimal Hours { get; set; }

    /// <summary>What was done.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Client or project name (optional).</summary>
    public string? Client { get; set; }

    public string? Notes { get; set; }

    /// <summary>Hourly rate for this slot.</summary>
    public decimal Rate { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public decimal Amount => Math.Round(Hours * Rate, 2, MidpointRounding.AwayFromZero);

    // Rounded to whole minutes so e.g. 1h 40m (1.666… h) from 09:00 ends at 10:40, not 10:39:59.
    public TimeOnly? EndTime => StartTime?.AddMinutes(Duration.ToMinutes(Hours));

    public TimeEntry Clone() => (TimeEntry)MemberwiseClone();
}
