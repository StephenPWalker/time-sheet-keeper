using TimeSheetKeeper.Core.Data;
using TimeSheetKeeper.Core.Models;

namespace TimeSheetKeeper.Tests;

public class RepositoryTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("tsk-db-").FullName;

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        Directory.Delete(_dir, true);
    }

    [Fact]
    public void Entries_round_trip_and_filter_by_date()
    {
        var repo = new TimeSheetRepository(Path.Combine(_dir, "t.db"));
        var a = repo.Add(new TimeEntry { Date = new(2026, 1, 5), StartTime = new(9, 30), Hours = 2.25m, Rate = 45.5m, Title = "A", Client = "Acme" });
        repo.Add(new TimeEntry { Date = new(2026, 2, 1), Hours = 1, Rate = 10, Title = "B" });

        var jan = repo.GetEntries(new(2026, 1, 1), new(2026, 1, 31));
        var e = Assert.Single(jan);
        Assert.Equal(a.Id, e.Id);
        Assert.Equal(2.25m, e.Hours);
        Assert.Equal(45.5m, e.Rate);
        Assert.Equal(new TimeOnly(11, 45), e.EndTime);

        e.Hours = 3;
        repo.Update(e);
        Assert.Equal(3m, repo.GetEntries(e.Date, e.Date).Single().Hours);

        repo.Delete(e.Id);
        Assert.Empty(repo.GetEntries(new(2026, 1, 1), new(2026, 1, 31)));
        Assert.Single(repo.GetEntriesForYear(2026));
    }

    [Fact]
    public void Settings_persist()
    {
        var path = Path.Combine(_dir, "s.db");
        var repo = new TimeSheetRepository(path);
        Assert.Equal(1000m, repo.GetSettings().WeeklyGoal);

        repo.SaveSettings(new AppSettings { WeeklyGoal = 750, WorkingDays = WorkDays.Monday | WorkDays.Saturday, CurrencySymbol = "€" });
        var s = new TimeSheetRepository(path).GetSettings();
        Assert.Equal(750m, s.WeeklyGoal);
        Assert.True(s.IsWorkDay(DayOfWeek.Saturday));
        Assert.False(s.IsWorkDay(DayOfWeek.Tuesday));
        Assert.Equal("€", s.CurrencySymbol);
    }

    [Fact]
    public void Known_clients_use_latest_rate()
    {
        var repo = new TimeSheetRepository(Path.Combine(_dir, "c.db"));
        repo.Add(new TimeEntry { Date = new(2026, 1, 1), Hours = 1, Rate = 40, Title = "x", Client = "Acme" });
        repo.Add(new TimeEntry { Date = new(2026, 3, 1), Hours = 1, Rate = 55, Title = "x", Client = "acme " });
        var c = Assert.Single(repo.GetKnownClients());
        Assert.Equal(55m, c.LastRate);
    }
}

public class SchemaUpgradeTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("tsk-upgrade-").FullName;

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        Directory.Delete(_dir, true);
    }

    [Fact]
    public void Database_from_first_release_gets_theme_column_and_keeps_data()
    {
        // Schema exactly as created by the first version (no ThemeMode column).
        string path = Path.Combine(_dir, "old.db");
        using (var conn = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={path}"))
        {
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                CREATE TABLE "Settings" ("Id" INTEGER NOT NULL PRIMARY KEY, "WeeklyGoal" TEXT NOT NULL, "MonthlyGoal" TEXT NOT NULL,
                    "DefaultRate" TEXT NOT NULL, "MaxHoursPerDay" TEXT NOT NULL, "WorkingDays" INTEGER NOT NULL,
                    "CurrencySymbol" TEXT NOT NULL, "OwnerName" TEXT NOT NULL);
                CREATE TABLE "TimeEntries" ("Id" INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT, "Date" TEXT NOT NULL, "StartTime" TEXT NULL,
                    "Hours" TEXT NOT NULL, "Title" TEXT NOT NULL, "Client" TEXT NULL, "Notes" TEXT NULL, "Rate" TEXT NOT NULL, "CreatedAt" TEXT NOT NULL);
                INSERT INTO Settings VALUES (1, '750.0', '3000.0', '55.0', '7.0', 31, '£', 'Old User');
                INSERT INTO TimeEntries (Date, Hours, Title, Rate, CreatedAt) VALUES ('2026-05-01', '2.0', 'Old work', '55.0', '2026-05-01 09:00:00');
                """;
            cmd.ExecuteNonQuery();
        }

        var repo = new TimeSheetRepository(path);
        var s = repo.GetSettings();
        Assert.Equal(750m, s.WeeklyGoal);
        Assert.Equal("Old User", s.OwnerName);
        Assert.Equal(ThemeMode.System, s.ThemeMode);
        Assert.Single(repo.GetEntriesForYear(2026));

        repo.SaveThemeMode(ThemeMode.Dark);
        var reopened = new TimeSheetRepository(path).GetSettings();
        Assert.Equal(ThemeMode.Dark, reopened.ThemeMode);
        Assert.Equal(750m, reopened.WeeklyGoal);
    }
}
