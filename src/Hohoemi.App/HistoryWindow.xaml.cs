using System.Collections.Specialized;
using System.IO;
using System.Windows;
using Hohoemi.Core;
using Microsoft.Win32;

namespace Hohoemi.App;

public partial class HistoryWindow : Window
{
    private readonly History _history;

    public HistoryWindow(History history)
    {
        InitializeComponent();
        DataContext = _history = history;
        history.Entries.CollectionChanged += ScrollToLast;
        Closed += (_, _) => history.Entries.CollectionChanged -= ScrollToLast;
        Loaded += (_, _) => ScrollToLast(null, null);
    }

    private void ScrollToLast(object? sender, NotifyCollectionChangedEventArgs? e)
    {
        if (_history.Entries.Count > 0) Dispatcher.BeginInvoke(() => List.ScrollIntoView(_history.Entries[^1]));
    }

    private void SaveClick(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            FileName = $"hohoemi-{DateTime.Now:yyyyMMdd-HHmm}.txt",
            Filter = "テキスト (*.txt)|*.txt",
        };
        if (dialog.ShowDialog(this) != true) return;

        try
        {
            _history.Save(dialog.FileName);
            Status.Text = $"{_history.Entries.Count}件を保存しました";
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Status.Text = $"保存できませんでした。{error.Message}";
        }
    }
}
