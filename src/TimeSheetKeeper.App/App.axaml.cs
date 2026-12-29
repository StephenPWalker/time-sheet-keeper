using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using TimeSheetKeeper.App.ViewModels;
using TimeSheetKeeper.App.Views;
using TimeSheetKeeper.Core.Data;

namespace TimeSheetKeeper.App;

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            // TIMESHEET_DB lets you point the app at a different database file (handy for testing).
            string dbPath = Environment.GetEnvironmentVariable("TIMESHEET_DB") is { Length: > 0 } p
                ? p
                : TimeSheetRepository.DefaultDatabasePath;
            var repo = new TimeSheetRepository(dbPath);
            var window = new MainWindow();
            window.DataContext = new MainWindowViewModel(repo, new FileDialogService(window));
            desktop.MainWindow = window;
        }
        base.OnFrameworkInitializationCompleted();
    }
}
