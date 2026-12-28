using System.Globalization;
using ClosedXML.Excel;
using TimeSheetKeeper.Core.Models;

namespace TimeSheetKeeper.Core.Services;

/// <summary>Writes formatted .xlsx timesheets. Totals are live Excel formulas.</summary>
public class SpreadsheetExporter
{
    private static readonly XLColor HeaderFill = XLColor.FromHtml("#2F5D8A");
    private static readonly XLColor TitleColor = XLColor.FromHtml("#1F3B57");
    private static readonly XLColor LabelFill = XLColor.FromHtml("#E8EEF5");
    private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

    // Entry table columns.
    private const int ColDate = 1, ColDay = 2, ColWeek = 3, ColStart = 4, ColEnd = 5, ColHours = 6,
        ColTask = 7, ColClient = 8, ColRate = 9, ColAmount = 10, ColNotes = 11;
    private static readonly string[] EntryHeaders =
        ["Date", "Day", "Week of", "Start", "End", "Hours", "Task", "Client / Project", "Rate", "Amount", "Notes"];

    private const string DateFormat = "dd mmm yyyy";
    private const string TimeFormat = "hh:mm";
    private const string HoursFormat = "0.00";

    public void ExportMonth(string path, int year, int month, IEnumerable<TimeEntry> entries, AppSettings settings)
    {
        using var wb = new XLWorkbook();
        var list = entries.Where(e => e.Date.Year == year && e.Date.Month == month).ToList();
        WriteMonthSheet(wb, year, month, list, settings);
        wb.SaveAs(path);
    }

    public void ExportYear(string path, int year, IEnumerable<TimeEntry> entries, AppSettings settings)
    {
        using var wb = new XLWorkbook();
        var list = Sorted(entries.Where(e => e.Date.Year == year)).ToList();

        var summary = wb.AddWorksheet($"{year} Summary");
        var all = wb.AddWorksheet("All Entries");
        int allLastRow = WriteEntryTable(all, 1, list, settings);
        FinishEntrySheet(all, 1, settings);

        WriteYearSummary(summary, year, list, settings, allLastRow);

        for (int m = 1; m <= 12; m++)
        {
            var monthEntries = list.Where(e => e.Date.Month == m).ToList();
            if (monthEntries.Count > 0)
                WriteMonthSheet(wb, year, m, monthEntries, settings);
        }

        summary.SetTabActive();
        wb.SaveAs(path);
    }

    private void WriteMonthSheet(XLWorkbook wb, int year, int month, List<TimeEntry> entries, AppSettings s)
    {
        string monthName = new DateTime(year, month, 1).ToString("MMMM yyyy", Culture);
        var ws = wb.AddWorksheet(new DateTime(year, month, 1).ToString("MMM yyyy", Culture));
        string money = MoneyFormat(s);

        WriteTitle(ws, $"Timesheet — {monthName}", s, lastCol: ColNotes);

        // Summary block (rows 4-8); values filled in after the table so formulas can reference it.
        const int tableHeaderRow = 10;
        string[] labels = ["Total hours", "Total earned", "Monthly goal", "Goal progress", "Average rate"];
        for (int i = 0; i < labels.Length; i++)
            Label(ws.Cell(4 + i, 1), labels[i]);
        ws.Range(4, 1, 8, 1).Style.Fill.BackgroundColor = LabelFill;

        int lastRow = WriteEntryTable(ws, tableHeaderRow, Sorted(entries).ToList(), s);
        int first = tableHeaderRow + 1;
        string hoursRange = Range(ColHours, first, lastRow);
        string amountRange = Range(ColAmount, first, lastRow);

        SetSummary(ws.Cell(4, 2), entries.Count == 0 ? "0" : $"SUM({hoursRange})", HoursFormat);
        SetSummary(ws.Cell(5, 2), entries.Count == 0 ? "0" : $"SUM({amountRange})", money);
        ws.Cell(6, 2).Value = (double)s.MonthlyGoal;
        ws.Cell(6, 2).Style.NumberFormat.Format = money;
        SetSummary(ws.Cell(7, 2), "IF(B6>0,B5/B6,0)", "0%");
        SetSummary(ws.Cell(8, 2), "IF(B4>0,B5/B4,0)", money + "\"/h\"");
        ws.Range(4, 2, 8, 2).Style.Font.Bold = true;
        ws.Range(4, 2, 8, 2).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
        ws.Range(4, 1, 8, 2).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;

        // Weekly and client breakdowns below the table (below the totals row).
        if (entries.Count > 0)
        {
            int row = lastRow + 4;
            SectionTitle(ws, row - 1, 1, "By week");
            SectionTitle(ws, row - 1, ColTask, "By client / project");
            WriteWeeklyBreakdown(ws, row, 1, year, month, first, lastRow, s);
            WriteClientBreakdown(ws, row, ColTask, entries, first, lastRow, s);
        }

        FinishEntrySheet(ws, tableHeaderRow, s);
    }

    private static void WriteWeeklyBreakdown(IXLWorksheet ws, int row, int col, int year, int month, int first, int last, AppSettings s)
    {
        string money = MoneyFormat(s);
        SectionHeader(ws, row, col, ["Week of", "Hours", "Earned", "Weekly goal", "Progress"]);
        var monthStart = new DateOnly(year, month, 1);
        var weekStarts = DateHelper.Range(monthStart, DateHelper.EndOfMonth(monthStart))
            .Select(DateHelper.StartOfWeek).Distinct().ToList();

        string weekCol = Range(ColWeek, first, last);
        int r = row + 1;
        foreach (var w in weekStarts)
        {
            ws.Cell(r, col).Value = w.ToDateTime(TimeOnly.MinValue);
            ws.Cell(r, col).Style.NumberFormat.Format = DateFormat;
            string key = ws.Cell(r, col).Address.ToStringRelative();
            ws.Cell(r, col + 1).FormulaA1 = $"SUMIFS({Range(ColHours, first, last)},{weekCol},{key})";
            ws.Cell(r, col + 1).Style.NumberFormat.Format = HoursFormat;
            ws.Cell(r, col + 2).FormulaA1 = $"SUMIFS({Range(ColAmount, first, last)},{weekCol},{key})";
            ws.Cell(r, col + 2).Style.NumberFormat.Format = money;
            ws.Cell(r, col + 3).Value = (double)s.WeeklyGoal;
            ws.Cell(r, col + 3).Style.NumberFormat.Format = money;
            string earned = ws.Cell(r, col + 2).Address.ToStringRelative();
            string goal = ws.Cell(r, col + 3).Address.ToStringRelative();
            ws.Cell(r, col + 4).FormulaA1 = $"IF({goal}>0,{earned}/{goal},0)";
            ws.Cell(r, col + 4).Style.NumberFormat.Format = "0%";
            r++;
        }

        var progress = ws.Range(row + 1, col + 4, r - 1, col + 4);
        progress.AddConditionalFormat().DataBar(XLColor.FromHtml("#63BE7B"), showBarOnly: false)
            .LowestValue().Maximum(XLCFContentType.Number, 1);
        ws.Range(row, col, r - 1, col + 4).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        ws.Range(row, col, r - 1, col + 4).Style.Border.InsideBorder = XLBorderStyleValues.Hair;
    }

    private static void WriteClientBreakdown(IXLWorksheet ws, int row, int col, List<TimeEntry> entries, int first, int last, AppSettings s)
    {
        string money = MoneyFormat(s);
        SectionHeader(ws, row, col, ["Client / Project", "Hours", "Earned", "Avg rate", "Share"]);
        var clients = entries
            .Select(e => e.Client?.Trim() ?? "")
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(c => c, StringComparer.OrdinalIgnoreCase)
            .ToList();

        string clientCol = Range(ColClient, first, last);
        string totalAmount = $"SUM({Range(ColAmount, first, last)})";
        int r = row + 1;
        foreach (var c in clients)
        {
            ws.Cell(r, col).Value = c == "" ? "(No client)" : c;
            // Empty client needs the "=" criterion to match blanks.
            string crit = c == "" ? "\"=\"" : $"\"{c.Replace("\"", "\"\"")}\"";
            ws.Cell(r, col + 1).FormulaA1 = $"SUMIFS({Range(ColHours, first, last)},{clientCol},{crit})";
            ws.Cell(r, col + 1).Style.NumberFormat.Format = HoursFormat;
            ws.Cell(r, col + 2).FormulaA1 = $"SUMIFS({Range(ColAmount, first, last)},{clientCol},{crit})";
            ws.Cell(r, col + 2).Style.NumberFormat.Format = money;
            string h = ws.Cell(r, col + 1).Address.ToStringRelative();
            string a = ws.Cell(r, col + 2).Address.ToStringRelative();
            ws.Cell(r, col + 3).FormulaA1 = $"IF({h}>0,{a}/{h},0)";
            ws.Cell(r, col + 3).Style.NumberFormat.Format = money;
            ws.Cell(r, col + 4).FormulaA1 = $"IF({totalAmount}>0,{a}/{totalAmount},0)";
            ws.Cell(r, col + 4).Style.NumberFormat.Format = "0%";
            r++;
        }
        ws.Range(row, col, r - 1, col + 4).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        ws.Range(row, col, r - 1, col + 4).Style.Border.InsideBorder = XLBorderStyleValues.Hair;
    }

    private static void WriteYearSummary(IXLWorksheet ws, int year, List<TimeEntry> entries, AppSettings s, int allLastRow)
    {
        string money = MoneyFormat(s);
        WriteTitle(ws, $"Timesheet — {year} Year Summary", s, lastCol: 7);

        const int headerRow = 4;
        SectionHeader(ws, headerRow, 1, ["Month", "Hours", "Earned", "Monthly goal", "Progress", "Entries", "Avg rate"]);

        const string sheet = "'All Entries'!";
        string dates = sheet + Range(ColDate, 2, Math.Max(2, allLastRow));
        string hours = sheet + Range(ColHours, 2, Math.Max(2, allLastRow));
        string amounts = sheet + Range(ColAmount, 2, Math.Max(2, allLastRow));

        for (int m = 1; m <= 12; m++)
        {
            int r = headerRow + m;
            var start = new DateTime(year, m, 1);
            ws.Cell(r, 1).Value = start.ToString("MMMM", Culture);
            string crit = $"{dates},\">=\"&DATE({year},{m},1),{dates},\"<\"&DATE({year},{m},1)+{DateTime.DaysInMonth(year, m)}";
            if (entries.Count > 0)
            {
                ws.Cell(r, 2).FormulaA1 = $"SUMIFS({hours},{crit})";
                ws.Cell(r, 3).FormulaA1 = $"SUMIFS({amounts},{crit})";
                ws.Cell(r, 6).FormulaA1 = $"COUNTIFS({crit})";
            }
            else
            {
                ws.Cell(r, 2).Value = 0;
                ws.Cell(r, 3).Value = 0;
                ws.Cell(r, 6).Value = 0;
            }
            ws.Cell(r, 4).Value = (double)s.MonthlyGoal;
            ws.Cell(r, 5).FormulaA1 = $"IF(D{r}>0,C{r}/D{r},0)";
            ws.Cell(r, 7).FormulaA1 = $"IF(B{r}>0,C{r}/B{r},0)";
        }

        int firstM = headerRow + 1, lastM = headerRow + 12, total = lastM + 1;
        ws.Cell(total, 1).Value = "Total";
        ws.Cell(total, 2).FormulaA1 = $"SUM(B{firstM}:B{lastM})";
        ws.Cell(total, 3).FormulaA1 = $"SUM(C{firstM}:C{lastM})";
        ws.Cell(total, 4).FormulaA1 = $"SUM(D{firstM}:D{lastM})";
        ws.Cell(total, 5).FormulaA1 = $"IF(D{total}>0,C{total}/D{total},0)";
        ws.Cell(total, 6).FormulaA1 = $"SUM(F{firstM}:F{lastM})";
        ws.Cell(total, 7).FormulaA1 = $"IF(B{total}>0,C{total}/B{total},0)";

        ws.Range(firstM, 2, total, 2).Style.NumberFormat.Format = HoursFormat;
        ws.Range(firstM, 3, total, 4).Style.NumberFormat.Format = money;
        ws.Range(firstM, 5, total, 5).Style.NumberFormat.Format = "0%";
        ws.Range(firstM, 7, total, 7).Style.NumberFormat.Format = money + "\"/h\"";

        var totalRow = ws.Range(total, 1, total, 7);
        totalRow.Style.Font.Bold = true;
        totalRow.Style.Fill.BackgroundColor = LabelFill;
        totalRow.Style.Border.TopBorder = XLBorderStyleValues.Double;

        for (int r = firstM; r <= lastM; r += 2)
            ws.Range(r, 1, r, 7).Style.Fill.BackgroundColor = XLColor.FromHtml("#F6F8FB");

        ws.Range(firstM, 5, lastM, 5).AddConditionalFormat()
            .DataBar(XLColor.FromHtml("#63BE7B"), showBarOnly: false)
            .LowestValue().Maximum(XLCFContentType.Number, 1);
        ws.Range(firstM, 3, lastM, 3).AddConditionalFormat().ColorScale()
            .LowestValue(XLColor.White).HighestValue(XLColor.FromHtml("#9BC2E6"));
        ws.Range(headerRow, 1, total, 7).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;

        // Client breakdown for the year.
        int clientRow = total + 3;
        ws.Cell(clientRow - 1, 1).Value = "By client / project";
        ws.Cell(clientRow - 1, 1).Style.Font.Bold = true;
        ws.Cell(clientRow - 1, 1).Style.Font.FontColor = TitleColor;
        SectionHeader(ws, clientRow, 1, ["Client / Project", "Hours", "Earned", "Avg rate", "Share", "Entries"]);
        var insights = GoalPlanner.GetClientInsights(entries).OrderByDescending(c => c.Earned).ToList();
        decimal grand = insights.Sum(c => c.Earned);
        int cr = clientRow + 1;
        foreach (var c in insights)
        {
            ws.Cell(cr, 1).Value = c.Client;
            ws.Cell(cr, 2).Value = (double)c.Hours;
            ws.Cell(cr, 3).Value = (double)c.Earned;
            ws.Cell(cr, 4).Value = (double)c.EffectiveRate;
            ws.Cell(cr, 5).Value = grand == 0 ? 0 : (double)(c.Earned / grand);
            ws.Cell(cr, 6).Value = c.Entries;
            cr++;
        }
        if (insights.Count == 0)
            ws.Cell(cr++, 1).Value = "No time recorded this year.";
        ws.Range(clientRow + 1, 2, cr, 2).Style.NumberFormat.Format = HoursFormat;
        ws.Range(clientRow + 1, 3, cr, 4).Style.NumberFormat.Format = money;
        ws.Range(clientRow + 1, 5, cr, 5).Style.NumberFormat.Format = "0%";
        ws.Range(clientRow, 1, cr - 1, 6).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;

        ws.Columns(1, 7).AdjustToContents();
        ws.Column(1).Width = Math.Max(ws.Column(1).Width, 18);
        for (int c = 2; c <= 7; c++)
            ws.Column(c).Width = Math.Max(ws.Column(c).Width, 13);
        ws.SheetView.FreezeRows(headerRow);
        ws.PageSetup.PageOrientation = XLPageOrientation.Portrait;
        ws.PageSetup.FitToPages(1, 0);
    }

    /// <summary>Writes the header row and entries; returns the last data row (header row if empty).</summary>
    private static int WriteEntryTable(IXLWorksheet ws, int headerRow, List<TimeEntry> entries, AppSettings s)
    {
        string money = MoneyFormat(s);
        for (int i = 0; i < EntryHeaders.Length; i++)
            ws.Cell(headerRow, i + 1).Value = EntryHeaders[i];

        int r = headerRow + 1;
        foreach (var e in entries)
        {
            ws.Cell(r, ColDate).Value = e.Date.ToDateTime(TimeOnly.MinValue);
            ws.Cell(r, ColDay).Value = e.Date.ToString("ddd", Culture);
            ws.Cell(r, ColWeek).Value = DateHelper.StartOfWeek(e.Date).ToDateTime(TimeOnly.MinValue);
            if (e.StartTime is { } st)
            {
                ws.Cell(r, ColStart).Value = st.ToTimeSpan();
                ws.Cell(r, ColEnd).Value = e.EndTime!.Value.ToTimeSpan();
            }
            ws.Cell(r, ColHours).Value = (double)e.Hours;
            ws.Cell(r, ColTask).Value = e.Title;
            ws.Cell(r, ColClient).Value = e.Client?.Trim() ?? "";
            ws.Cell(r, ColRate).Value = (double)e.Rate;
            ws.Cell(r, ColAmount).FormulaA1 = $"ROUND({Addr(ColHours, r)}*{Addr(ColRate, r)},2)";
            ws.Cell(r, ColNotes).Value = e.Notes ?? "";
            r++;
        }
        int last = r - 1;

        var header = ws.Range(headerRow, 1, headerRow, EntryHeaders.Length);
        if (entries.Count == 0)
        {
            StyleHeader(header);
            ws.Cell(headerRow + 1, 1).Value = "No time recorded for this period.";
            ws.Cell(headerRow + 1, 1).Style.Font.Italic = true;
            return headerRow;
        }

        StyleHeader(header);
        // Plain autofilter + explicit formatting renders the same in Excel and LibreOffice
        // (table themes and structured-reference totals don't).
        ws.Range(headerRow, 1, last, EntryHeaders.Length).SetAutoFilter();
        for (int row = headerRow + 2; row <= last; row += 2)
            ws.Range(row, 1, row, EntryHeaders.Length).Style.Fill.BackgroundColor = XLColor.FromHtml("#F6F8FB");
        var body = ws.Range(headerRow, 1, last, EntryHeaders.Length);
        body.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        body.Style.Border.InsideBorder = XLBorderStyleValues.Hair;
        body.Style.Border.InsideBorderColor = XLColor.FromHtml("#D0D7E1");

        int total = last + 1;
        ws.Cell(total, ColDate).Value = "Total";
        ws.Cell(total, ColHours).FormulaA1 = $"SUM({Range(ColHours, headerRow + 1, last)})";
        ws.Cell(total, ColAmount).FormulaA1 = $"SUM({Range(ColAmount, headerRow + 1, last)})";
        var totalRow = ws.Range(total, 1, total, EntryHeaders.Length);
        totalRow.Style.Fill.BackgroundColor = LabelFill;
        totalRow.Style.Border.TopBorder = XLBorderStyleValues.Double;
        totalRow.Style.Border.BottomBorder = XLBorderStyleValues.Thin;

        ws.Range(headerRow + 1, ColDate, last + 1, ColDate).Style.NumberFormat.Format = DateFormat;
        ws.Range(headerRow + 1, ColWeek, last, ColWeek).Style.NumberFormat.Format = DateFormat;
        ws.Range(headerRow + 1, ColStart, last, ColEnd).Style.NumberFormat.Format = TimeFormat;
        ws.Range(headerRow + 1, ColHours, last + 1, ColHours).Style.NumberFormat.Format = HoursFormat;
        ws.Range(headerRow + 1, ColRate, last + 1, ColAmount).Style.NumberFormat.Format = money;
        ws.Range(headerRow + 1, ColNotes, last, ColNotes).Style.Alignment.WrapText = true;
        ws.Range(headerRow + 1, 1, last, EntryHeaders.Length).Style.Alignment.Vertical = XLAlignmentVerticalValues.Top;
        ws.Range(last + 1, 1, last + 1, EntryHeaders.Length).Style.Font.Bold = true;
        return last;
    }

    private static void FinishEntrySheet(IXLWorksheet ws, int headerRow, AppSettings s)
    {
        ws.Columns().AdjustToContents();
        ws.Column(ColDate).Width = Math.Max(ws.Column(ColDate).Width, 13);
        ws.Column(ColWeek).Width = Math.Max(ws.Column(ColWeek).Width, 13);
        ws.Column(ColTask).Width = Math.Clamp(ws.Column(ColTask).Width, 18, 45);
        ws.Column(ColClient).Width = Math.Clamp(ws.Column(ColClient).Width, 16, 30);
        ws.Column(ColNotes).Width = Math.Clamp(ws.Column(ColNotes).Width, 20, 50);
        if (headerRow == 1)
            ws.Column(1).Width = Math.Max(ws.Column(1).Width, 13);

        ws.SheetView.FreezeRows(headerRow);
        ws.PageSetup.PageOrientation = XLPageOrientation.Landscape;
        ws.PageSetup.FitToPages(1, 0);
        ws.PageSetup.SetRowsToRepeatAtTop(headerRow, headerRow);
        ws.PageSetup.PrintAreas.Add(1, 1, ws.LastRowUsed()?.RowNumber() ?? headerRow, ColNotes);
        ws.PageSetup.Footer.Center.AddText("Page ");
        ws.PageSetup.Footer.Center.AddText(XLHFPredefinedText.PageNumber);
        ws.PageSetup.Footer.Center.AddText(" of ");
        ws.PageSetup.Footer.Center.AddText(XLHFPredefinedText.NumberOfPages);
        if (!string.IsNullOrWhiteSpace(s.OwnerName))
            ws.PageSetup.Header.Left.AddText(s.OwnerName);
    }

    private static void WriteTitle(IXLWorksheet ws, string title, AppSettings s, int lastCol)
    {
        var t = ws.Cell(1, 1);
        t.Value = title;
        t.Style.Font.FontSize = 16;
        t.Style.Font.Bold = true;
        t.Style.Font.FontColor = TitleColor;
        ws.Range(1, 1, 1, lastCol).Merge();
        ws.Row(1).Height = 24;

        string sub = string.IsNullOrWhiteSpace(s.OwnerName) ? "" : $"{s.OwnerName}  •  ";
        ws.Cell(2, 1).Value = $"{sub}Generated {DateTime.Now.ToString("dd MMM yyyy HH:mm", Culture)}";
        ws.Cell(2, 1).Style.Font.FontColor = XLColor.Gray;
        ws.Cell(2, 1).Style.Font.Italic = true;
        ws.Range(2, 1, 2, lastCol).Merge();
    }

    private static void SectionTitle(IXLWorksheet ws, int row, int col, string text)
    {
        ws.Cell(row, col).Value = text;
        ws.Cell(row, col).Style.Font.Bold = true;
        ws.Cell(row, col).Style.Font.FontColor = TitleColor;
    }

    private static void SectionHeader(IXLWorksheet ws, int row, int col, string[] headers)
    {
        for (int i = 0; i < headers.Length; i++)
            ws.Cell(row, col + i).Value = headers[i];
        StyleHeader(ws.Range(row, col, row, col + headers.Length - 1));
    }

    private static void StyleHeader(IXLRange range)
    {
        range.Style.Font.Bold = true;
        range.Style.Font.FontColor = XLColor.White;
        range.Style.Fill.BackgroundColor = HeaderFill;
        range.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
    }

    private static void Label(IXLCell cell, string text)
    {
        cell.Value = text;
        cell.Style.Font.Bold = true;
    }

    private static void SetSummary(IXLCell cell, string formula, string format)
    {
        cell.FormulaA1 = formula;
        cell.Style.NumberFormat.Format = format;
    }

    private static IEnumerable<TimeEntry> Sorted(IEnumerable<TimeEntry> entries) =>
        entries.OrderBy(e => e.Date).ThenBy(e => e.StartTime ?? TimeOnly.MaxValue).ThenBy(e => e.Id);

    private static string Addr(int col, int row) => XLHelper.GetColumnLetterFromNumber(col) + row;

    private static string Range(int col, int first, int last)
    {
        string c = XLHelper.GetColumnLetterFromNumber(col);
        return $"${c}${first}:${c}${Math.Max(first, last)}";
    }

    /// <summary>Excel number format with the currency symbol quoted, e.g. "£"#,##0.00.</summary>
    public static string MoneyFormat(AppSettings s)
    {
        string sym = string.IsNullOrEmpty(s.CurrencySymbol) ? "" : $"\"{s.CurrencySymbol.Replace("\"", "")}\"";
        return $"{sym}#,##0.00";
    }
}
