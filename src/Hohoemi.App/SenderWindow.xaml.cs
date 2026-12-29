using System.Windows;
using Hohoemi.Core;

namespace Hohoemi.App;

public partial class SenderWindow : Window
{
    private readonly History _history;
    private HistoryWindow? _historyWindow;

    public SenderWindow(SenderViewModel viewModel, History history)
    {
        InitializeComponent();
        DataContext = viewModel;
        _history = history;
    }

    private void HistoryClick(object sender, RoutedEventArgs e)
    {
        if (_historyWindow is null)
        {
            _historyWindow = new HistoryWindow(_history) { Owner = this };
            _historyWindow.Closed += (_, _) => _historyWindow = null;
            _historyWindow.Show();
        }
        _historyWindow.Activate();
    }
}
