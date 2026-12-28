using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TimeSheetKeeper.Core.Data;
using TimeSheetKeeper.Core.Models;
using TimeSheetKeeper.Core.Services;

namespace TimeSheetKeeper.App.ViewModels;

public partial class ExportViewModel : ObservableObject
{
    private readonly TimeSheetRepository _repo;
    private readonly Func<AppSettings> _settings;
    private readonly IFileDialogService _files;
    private readonly SpreadsheetExporter _exporter = new();

    public ExportViewModel(TimeSheetRepository repo, Func<AppSettings> settings, IFileDialogService files)
    {
        _repo = repo;
        _settings = settings;
        _files = files;
        _year = DateTime.Today.Year;
        _monthIndex = DateTime.Today.Month - 1;
    }

    public static IReadOnlyList<string> MonthNames { get; } =
        Enumerable.Range(1, 12).Select(m => CultureInfo.CurrentCulture.DateTimeFormat.GetMonthName(m)).ToList();

    [ObservableProperty] private decimal? _year;
    [ObservableProperty] private int _monthIndex;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasLastExport))] private string? _lastExportPath;
    [ObservableProperty] private string? _status;
    [ObservableProperty] private bool _isError;

    public bool HasLastExport => LastExportPath is not null;

    private int SelectedYear => (int)(Year ?? DateTime.Today.Year);

    [RelayCommand]
    private async Task ExportMonthAsync()
    {
        int year = SelectedYear, month = MonthIndex + 1;
        var entries = _repo.GetEntries(new DateOnly(year, month, 1), DateHelper.EndOfMonth(new DateOnly(year, month, 1)));
        string name = $"Timesheet {year}-{month:00} {MonthNames[MonthIndex]}.xlsx";
        await ExportAsync(name, entries.Count, path => _exporter.ExportMonth(path, year, month, entries, _settings()));
    }

    [RelayCommand]
    private async Task ExportYearAsync()
    {
        int year = SelectedYear;
        var entries = _repo.GetEntriesForYear(year);
        await ExportAsync($"Timesheet {year}.xlsx", entries.Count, path => _exporter.ExportYear(path, year, entries, _settings()));
    }

    private async Task ExportAsync(string suggestedName, int count, Action<string> write)
    {
        try
        {
            var path = await _files.PickSavePathAsync(suggestedName);
            if (path is null) return;
            if (!path.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
                path += ".xlsx";
            await Task.Run(() => write(path));
            LastExportPath = path;
            IsError = false;
            Status = $"Exported {count} time slot(s) to {path}";
        }
        catch (IOException ex)
        {
            IsError = true;
            Status = $"Couldn't write the file. Is it open in another program? ({ex.Message})";
        }
        catch (Exception ex)
        {
            IsError = true;
            Status = $"Export failed: {ex.Message}";
        }
    }

    [RelayCommand]
    private void OpenLastExport()
    {
        if (LastExportPath is null) return;
        try { _files.OpenWithDefaultApp(LastExportPath); }
        catch (Exception ex) { IsError = true; Status = $"Couldn't open the file: {ex.Message}"; }
    }
}
