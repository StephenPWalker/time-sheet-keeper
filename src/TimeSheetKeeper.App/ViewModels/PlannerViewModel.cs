using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TimeSheetKeeper.Core.Data;
using TimeSheetKeeper.Core.Models;
using TimeSheetKeeper.Core.Services;

namespace TimeSheetKeeper.App.ViewModels;

public partial class PlannerViewModel : ObservableObject
{
    private readonly TimeSheetRepository _repo;
    private readonly Func<AppSettings> _settings;
    private readonly GoalPlanner _planner = new();
    private bool _suspend;

    public PlannerViewModel(TimeSheetRepository repo, Func<AppSettings> settings)
    {
        _repo = repo;
        _settings = settings;
        _planRate = settings().DefaultRate;
    }

    private AppSettings S => _settings();

    [ObservableProperty] private DateTime? _referenceDate = DateTime.Today;
    [ObservableProperty] private decimal? _planRate;
    [ObservableProperty] private PeriodPlanViewModel? _week;
    [ObservableProperty] private PeriodPlanViewModel? _month;

    public ObservableCollection<string> Recommendations { get; } = new();
    public ObservableCollection<ClientInsightViewModel> Clients { get; } = new();
    public bool HasClients => Clients.Count > 0;
    public string CurrencySymbol => S.CurrencySymbol;

    partial void OnReferenceDateChanged(DateTime? value) => Refresh();
    partial void OnPlanRateChanged(decimal? value) => Refresh();

    [RelayCommand]
    public void ResetRate()
    {
        _suspend = true;
        PlanRate = S.DefaultRate;
        _suspend = false;
        OnPropertyChanged(nameof(CurrencySymbol));
        Refresh();
    }

    [RelayCommand]
    private void Today() => ReferenceDate = DateTime.Today;

    private void UseRate(decimal rate) => PlanRate = rate;

    public void Refresh()
    {
        if (_suspend) return;
        var today = DateOnly.FromDateTime(ReferenceDate ?? DateTime.Today);
        var from = DateHelper.Min(DateHelper.StartOfWeek(today), DateHelper.StartOfMonth(today));
        var to = DateHelper.Max(DateHelper.EndOfWeek(today), DateHelper.EndOfMonth(today));
        var entries = _repo.GetEntries(from, to);
        var history = _repo.GetEntries(today.AddDays(-365), to);

        var summary = _planner.Plan(S, entries, today, PlanRate, history);
        Week = new PeriodPlanViewModel(summary.Week, S, today);
        Month = new PeriodPlanViewModel(summary.Month, S, today);

        Recommendations.Clear();
        foreach (var r in summary.Recommendations)
            Recommendations.Add(r);

        Clients.Clear();
        foreach (var c in summary.Clients.Take(8))
            Clients.Add(new ClientInsightViewModel(c, S, UseRate));
        OnPropertyChanged(nameof(HasClients));
    }
}

public class PeriodPlanViewModel
{
    public PeriodPlanViewModel(PeriodPlan p, AppSettings s, DateOnly today)
    {
        Title = p.Label;
        DateRange = $"{p.Start:ddd d MMM} – {p.End:ddd d MMM yyyy}";
        EarnedText = s.FormatMoney(p.Earned);
        GoalText = p.Goal > 0 ? $"of {s.FormatMoney(p.Goal)} goal" : "no goal set";
        RemainingText = p.IsGoalReached ? "Goal reached" : $"{s.FormatMoney(p.Remaining)} to go";
        Progress = p.Progress * 100;
        IsReached = p.IsGoalReached;
        IsAchievable = p.IsAchievable;
        HoursText = p.IsGoalReached ? "0m" : GoalPlanner.Hours(p.HoursNeeded);
        CapacityText = $"{GoalPlanner.Hours(p.CapacityHours)} free on working days";
        LoggedText = $"{GoalPlanner.Hours(p.LoggedHours)} logged";
        Advice = p.Advice;
        Days = p.Days.Select(d => new DayPlanRowViewModel(d, s, today)).ToList();
    }

    public string Title { get; }
    public string DateRange { get; }
    public string EarnedText { get; }
    public string GoalText { get; }
    public string RemainingText { get; }
    public double Progress { get; }
    public bool IsReached { get; }
    public bool IsAchievable { get; }
    public bool IsShort => !IsAchievable;
    public string HoursText { get; }
    public string CapacityText { get; }
    public string LoggedText { get; }
    public IReadOnlyList<string> Advice { get; }
    public IReadOnlyList<DayPlanRowViewModel> Days { get; }
}

public class DayPlanRowViewModel
{
    public DayPlanRowViewModel(DayPlan d, AppSettings s, DateOnly today)
    {
        DateText = d.Date.ToString("ddd d MMM", CultureInfo.CurrentCulture);
        IsToday = d.Date == today;
        IsPast = d.Date < today;
        LoggedText = d.LoggedHours > 0 ? $"{Duration.Format(d.LoggedHours)} · {s.FormatMoney(d.LoggedAmount)}" : "—";
        PlanText = d.SuggestedHours > 0
            ? $"+{Duration.Format(d.SuggestedHours)} · {s.FormatMoney(d.SuggestedAmount)}"
            : (!d.IsWorkDay ? "day off" : "");
        HasPlan = d.SuggestedHours > 0;
        Opacity = IsPast || (!d.IsWorkDay && d.LoggedHours == 0) ? 0.55 : 1;
    }

    public string DateText { get; }
    public bool IsToday { get; }
    public bool IsPast { get; }
    public string LoggedText { get; }
    public string PlanText { get; }
    public bool HasPlan { get; }
    public double Opacity { get; }
}

public class ClientInsightViewModel
{
    public ClientInsightViewModel(ClientInsight c, AppSettings s, Action<decimal> useRate)
    {
        Name = c.Client;
        RateText = $"{s.FormatMoney(c.EffectiveRate)}/h";
        DetailText = $"{Duration.Format(c.Hours)} · {s.FormatMoney(c.Earned)}";
        UseRateCommand = new RelayCommand(() => useRate(c.EffectiveRate));
    }

    public string Name { get; }
    public string RateText { get; }
    public string DetailText { get; }
    public IRelayCommand UseRateCommand { get; }
}
