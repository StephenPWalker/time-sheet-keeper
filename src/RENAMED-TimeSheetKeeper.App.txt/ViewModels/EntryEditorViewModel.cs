using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TimeSheetKeeper.Core.Data;
using TimeSheetKeeper.Core.Models;

namespace TimeSheetKeeper.App.ViewModels;

/// <summary>Form for adding or editing a time slot.</summary>
public partial class EntryEditorViewModel : ObservableObject
{
    private readonly TimeEntry _original;
    private readonly bool _isNew;
    private readonly AppSettings _settings;
    private readonly Dictionary<string, decimal> _clientRates;
    private readonly Action<TimeEntry, bool> _save;
    private readonly Action _cancel;

    public EntryEditorViewModel(TimeEntry entry, bool isNew, IReadOnlyList<KnownClient> clients,
        AppSettings settings, Action<TimeEntry, bool> save, Action cancel)
    {
        _original = entry;
        _isNew = isNew;
        _settings = settings;
        _save = save;
        _cancel = cancel;
        _clientRates = clients.ToDictionary(c => c.Name, c => c.LastRate, StringComparer.OrdinalIgnoreCase);
        ClientNames = clients.Select(c => c.Name).ToList();

        _date = entry.Date.ToDateTime(TimeOnly.MinValue);
        _title = entry.Title;
        _client = entry.Client;
        _hasStartTime = entry.StartTime is not null;
        _startTime = (entry.StartTime ?? new TimeOnly(9, 0)).ToTimeSpan();
        int minutes = Duration.ToMinutes(entry.Hours);
        _durationHours = minutes / 60;
        _durationMinutes = minutes % 60;
        _rate = entry.Rate;
        _notes = entry.Notes;
    }

    public string Heading => _isNew ? "New time slot" : "Edit time slot";
    public string SaveText => _isNew ? "Add slot" : "Save changes";
    public IReadOnlyList<string> ClientNames { get; }
    public string CurrencySymbol => _settings.CurrencySymbol;
    public static IReadOnlyList<string> QuickHours { get; } = ["0.5", "1", "2", "3", "4", "8"];

    [ObservableProperty] [NotifyPropertyChangedFor(nameof(Summary))] private DateTime? _date;
    [ObservableProperty] private string _title;
    [ObservableProperty] private string? _client;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(Summary))] private bool _hasStartTime;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(Summary))] private TimeSpan? _startTime;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(Summary))] private decimal? _durationHours;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(Summary))] private decimal? _durationMinutes;

    /// <summary>Total duration in whole minutes.</summary>
    private int TotalMinutes =>
        (int)Math.Round((DurationHours ?? 0) * 60 + (DurationMinutes ?? 0), MidpointRounding.AwayFromZero);

    /// <summary>
    /// Rewrites the boxes as whole hours + minutes, e.g. Hours "1.75" becomes 1h 45m.
    /// Called when the Hours box loses focus and before saving — never while typing,
    /// because the box updates its value on every keystroke.
    /// </summary>
    public void NormaliseDuration()
    {
        decimal h = DurationHours ?? 0, m = DurationMinutes ?? 0;
        if (h == Math.Floor(h) && m == Math.Floor(m) && m is >= 0 and < 60) return;
        int total = Math.Max(0, TotalMinutes);
        DurationHours = total / 60;
        DurationMinutes = total % 60;
    }
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(Summary))] private decimal? _rate;
    [ObservableProperty] private string? _notes;
    [ObservableProperty] private string? _error;

    public string Summary
    {
        get
        {
            decimal h = Duration.FromMinutes(TotalMinutes), r = Rate ?? 0;
            string text = $"{Duration.Format(h)} × {_settings.FormatMoney(r)}/h = {_settings.FormatMoney(Math.Round(h * r, 2))}";
            if (HasStartTime && StartTime is { } st && h > 0)
            {
                var start = TimeOnly.FromTimeSpan(st);
                text += $"   ·   {start:HH\\:mm} – {start.AddMinutes(TotalMinutes):HH\\:mm}";
            }
            return text;
        }
    }

    partial void OnClientChanged(string? value)
    {
        // For new slots, pick up the rate last used for this client.
        if (_isNew && value is not null && _clientRates.TryGetValue(value.Trim(), out var rate))
            Rate = rate;
    }

    [RelayCommand]
    private void SetHours(string hours)
    {
        int total = Duration.ToMinutes(decimal.Parse(hours, CultureInfo.InvariantCulture));
        DurationHours = total / 60;
        DurationMinutes = total % 60;
    }

    [RelayCommand]
    private void Save()
    {
        NormaliseDuration();
        if (string.IsNullOrWhiteSpace(Title)) { Error = "Describe what you did."; return; }
        if (Date is null) { Error = "Pick a date."; return; }
        if (TotalMinutes <= 0 || TotalMinutes > 24 * 60) { Error = "Duration must be between 1 minute and 24 hours."; return; }
        if (Rate is null or < 0) { Error = "Rate can't be negative."; return; }

        var entry = _original.Clone();
        entry.Date = DateOnly.FromDateTime(Date.Value);
        entry.Title = Title.Trim();
        entry.Client = string.IsNullOrWhiteSpace(Client) ? null : Client.Trim();
        entry.StartTime = HasStartTime && StartTime is { } st ? TimeOnly.FromTimeSpan(st) : null;
        entry.Hours = Duration.FromMinutes(TotalMinutes);
        entry.Rate = Rate.Value;
        entry.Notes = string.IsNullOrWhiteSpace(Notes) ? null : Notes.Trim();
        Error = null;
        _save(entry, _isNew);
    }

    [RelayCommand]
    private void Cancel() => _cancel();
}
