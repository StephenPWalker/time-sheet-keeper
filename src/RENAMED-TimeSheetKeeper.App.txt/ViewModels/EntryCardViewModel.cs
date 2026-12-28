using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TimeSheetKeeper.Core.Models;

namespace TimeSheetKeeper.App.ViewModels;

/// <summary>Read-only card for one time slot.</summary>
public partial class EntryCardViewModel : ObservableObject
{
    public EntryCardViewModel(TimeEntry entry, AppSettings s,
        Action<TimeEntry> edit, Action<TimeEntry> delete, Action<TimeEntry> duplicate)
    {
        Entry = entry;
        HoursText = Duration.Format(entry.Hours);
        RateText = $"{s.FormatMoney(entry.Rate)}/h";
        AmountText = s.FormatMoney(entry.Amount);
        TimeText = entry.StartTime is { } st ? $"{st:HH\\:mm} – {entry.EndTime:HH\\:mm}" : "";
        EditCommand = new RelayCommand(() => edit(entry));
        DeleteCommand = new RelayCommand(() =>
        {
            // Two-step delete: first click asks for confirmation.
            if (IsConfirmingDelete) delete(entry);
            else IsConfirmingDelete = true;
        });
        DuplicateCommand = new RelayCommand(() => duplicate(entry));
    }

    public TimeEntry Entry { get; }
    public string Title => Entry.Title;
    public string? Client => string.IsNullOrWhiteSpace(Entry.Client) ? null : Entry.Client;
    public string? Notes => string.IsNullOrWhiteSpace(Entry.Notes) ? null : Entry.Notes;
    public bool HasClient => Client is not null;
    public bool HasNotes => Notes is not null;
    public bool HasTime => TimeText.Length > 0;
    public string HoursText { get; }
    public string RateText { get; }
    public string AmountText { get; }
    public string TimeText { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DeleteText))]
    private bool _isConfirmingDelete;

    public string DeleteText => IsConfirmingDelete ? "Confirm delete" : "Delete";

    public IRelayCommand EditCommand { get; }
    public IRelayCommand DeleteCommand { get; }
    public IRelayCommand DuplicateCommand { get; }
}
