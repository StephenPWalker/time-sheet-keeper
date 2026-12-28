using TimeSheetKeeper.Core.Models;
using TimeSheetKeeper.Core.Services;

namespace TimeSheetKeeper.Tests;

public class GoalPlannerTests
{
    private static readonly AppSettings Settings = new()
    {
        WeeklyGoal = 1000, MonthlyGoal = 4000, DefaultRate = 50, MaxHoursPerDay = 8, WorkingDays = WorkDays.Weekdays,
    };

    private static readonly GoalPlanner Planner = new();

    // Monday 7 Dec 2026.
    private static readonly DateOnly Monday = new(2026, 12, 7);

    private static TimeEntry Entry(DateOnly d, decimal hours, decimal rate, string? client = null) =>
        new() { Date = d, Hours = hours, Rate = rate, Title = "Work", Client = client };

    [Fact]
    public void Week_with_nothing_logged_spreads_hours_evenly_over_working_days()
    {
        var plan = Planner.PlanPeriod("w", Monday, Monday.AddDays(6), 1000, Settings, [], Monday, 50);

        Assert.Equal(20m, plan.HoursNeeded);
        Assert.True(plan.IsAchievable);
        var weekdays = plan.Days.Where(d => d.IsWorkDay).ToList();
        Assert.All(weekdays, d => Assert.Equal(4m, d.SuggestedHours));
        Assert.All(plan.Days.Where(d => !d.IsWorkDay), d => Assert.Equal(0m, d.SuggestedHours));
        Assert.Equal(1000m, plan.Days.Sum(d => d.SuggestedAmount));
    }

    [Fact]
    public void Logged_work_reduces_remaining_and_capacity()
    {
        var entries = new[] { Entry(Monday, 6, 50) }; // $300
        var plan = Planner.PlanPeriod("w", Monday, Monday.AddDays(6), 1000, Settings, entries, Monday, 50);

        Assert.Equal(300m, plan.Earned);
        Assert.Equal(700m, plan.Remaining);
        Assert.Equal(14m, plan.HoursNeeded);
        // Monday only has 2 free hours left.
        Assert.True(plan.Days[0].SuggestedHours <= 2m);
        Assert.Equal(14m, plan.Days.Sum(d => d.SuggestedHours));
    }

    [Fact]
    public void Past_days_are_not_planned()
    {
        var thursday = Monday.AddDays(3);
        var plan = Planner.PlanPeriod("w", Monday, Monday.AddDays(6), 1000, Settings, [], thursday, 50);

        Assert.All(plan.Days.Where(d => d.Date < thursday), d => Assert.Equal(0m, d.SuggestedHours));
        Assert.Equal(16m, plan.CapacityHours); // Thu + Fri
        Assert.False(plan.IsAchievable);
        Assert.Equal(4m, plan.UnscheduledHours);
        Assert.Equal(62.5m, plan.RateNeededToFit);
        Assert.Contains(plan.Advice, a => a.Contains("62.50"));
        Assert.Contains(plan.Advice, a => a.Contains("non-working day"));
    }

    [Fact]
    public void Reached_goal_needs_no_more_hours()
    {
        var entries = new[] { Entry(Monday, 8, 150) };
        var plan = Planner.PlanPeriod("w", Monday, Monday.AddDays(6), 1000, Settings, entries, Monday, 50);

        Assert.True(plan.IsGoalReached);
        Assert.Equal(0m, plan.HoursNeeded);
        Assert.Equal(1.0, plan.Progress);
        Assert.StartsWith("Goal reached", plan.Advice[0]);
    }

    [Fact]
    public void Hours_are_rounded_up_to_quarter_hours()
    {
        // $110 at $40/h = 2.75h exactly; $111 needs 2.775 -> 3.0h.
        var plan = Planner.PlanPeriod("w", Monday, Monday, 111, Settings, [], Monday, 40);
        Assert.Equal(3m, plan.HoursNeeded);
        Assert.True(plan.Days.Sum(d => d.SuggestedAmount) >= 111m);
    }

    [Fact]
    public void Summary_recommends_monthly_pace_when_it_exceeds_weekly_goal()
    {
        var settings = new AppSettings
        {
            WeeklyGoal = 500, MonthlyGoal = 6000, DefaultRate = 50, MaxHoursPerDay = 10, WorkingDays = WorkDays.Weekdays,
        };
        var summary = Planner.Plan(settings, [], Monday);
        Assert.Contains(summary.Recommendations, r => r.Contains("To stay on track for December 2026"));
    }

    [Fact]
    public void Summary_suggests_best_paying_client()
    {
        var history = new[]
        {
            Entry(Monday.AddDays(-10), 5, 90, "Acme"),
            Entry(Monday.AddDays(-9), 5, 20, "CheapCo"),
        };
        var summary = Planner.Plan(Settings, [], Monday, history: history);

        Assert.Equal("Acme", summary.Clients[0].Client);
        Assert.Contains(summary.Recommendations, r => r.StartsWith("Prioritise Acme"));
        Assert.Contains(summary.Recommendations, r => r.StartsWith("CheapCo pays"));
    }

    [Fact]
    public void Week_starts_on_monday()
    {
        Assert.Equal(Monday, DateHelper.StartOfWeek(new DateOnly(2026, 12, 13))); // Sunday
        Assert.Equal(Monday, DateHelper.StartOfWeek(Monday));
    }
}
