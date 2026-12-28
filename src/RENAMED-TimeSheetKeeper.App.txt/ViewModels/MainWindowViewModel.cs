using Avalonia;
using CommunityToolkit.Mvvm.ComponentModel;
using TimeSheetKeeper.Core.Data;
using TimeSheetKeeper.Core.Models;

namespace TimeSheetKeeper.App.ViewModels;

public partial class MainWindowViewModel : ObservableObject
{
    private readonly TimeSheetRepository _repo;

    public MainWindowViewModel(TimeSheetRepository repo, IFileDialogService files)
    {
        _repo = repo;
        Settings = repo.GetSettings();
        Calendar = new CalendarViewModel(repo, () => Settings);
        Planner = new PlannerViewModel(repo, () => Settings);
        Goals = new SettingsViewModel(repo, () => Settings, OnSettingsSaved, SetThemeMode);
        Export = new ExportViewModel(repo, () => Settings, files);

        ThemeService.Apply(Settings.ThemeMode);
        if (Application.Current is { } app)
            app.ActualThemeVariantChanged += (_, _) => OnThemeChanged();
        Calendar.Load();
    }

    /// <summary>Bound to the header toggle. Switching it picks an explicit Light/Dark theme.</summary>
    public bool IsDarkMode
    {
        get => ThemeService.IsDark;
        set
        {
            if (value != ThemeService.IsDark)
                SetThemeMode(value ? ThemeMode.Dark : ThemeMode.Light);
        }
    }

    /// <summary>Applies and saves the theme immediately (no need to press Save).</summary>
    public void SetThemeMode(ThemeMode mode)
    {
        Settings.ThemeMode = mode;
        _repo.SaveThemeMode(mode);
        ThemeService.Apply(mode);
        Goals.ShowThemeMode(mode);
        OnPropertyChanged(nameof(IsDarkMode));
    }

    private void OnThemeChanged()
    {
        OnPropertyChanged(nameof(IsDarkMode));
        Calendar.Load(); // heat-map colours depend on the theme
    }

    public AppSettings Settings { get; private set; }

    public CalendarViewModel Calendar { get; }
    public PlannerViewModel Planner { get; }
    public SettingsViewModel Goals { get; }
    public ExportViewModel Export { get; }

    public string DatabasePath => _repo.DatabasePath;

    [ObservableProperty]
    private int _selectedTabIndex;

    partial void OnSelectedTabIndexChanged(int value)
    {
        switch (value)
        {
            case 0: Calendar.Load(); break;
            case 1: Planner.Refresh(); break;
            case 2: Goals.LoadFrom(Settings); break;
        }
    }

    private void OnSettingsSaved(AppSettings settings)
    {
        Settings = settings;
        Planner.ResetRate();
    }
}
