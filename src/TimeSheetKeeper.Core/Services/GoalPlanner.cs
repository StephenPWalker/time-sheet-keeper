using TimeSheetKeeper.Core.Models;

namespace TimeSheetKeeper.Core.Services;

public record DayPlan(
    DateOnly Date,
    bool IsWorkDay,
    decimal LoggedHours,
    decimal LoggedAmount,
    decimal SuggestedHours,
    decimal SuggestedAmount);

public record PeriodPlan
{
    public required string Label { get; init; }
    public required DateOnly Start { get; init; }
    public required DateOnly End { get; init; }
    public required decimal Goal { get; init; }
    public required decimal Earned { get; init; }
    public required decimal LoggedHours { get; init; }
    public required decimal PlanRate { get; init; }

    /// <summary>Goal minus earned, never negative.</summary>
    public decimal Remaining => Math.Max(0, Goal - Earned);

    /// <summary>Hours still needed at <see cref="PlanRate"/>, rounded up to a quarter hour.</summary>
    public required decimal HoursNeeded { get; init; }

    /// <summary>Hours still available on remaining working days (respecting max hours/day).</summary>
    public required decimal CapacityHours { get; init; }

    /// <summary>Hours that could not be scheduled on working days.</summary>
    public required decimal UnscheduledHours { get; init; }

    /// <summary>Rate that would reach the goal using all remaining capacity; null when there is no capacity.</summary>
    public required decimal? RateNeededToFit { get; init; }

    /// <summary>How much should have been earned by now if progress were spread evenly over working days.</summary>
    public required decimal ExpectedByNow { get; init; }

    public required IReadOnlyList<DayPlan> Days { get; init; }
    public required IReadOnlyList<string> Advice { get; init; }

    public bool IsGoalReached => Goal > 0 && Earned >= Goal;
    public bool IsAchievable => UnscheduledHours == 0;
    public DateOnly PlannedFrom { get; init; }
    public double Progress => Goal <= 0 ? 1 : (double)Math.Min(1m, Earned / Goal);
}

/// <summary>Earnings and effective rate per client, used to suggest the most lucrative work.</summary>
public record ClientInsight(string Client, decimal Hours, decimal Earned, int Entries)
{
    public decimal EffectiveRate => Hours == 0 ? 0 : Math.Round(Earned / Hours, 2);
}

public record PlanningSummary(
    PeriodPlan Week,
    PeriodPlan Month,
    IReadOnlyList<ClientInsight> Clients,
    IReadOnlyList<string> Recommendations);

/// <summary>
/// Works out how many hours are needed, on which days, to reach the weekly and monthly income goals.
/// Hours are spread as evenly as possible over the remaining working days, in quarter-hour steps,
/// never exceeding the configured maximum hours per day.
/// </summary>
public class GoalPlanner
{
    private const decimal Step = 0.25m;

    public PlanningSummary Plan(
        AppSettings settings,
        IReadOnlyCollection<TimeEntry> entries,
        DateOnly today,
        decimal? planRate = null,
        IReadOnlyCollection<TimeEntry>? history = null)
    {
        decimal rate = planRate is > 0 ? planRate.Value : settings.DefaultRate;
        var week = PlanPeriod("This week", DateHelper.StartOfWeek(today), DateHelper.EndOfWeek(today),
            settings.WeeklyGoal, settings, entries, today, rate);
        var month = PlanPeriod(today.ToString("MMMM yyyy"), DateHelper.StartOfMonth(today), DateHelper.EndOfMonth(today),
            settings.MonthlyGoal, settings, entries, today, rate);

        var clients = GetClientInsights(history ?? entries);
        return new PlanningSummary(week, month, clients, BuildRecommendations(settings, week, month, clients, rate, today));
    }

    public PeriodPlan PlanPeriod(
        string label,
        DateOnly start,
        DateOnly end,
        decimal goal,
        AppSettings settings,
        IEnumerable<TimeEntry> entries,
        DateOnly today,
        decimal rate)
    {
        var inPeriod = entries.Where(e => e.Date >= start && e.Date <= end).ToList();
        var byDay = inPeriod.GroupBy(e => e.Date).ToDictionary(
            g => g.Key,
            g => (Hours: g.Sum(e => e.Hours), Amount: g.Sum(e => e.Amount)));

        decimal earned = inPeriod.Sum(e => e.Amount);
        decimal loggedHours = inPeriod.Sum(e => e.Hours);
        decimal remaining = Math.Max(0, goal - earned);
        var planFrom = DateHelper.Max(start, today);

        // Capacity per plannable day, in quarter-hour units.
        var days = DateHelper.Range(start, end).ToList();
        var capacityUnits = new Dictionary<DateOnly, int>();
        foreach (var d in days)
        {
            if (d < planFrom || !settings.IsWorkDay(d.DayOfWeek)) continue;
            decimal logged = byDay.TryGetValue(d, out var l) ? l.Hours : 0;
            decimal free = Math.Max(0, settings.MaxHoursPerDay - logged);
            capacityUnits[d] = (int)Math.Floor(free / Step);
        }

        int neededUnits = rate > 0 ? (int)Math.Ceiling(remaining / rate / Step) : 0;
        var assigned = capacityUnits.Keys.ToDictionary(d => d, _ => 0);
        int toAssign = neededUnits;

        // Round-robin quarter hours across days so the load is as even as possible.
        var order = capacityUnits.Keys.OrderBy(d => d).ToList();
        while (toAssign > 0)
        {
            bool progressed = false;
            foreach (var d in order)
            {
                if (toAssign == 0) break;
                if (assigned[d] >= capacityUnits[d]) continue;
                assigned[d]++;
                toAssign--;
                progressed = true;
            }
            if (!progressed) break;
        }

        var plans = days.Select(d =>
        {
            var logged = byDay.TryGetValue(d, out var l) ? l : (Hours: 0m, Amount: 0m);
            decimal hours = assigned.TryGetValue(d, out var u) ? u * Step : 0;
            return new DayPlan(d, settings.IsWorkDay(d.DayOfWeek), logged.Hours, logged.Amount, hours, Math.Round(hours * rate, 2));
        }).ToList();

        decimal capacityHours = capacityUnits.Values.Sum() * Step;
        decimal unscheduled = toAssign * Step;
        decimal? rateToFit = capacityHours > 0 ? Math.Ceiling(remaining / capacityHours * 100) / 100 : null;

        // Pace: share of working days already finished (before today) times the goal.
        int totalWorkDays = days.Count(d => settings.IsWorkDay(d.DayOfWeek));
        int elapsedWorkDays = days.Count(d => d < today && settings.IsWorkDay(d.DayOfWeek));
        decimal expected = totalWorkDays == 0 ? 0 : Math.Round(goal * elapsedWorkDays / totalWorkDays, 2);

        var plan = new PeriodPlan
        {
            Label = label,
            Start = start,
            End = end,
            Goal = goal,
            Earned = earned,
            LoggedHours = loggedHours,
            PlanRate = rate,
            HoursNeeded = neededUnits * Step,
            CapacityHours = capacityHours,
            UnscheduledHours = unscheduled,
            RateNeededToFit = rateToFit,
            ExpectedByNow = expected,
            Days = plans,
            Advice = [],
            PlannedFrom = planFrom,
        };
        return plan with { Advice = BuildAdvice(plan, settings, today) };
    }

    private static List<string> BuildAdvice(PeriodPlan p, AppSettings s, DateOnly today)
    {
        var advice = new List<string>();
        string M(decimal v) => s.FormatMoney(v);

        if (p.Goal <= 0)
        {
            advice.Add("No goal set for this period. Add one on the Goals & Settings page.");
            return advice;
        }

        if (p.IsGoalReached)
        {
            advice.Add($"Goal reached! You've earned {M(p.Earned)} of {M(p.Goal)} ({M(p.Earned - p.Goal)} over).");
            return advice;
        }

        if (p.PlanRate <= 0)
        {
            advice.Add("Set a default hourly rate so the planner can work out the hours you need.");
            return advice;
        }

        if (today > p.End)
        {
            advice.Add($"This period has ended {M(p.Remaining)} short of the goal.");
            return advice;
        }

        if (today >= p.Start && p.ExpectedByNow > 0)
        {
            decimal diff = p.Earned - p.ExpectedByNow;
            advice.Add(diff >= 0
                ? $"You're ahead of pace by {M(diff)}."
                : $"You're behind pace by {M(-diff)} (expected {M(p.ExpectedByNow)} by now).");
        }

        var scheduledDays = p.Days.Where(d => d.SuggestedHours > 0).ToList();
        if (scheduledDays.Count > 0)
        {
            decimal avg = scheduledDays.Average(d => d.SuggestedHours);
            advice.Add($"Work {Hours(p.HoursNeeded - p.UnscheduledHours)} over {scheduledDays.Count} working day(s) " +
                       $"(about {Hours(RoundUp(avg))}/day) at {M(p.PlanRate)}/h.");
        }

        if (!p.IsAchievable)
        {
            advice.Add($"Your working days can't fit it: {Hours(p.UnscheduledHours)} short at {M(p.PlanRate)}/h " +
                       $"with a {Hours(s.MaxHoursPerDay)}/day limit.");

            if (p.RateNeededToFit is { } r)
                advice.Add($"Option: charge at least {M(r)}/h to reach the goal in the hours you have left.");

            int freeDays = p.Days.Count(d => !d.IsWorkDay && d.Date >= p.PlannedFrom);
            if (freeDays > 0)
                advice.Add($"Option: work some of the {freeDays} non-working day(s) left in this period.");

            advice.Add($"Option: raise your max hours per day or add working days in Goals & Settings.");
        }

        return advice;
    }

    private static List<string> BuildRecommendations(
        AppSettings s, PeriodPlan week, PeriodPlan month, IReadOnlyList<ClientInsight> clients, decimal rate, DateOnly today)
    {
        var recs = new List<string>();
        string M(decimal v) => s.FormatMoney(v);

        // What this week needs so the month stays on track.
        decimal monthShareThisWeek = month.Days
            .Where(d => d.Date >= week.Start && d.Date <= week.End)
            .Sum(d => d.SuggestedAmount);
        decimal weekRemaining = week.Remaining;
        if (month.Goal > 0 && !month.IsGoalReached && monthShareThisWeek > weekRemaining)
        {
            recs.Add($"To stay on track for {month.Label}, aim for {M(monthShareThisWeek)} more this week — " +
                     $"{M(monthShareThisWeek - weekRemaining)} above your weekly goal.");
        }
        else if (week.Goal > 0 && !week.IsGoalReached)
        {
            recs.Add($"Hitting your weekly goal ({M(week.Remaining)} to go) keeps you on track for the month.");
        }

        var best = clients.Where(c => c.Hours > 0).MaxBy(c => c.EffectiveRate);
        if (best is not null && best.EffectiveRate > rate)
        {
            decimal remaining = Math.Max(week.Remaining, monthShareThisWeek);
            if (remaining > 0)
            {
                decimal hoursAtBest = RoundUp(remaining / best.EffectiveRate);
                decimal hoursAtPlan = RoundUp(remaining / rate);
                recs.Add($"Prioritise {best.Client} ({M(best.EffectiveRate)}/h): this week's target would take " +
                         $"{Hours(hoursAtBest)} instead of {Hours(hoursAtPlan)}.");
            }
        }

        var low = clients.Where(c => c.Hours > 0 && c.EffectiveRate < rate * 0.75m).MinBy(c => c.EffectiveRate);
        if (low is not null && low != best)
            recs.Add($"{low.Client} pays {M(low.EffectiveRate)}/h, well below your {M(rate)}/h plan rate. Consider a rate review.");

        if (recs.Count == 0)
            recs.Add("You're on track. Keep logging your time slots.");
        return recs;
    }

    public static IReadOnlyList<ClientInsight> GetClientInsights(IEnumerable<TimeEntry> entries) =>
        entries
            .GroupBy(e => string.IsNullOrWhiteSpace(e.Client) ? "(No client)" : e.Client.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(g => new ClientInsight(g.Key, g.Sum(e => e.Hours), g.Sum(e => e.Amount), g.Count()))
            .OrderByDescending(c => c.EffectiveRate)
            .ToList();

    private static decimal RoundUp(decimal hours) => Math.Ceiling(hours / Step) * Step;

    public static string Hours(decimal h) => Duration.Format(h);
}
