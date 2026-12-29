using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TimeSheetKeeper.Core.Data;
using TimeSheetKeeper.Core.Models;

namespace TimeSheetKeeper.App.ViewModels;

public partial class CalendarViewModel : ObservableObject
{
    private readonly TimeSheetRepository _repo;
    private readonly Func<AppSettings> _settings;
    private readonly Dictionary<DateOnly, DayCellViewModel> _cells = new();
    private int _builtYear;

    public CalendarViewModel(TimeSheetRepository repo, Func<AppSettings> settings)
    {
        _repo = repo;
        _settings = settings;
        _selectedDate = Today;
        _year = Today.Year;
    }

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.Today);
    private AppSettings S => _settings();

    public ObservableCollection<MonthViewModel> Months { get; } = new();
    public ObservableCollection<EntryCardViewModel> DayEntries { get; } = new();
    public static IReadOnlyList<string> WeekdayHeaders { get; } = ["Mo", "Tu", "We", "Th", "Fr", "Sa", "Su"];

    [ObservableProperty] private int _year;
    [ObservableProperty] private DateOnly _selectedDate;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(IsEditing))] private EntryEditorViewModel? _editor;

    [ObservableProperty] private string _selectedDateTitle = "";
    [ObservableProperty] private string _dayTotalText = "";
    [ObservableProperty] private string _yearTotalText = "";
    [ObservableProperty] private string _weekLabel = "";
    [ObservableProperty] private string _weekText = "";
    [ObservableProperty] private double _weekProgress;
    [ObservableProperty] private string _monthLabel = "";
    [ObservableProperty] private string _monthText = "";
    [ObservableProperty] private double _monthProgress;

    public bool IsEditing => Editor is not null;
    public bool HasNoEntries => DayEntries.Count == 0;

    partial void OnYearChanged(int value) => Load();

    partial void OnSelectedDateChanged(DateOnly oldValue, DateOnly newValue)
    {
        if (_cells.TryGetValue(oldValue, out var o)) o.IsSelected = false;
        if (_cells.TryGetValue(newValue, out var n)) n.IsSelected = true;
        Editor = null;
        RefreshSelection();
    }

    [RelayCommand] private void PreviousYear() => Year--;
    [RelayCommand] private void NextYear() => Year++;

    [RelayCommand]
    private void GoToToday()
    {
        Year = Today.Year;
        SelectedDate = Today;
    }

    /// <summary>Reloads entries from the database and refreshes everything on the page.</summary>
    public void Load()
    {
        if (_builtYear != Year)
            BuildMonths();

        var entries = _repo.GetEntriesForYear(Year);
        var byDay = entries.GroupBy(e => e.Date).ToDictionary(g => g.Key, g => g.ToList());
        decimal max = S.MaxHoursPerDay > 0 ? S.MaxHoursPerDay : 8;

        foreach (var cell in _cells.Values)
        {
            byDay.TryGetValue(cell.Date, out var list);
            cell.Update(list ?? [], max, S);
        }
        foreach (var m in Months)
        {
            var monthEntries = entries.Where(e => e.Date.Month == m.Month).ToList();
            m.TotalText = monthEntries.Count == 0
                ? ""
                : $"{Duration.Format(monthEntries.Sum(e => e.Hours))} · {S.FormatMoney(monthEntries.Sum(e => e.Amount))}";
        }

        YearTotalText = $"{Duration.Format(entries.Sum(e => e.Hours))} logged · {S.FormatMoney(entries.Sum(e => e.Amount))} earned in {Year}";
        RefreshSelection();
    }

    private void BuildMonths()
    {
        Months.Clear();
        _cells.Clear();
        for (int m = 1; m <= 12; m++)
        {
            var first = new DateOnly(Year, m, 1);
            var month = new MonthViewModel(m, first.ToString("MMMM", CultureInfo.CurrentCulture));
            int lead = ((int)first.DayOfWeek + 6) % 7;
            for (int i = 0; i < lead; i++)
                month.Cells.Add(DayCellViewModel.Blank);
            for (var d = first; d.Month == m; d = d.AddDays(1))
            {
                var cell = new DayCellViewModel(d, d == Today, date => SelectedDate = date)
                {
                    IsSelected = d == SelectedDate,
                };
                _cells[d] = cell;
                month.Cells.Add(cell);
            }
            Months.Add(month);
        }
        _builtYear = Year;
    }

    private void RefreshSelection()
    {
        var d = SelectedDate;
        SelectedDateTitle = d.ToString("dddd d MMMM yyyy", CultureInfo.CurrentCulture);

        var dayEntries = _repo.GetEntries(d, d);
        DayEntries.Clear();
        foreach (var e in dayEntries)
            DayEntries.Add(new EntryCardViewModel(e, S, EditEntry, DeleteEntry, DuplicateEntry));
        OnPropertyChanged(nameof(HasNoEntries));
        DayTotalText = dayEntries.Count == 0
            ? "Nothing logged yet"
            : $"{Duration.Format(dayEntries.Sum(e => e.Hours))} · {S.FormatMoney(dayEntries.Sum(e => e.Amount))}";

        var ws = DateHelper.StartOfWeek(d);
        var we = ws.AddDays(6);
        var ms = DateHelper.StartOfMonth(d);
        var me = DateHelper.EndOfMonth(d);
        var range = _repo.GetEntries(DateHelper.Min(ws, ms), DateHelper.Max(we, me));

        decimal weekEarned = range.Where(e => e.Date >= ws && e.Date <= we).Sum(e => e.Amount);
        decimal monthEarned = range.Where(e => e.Date >= ms && e.Date <= me).Sum(e => e.Amount);
        WeekLabel = $"Week of {ws:d MMM}";
        WeekText = GoalText(weekEarned, S.WeeklyGoal);
        WeekProgress = Percent(weekEarned, S.WeeklyGoal);
        MonthLabel = d.ToString("MMMM", CultureInfo.CurrentCulture);
        MonthText = GoalText(monthEarned, S.MonthlyGoal);
        MonthProgress = Percent(monthEarned, S.MonthlyGoal);
    }

    private string GoalText(decimal earned, decimal goal) =>
        goal > 0 ? $"{S.FormatMoney(earned)} of {S.FormatMoney(goal)}" : S.FormatMoney(earned);

    private static double Percent(decimal earned, decimal goal) =>
        goal <= 0 ? 0 : (double)Math.Min(100m, earned / goal * 100m);

    [RelayCommand]
    private void AddEntry()
    {
        var defaults = new TimeEntry { Date = SelectedDate, StartTime = new TimeOnly(9, 0), Hours = 1, Rate = S.DefaultRate };
        // Continue from the end of the last slot that day, if it had a start time.
        var last = DayEntries.Select(c => c.Entry).Where(e => e.EndTime is not null).MaxBy(e => e.EndTime);
        if (last is not null)
            defaults.StartTime = last.EndTime;
        OpenEditor(defaults, isNew: true);
    }

    private void EditEntry(TimeEntry entry) => OpenEditor(entry, isNew: false);

    private void DuplicateEntry(TimeEntry entry)
    {
        var copy = entry.Clone();
        copy.Id = 0;
        OpenEditor(copy, isNew: true);
    }

    private void DeleteEntry(TimeEntry entry)
    {
        _repo.Delete(entry.Id);
        Editor = null;
        Load();
    }

    private void OpenEditor(TimeEntry entry, bool isNew)
    {
        Editor = new EntryEditorViewModel(entry, isNew, _repo.GetKnownClients(), S, SaveEntry, () => Editor = null);
    }

    private void SaveEntry(TimeEntry entry, bool isNew)
    {
        if (isNew)
            _repo.Add(entry);
        else
            _repo.Update(entry);
        Editor = null;

        if (entry.Date != SelectedDate)
        {
            Year = entry.Date.Year;
            SelectedDate = entry.Date;
        }
        Load();
    }
}

public partial class MonthViewModel(int month, string name) : ObservableObject
{
    public int Month { get; } = month;
    public string Name { get; } = name;
    public ObservableCollection<DayCellViewModel> Cells { get; } = new();

    [ObservableProperty] private string _totalText = "";
}

public partial class DayCellViewModel : ObservableObject
{
    // Heat-map shades for days with logged hours: few hours -> Low, max hours/day -> High.
    private static readonly Color LightLow = Color.Parse("#D3E4F6");
    private static readonly Color LightHigh = Color.Parse("#4F8FD3");
    private static readonly Color DarkLow = Color.Parse("#1F3550");
    private static readonly Color DarkHigh = Color.Parse("#3F7FC4");

    public static DayCellViewModel Blank => new();

    private DayCellViewModel() { IsBlank = true; }

    public DayCellViewModel(DateOnly date, bool isToday, Action<DateOnly> select)
    {
        Date = date;
        IsToday = isToday;
        IsWeekend = date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
        SelectCommand = new RelayCommand(() => select(date));
    }

    public DateOnly Date { get; }
    public bool IsBlank { get; }
    public bool IsToday { get; }
    public bool IsWeekend { get; }
    public string DayText => IsBlank ? "" : Date.Day.ToString(CultureInfo.CurrentCulture);
    public IRelayCommand? SelectCommand { get; }

    [ObservableProperty] private bool _isSelected;
    [ObservableProperty] private IBrush _background = Brushes.Transparent;
    [ObservableProperty] private string? _tooltip;

    public void Update(IReadOnlyCollection<TimeEntry> entries, decimal maxHours, AppSettings s)
    {
        decimal hours = entries.Sum(e => e.Hours);
        if (hours <= 0)
        {
            Background = Brushes.Transparent;
            Tooltip = null;
            return;
        }
        double t = (double)Math.Min(1m, hours / maxHours);
        bool dark = TimeSheetKeeper.App.ThemeService.IsDark;
        Background = new SolidColorBrush(dark ? Lerp(DarkLow, DarkHigh, t) : Lerp(LightLow, LightHigh, t));
        Tooltip = $"{Date:ddd d MMM}: {Duration.Format(hours)} · {s.FormatMoney(entries.Sum(e => e.Amount))}";
    }

    private static Color Lerp(Color a, Color b, double t) => Color.FromRgb(
        (byte)(a.R + (b.R - a.R) * t),
        (byte)(a.G + (b.G - a.G) * t),
        (byte)(a.B + (b.B - a.B) * t));
}
