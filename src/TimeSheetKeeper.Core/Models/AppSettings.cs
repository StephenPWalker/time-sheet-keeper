namespace TimeSheetKeeper.Core.Models;

[Flags]
public enum WorkDays
{
    None = 0,
    Monday = 1,
    Tuesday = 2,
    Wednesday = 4,
    Thursday = 8,
    Friday = 16,
    Saturday = 32,
    Sunday = 64,
    Weekdays = Monday | Tuesday | Wednesday | Thursday | Friday,
    All = Weekdays | Saturday | Sunday,
}

public enum ThemeMode
{
    /// <summary>Follow the operating system's light/dark setting.</summary>
    System = 0,
    Light = 1,
    Dark = 2,
}

/// <summary>Income goals and planning preferences. Stored as a single row.</summary>
public class AppSettings
{
    public const int SingletonId = 1;

    public int Id { get; set; } = SingletonId;

    public decimal WeeklyGoal { get; set; } = 1000m;

    public decimal MonthlyGoal { get; set; } = 4000m;

    /// <summary>Rate pre-filled for new time slots and used by the planner.</summary>
    public decimal DefaultRate { get; set; } = 40m;

    /// <summary>Upper bound the planner will schedule on a single day.</summary>
    public decimal MaxHoursPerDay { get; set; } = 8m;

    public WorkDays WorkingDays { get; set; } = WorkDays.Weekdays;

    public string CurrencySymbol { get; set; } = "$";

    /// <summary>Name printed on exported timesheets.</summary>
    public string OwnerName { get; set; } = string.Empty;

    public ThemeMode ThemeMode { get; set; } = ThemeMode.System;

    public bool IsWorkDay(DayOfWeek day) => WorkingDays.HasFlag(ToFlag(day));

    public static WorkDays ToFlag(DayOfWeek day) => day switch
    {
        DayOfWeek.Monday => WorkDays.Monday,
        DayOfWeek.Tuesday => WorkDays.Tuesday,
        DayOfWeek.Wednesday => WorkDays.Wednesday,
        DayOfWeek.Thursday => WorkDays.Thursday,
        DayOfWeek.Friday => WorkDays.Friday,
        DayOfWeek.Saturday => WorkDays.Saturday,
        _ => WorkDays.Sunday,
    };

    public string FormatMoney(decimal amount) =>
        amount < 0 ? $"-{CurrencySymbol}{-amount:N2}" : $"{CurrencySymbol}{amount:N2}";
}
