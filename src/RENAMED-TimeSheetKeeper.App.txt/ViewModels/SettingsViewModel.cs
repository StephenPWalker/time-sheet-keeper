using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TimeSheetKeeper.Core.Data;
using TimeSheetKeeper.Core.Models;

namespace TimeSheetKeeper.App.ViewModels;

public partial class SettingsViewModel : ObservableObject
{
    private readonly TimeSheetRepository _repo;
    private readonly Action<AppSettings> _saved;
    private readonly Action<ThemeMode> _themeChanged;
    private bool _suppressTheme;

    public SettingsViewModel(TimeSheetRepository repo, Func<AppSettings> settings, Action<AppSettings> saved,
        Action<ThemeMode> themeChanged)
    {
        _repo = repo;
        _saved = saved;
        _themeChanged = themeChanged;
        LoadFrom(settings());
    }

    public static IReadOnlyList<string> ThemeOptions { get; } = ["Match system", "Light", "Dark"];

    /// <summary>Index into <see cref="ThemeOptions"/> (same order as <see cref="ThemeMode"/>). Applies immediately.</summary>
    [ObservableProperty] private int _themeModeIndex;

    partial void OnThemeModeIndexChanged(int value)
    {
        if (!_suppressTheme && value >= 0)
            _themeChanged((ThemeMode)value);
    }

    /// <summary>Reflects a theme change made elsewhere (e.g. the header toggle) without re-triggering it.</summary>
    public void ShowThemeMode(ThemeMode mode)
    {
        _suppressTheme = true;
        ThemeModeIndex = (int)mode;
        _suppressTheme = false;
    }

    [ObservableProperty] [NotifyPropertyChangedFor(nameof(GoalHint))] private decimal? _weeklyGoal;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(GoalHint))] private decimal? _monthlyGoal;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(GoalHint))] private decimal? _defaultRate;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(GoalHint))] private decimal? _maxHoursPerDay;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(GoalHint))] private string _currencySymbol = "$";
    [ObservableProperty] private string _ownerName = "";
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(GoalHint))] private bool _monday;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(GoalHint))] private bool _tuesday;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(GoalHint))] private bool _wednesday;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(GoalHint))] private bool _thursday;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(GoalHint))] private bool _friday;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(GoalHint))] private bool _saturday;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(GoalHint))] private bool _sunday;
    [ObservableProperty] private string? _status;

    private int WorkDaysPerWeek => new[] { Monday, Tuesday, Wednesday, Thursday, Friday, Saturday, Sunday }.Count(b => b);

    /// <summary>Quick sanity check of the goals against rate and available hours.</summary>
    public string GoalHint
    {
        get
        {
            var s = Build();
            if (s.DefaultRate <= 0) return "Set a default rate to see how many hours your goals need.";
            string sym = s.CurrencySymbol;
            decimal weekHours = s.WeeklyGoal / s.DefaultRate;
            decimal monthHours = s.MonthlyGoal / s.DefaultRate;
            decimal weekCapacity = WorkDaysPerWeek * s.MaxHoursPerDay;
            string text = $"At {sym}{s.DefaultRate:N2}/h your weekly goal needs about {weekHours:0.#} h " +
                          $"and your monthly goal about {monthHours:0.#} h. " +
                          $"You have up to {weekCapacity:0.#} h available per week.";
            if (weekHours > weekCapacity)
                text += " Your weekly goal doesn't fit in your working week.";
            decimal monthAsWeeks = s.MonthlyGoal / 4.345m;
            if (s.WeeklyGoal > 0 && s.MonthlyGoal > 0 && Math.Abs(monthAsWeeks - s.WeeklyGoal) / s.WeeklyGoal > 0.25m)
                text += $" Note: your monthly goal works out to about {sym}{monthAsWeeks:N0} per week.";
            return text;
        }
    }

    public void LoadFrom(AppSettings s)
    {
        WeeklyGoal = s.WeeklyGoal;
        MonthlyGoal = s.MonthlyGoal;
        DefaultRate = s.DefaultRate;
        MaxHoursPerDay = s.MaxHoursPerDay;
        CurrencySymbol = s.CurrencySymbol;
        OwnerName = s.OwnerName;
        ShowThemeMode(s.ThemeMode);
        Monday = s.WorkingDays.HasFlag(WorkDays.Monday);
        Tuesday = s.WorkingDays.HasFlag(WorkDays.Tuesday);
        Wednesday = s.WorkingDays.HasFlag(WorkDays.Wednesday);
        Thursday = s.WorkingDays.HasFlag(WorkDays.Thursday);
        Friday = s.WorkingDays.HasFlag(WorkDays.Friday);
        Saturday = s.WorkingDays.HasFlag(WorkDays.Saturday);
        Sunday = s.WorkingDays.HasFlag(WorkDays.Sunday);
        Status = null;
    }

    private AppSettings Build()
    {
        var days = WorkDays.None;
        if (Monday) days |= WorkDays.Monday;
        if (Tuesday) days |= WorkDays.Tuesday;
        if (Wednesday) days |= WorkDays.Wednesday;
        if (Thursday) days |= WorkDays.Thursday;
        if (Friday) days |= WorkDays.Friday;
        if (Saturday) days |= WorkDays.Saturday;
        if (Sunday) days |= WorkDays.Sunday;
        return new AppSettings
        {
            WeeklyGoal = Math.Max(0, WeeklyGoal ?? 0),
            MonthlyGoal = Math.Max(0, MonthlyGoal ?? 0),
            DefaultRate = Math.Max(0, DefaultRate ?? 0),
            MaxHoursPerDay = Math.Clamp(MaxHoursPerDay ?? 8, 0.25m, 24m),
            WorkingDays = days,
            CurrencySymbol = (CurrencySymbol ?? "").Trim(),
            OwnerName = (OwnerName ?? "").Trim(),
            ThemeMode = (ThemeMode)Math.Max(0, ThemeModeIndex),
        };
    }

    [RelayCommand]
    private void Save()
    {
        var s = Build();
        if (s.WorkingDays == WorkDays.None)
        {
            Status = "Pick at least one working day.";
            return;
        }
        _repo.SaveSettings(s);
        _saved(s);
        Status = $"Saved at {DateTime.Now:HH:mm}.";
    }
}
