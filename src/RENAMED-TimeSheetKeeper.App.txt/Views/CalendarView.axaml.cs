using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Threading;
using TimeSheetKeeper.App.ViewModels;

namespace TimeSheetKeeper.App.Views;

public partial class CalendarView : UserControl
{
    private CalendarViewModel? _vm;

    public CalendarView() => InitializeComponent();

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_vm is not null) _vm.PropertyChanged -= OnVmPropertyChanged;
        _vm = DataContext as CalendarViewModel;
        if (_vm is not null) _vm.PropertyChanged += OnVmPropertyChanged;
    }

    private void OnDurationLostFocus(object? sender, Avalonia.Interactivity.RoutedEventArgs e) =>
        _vm?.Editor?.NormaliseDuration();

    // Put the cursor in "What did you do?" whenever the editor opens.
    private void OnVmPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(CalendarViewModel.Editor) && _vm?.Editor is not null)
            Dispatcher.UIThread.Post(() => TitleBox.Focus(), DispatcherPriority.Loaded);
    }
}
