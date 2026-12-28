using ClosedXML.Excel;
using TimeSheetKeeper.Core.Models;
using TimeSheetKeeper.Core.Services;

namespace TimeSheetKeeper.Tests;

public class SpreadsheetExporterTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("tsk-export-").FullName;
    private readonly AppSettings _settings = new() { MonthlyGoal = 2000, WeeklyGoal = 500, CurrencySymbol = "£", OwnerName = "Test User" };

    public void Dispose() => Directory.Delete(_dir, true);

    private static List<TimeEntry> SampleEntries() =>
    [
        new() { Id = 1, Date = new(2026, 3, 2), StartTime = new(9, 0), Hours = 3, Rate = 50, Title = "Design", Client = "Acme" },
        new() { Id = 2, Date = new(2026, 3, 2), Hours = 1.5m, Rate = 40, Title = "Emails", Notes = "Follow-ups" },
        new() { Id = 3, Date = new(2026, 3, 10), Hours = 2, Rate = 50, Title = "Build", Client = "Acme" },
        new() { Id = 4, Date = new(2026, 5, 4), Hours = 4, Rate = 60, Title = "Audit", Client = "Beta Ltd" },
    ];

    [Fact]
    public void Month_export_contains_entries_and_correct_totals()
    {
        string path = Path.Combine(_dir, "month.xlsx");
        new SpreadsheetExporter().ExportMonth(path, 2026, 3, SampleEntries(), _settings);

        using var wb = new XLWorkbook(path);
        var ws = Assert.Single(wb.Worksheets);
        Assert.Equal("Mar 2026", ws.Name);
        Assert.Contains("March 2026", ws.Cell(1, 1).GetString());

        Assert.Equal(6.5, ws.Cell("B4").Value.GetNumber());       // hours
        Assert.Equal(310.0, ws.Cell("B5").Value.GetNumber());     // 150 + 60 + 100
        Assert.Equal(0.155, ws.Cell("B7").Value.GetNumber(), 3);  // of £2000 goal

        // Entry table: header at row 10, sorted (timed entry first on 2 Mar).
        Assert.Equal("Date", ws.Cell(10, 1).GetString());
        Assert.Equal("Design", ws.Cell(11, 7).GetString());
        Assert.Equal(new TimeSpan(12, 0, 0), ws.Cell(11, 5).Value.GetTimeSpan());
        Assert.Equal(150.0, ws.Cell(11, 10).Value.GetNumber());
        // Totals row right after the 3 entries uses plain SUM (works in LibreOffice too).
        Assert.Equal("Total", ws.Cell(14, 1).GetString());
        Assert.Equal("SUM($F$11:$F$13)", ws.Cell(14, 6).FormulaA1);
        Assert.Equal(310.0, ws.Cell(14, 10).Value.GetNumber());
        Assert.True(ws.AutoFilter.IsEnabled);
        Assert.Contains("£", ws.Cell(11, 10).Style.NumberFormat.Format);

        // Client breakdown: Acme earned 250.
        var acme = ws.CellsUsed().First(c => c.GetString() == "Acme" && c.Address.RowNumber > 14);
        Assert.Equal(250.0, acme.CellRight(2).Value.GetNumber());

        // Weekly breakdown: week of 2 Mar earned 210, week of 9 Mar earned 100.
        var week = ws.CellsUsed().First(c => c.Address.RowNumber > 14 && c.Address.ColumnNumber == 1
                                             && c.DataType == XLDataType.DateTime && c.GetDateTime() == new DateTime(2026, 3, 2));
        Assert.Equal(210.0, week.CellRight(2).Value.GetNumber());
        Assert.Equal(100.0, week.CellBelow().CellRight(2).Value.GetNumber());
    }

    [Fact]
    public void Year_export_has_summary_all_entries_and_month_sheets()
    {
        string path = Path.Combine(_dir, "year.xlsx");
        new SpreadsheetExporter().ExportYear(path, 2026, SampleEntries(), _settings);

        using var wb = new XLWorkbook(path);
        Assert.Equal(["2026 Summary", "All Entries", "Mar 2026", "May 2026"], wb.Worksheets.Select(w => w.Name));

        var summary = wb.Worksheet("2026 Summary");
        // Row 5 = January ... row 7 = March, row 9 = May, row 17 = totals.
        Assert.Equal("March", summary.Cell(7, 1).GetString());
        Assert.Equal(310.0, summary.Cell(7, 3).Value.GetNumber());
        Assert.Equal(240.0, summary.Cell(9, 3).Value.GetNumber());
        Assert.Equal(0.0, summary.Cell(5, 3).Value.GetNumber());
        Assert.Equal(550.0, summary.Cell(17, 3).Value.GetNumber());
        Assert.Equal(10.5, summary.Cell(17, 2).Value.GetNumber());
        Assert.Equal(4.0, summary.Cell(17, 6).Value.GetNumber());
    }

    [Fact]
    public void Empty_month_exports_without_error()
    {
        string path = Path.Combine(_dir, "empty.xlsx");
        new SpreadsheetExporter().ExportMonth(path, 2026, 1, [], _settings);
        using var wb = new XLWorkbook(path);
        Assert.Equal(0.0, wb.Worksheet(1).Cell("B5").Value.GetNumber());
    }

    [Fact]
    public void Empty_year_exports_without_error()
    {
        string path = Path.Combine(_dir, "empty-year.xlsx");
        new SpreadsheetExporter().ExportYear(path, 2026, [], _settings);
        using var wb = new XLWorkbook(path);
        Assert.Equal(0.0, wb.Worksheet("2026 Summary").Cell(17, 3).Value.GetNumber());
    }
}
