using ClosedXML.Excel;
using TimeSheetKeeper.Core.Data;
using TimeSheetKeeper.Core.Models;
using TimeSheetKeeper.Core.Services;

namespace TimeSheetKeeper.Tests;

public class DurationTests
{
    private static readonly decimal OneHourForty = Duration.FromMinutes(100);

    [Theory]
    [InlineData(100, "1h 40m")]
    [InlineData(180, "3h")]
    [InlineData(45, "45m")]
    [InlineData(0, "0m")]
    [InlineData(1439, "23h 59m")]
    public void Formats_hours_and_minutes(int minutes, string expected) =>
        Assert.Equal(expected, Duration.Format(Duration.FromMinutes(minutes)));

    [Theory]
    [InlineData("09:00", "10:40", 100)]
    [InlineData("22:00", "02:00", 240)]   // past midnight
    [InlineData("23:59", "00:00", 1)]
    [InlineData("09:00", "09:00", 0)]
    public void Works_out_minutes_between_from_and_to(string from, string to, int expected) =>
        Assert.Equal(expected, Duration.MinutesBetween(TimeOnly.Parse(from), TimeOnly.Parse(to)));

    [Fact]
    public void Sums_of_thirds_of_an_hour_format_cleanly()
    {
        // 3 × 1h 40m = 5h exactly, despite 100/60 being a repeating decimal.
        Assert.Equal("5h", Duration.Format(OneHourForty * 3));
    }

    [Fact]
    public void One_hour_forty_entry_has_exact_end_time_and_amount()
    {
        var e = new TimeEntry { Date = new(2026, 3, 2), StartTime = new(9, 0), Hours = OneHourForty, Rate = 45 };
        Assert.Equal(new TimeOnly(10, 40), e.EndTime);
        Assert.Equal(75.00m, e.Amount);   // 1⅔ h × 45
    }

    [Fact]
    public void Odd_minutes_round_trip_through_database()
    {
        var dir = Directory.CreateTempSubdirectory("tsk-dur-").FullName;
        try
        {
            var repo = new TimeSheetRepository(Path.Combine(dir, "d.db"));
            repo.Add(new TimeEntry { Date = new(2026, 3, 2), StartTime = new(9, 7), Hours = Duration.FromMinutes(97), Rate = 60, Title = "x" });
            var e = repo.GetEntries(new(2026, 3, 2), new(2026, 3, 2)).Single();
            Assert.Equal(97, Duration.ToMinutes(e.Hours));
            Assert.Equal(new TimeOnly(10, 44), e.EndTime);
            Assert.Equal(97.00m, e.Amount);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void Export_shows_exact_end_time_and_amount_for_minutes()
    {
        var dir = Directory.CreateTempSubdirectory("tsk-durx-").FullName;
        try
        {
            string path = Path.Combine(dir, "m.xlsx");
            var entries = new[] { new TimeEntry { Id = 1, Date = new(2026, 3, 2), StartTime = new(9, 0), Hours = OneHourForty, Rate = 45, Title = "t" } };
            new SpreadsheetExporter().ExportMonth(path, 2026, 3, entries, new AppSettings());
            using var wb = new XLWorkbook(path);
            var ws = wb.Worksheet(1);
            Assert.Equal(new TimeSpan(10, 40, 0), ws.Cell(11, 5).Value.GetTimeSpan());
            Assert.Equal(1.67, ws.Cell(11, 6).Value.GetNumber(), 2);
            Assert.Equal(75.0, ws.Cell(11, 10).Value.GetNumber());
        }
        finally { Directory.Delete(dir, true); }
    }
}
