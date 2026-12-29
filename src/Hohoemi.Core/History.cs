using System.Collections.ObjectModel;
using System.Text;

namespace Hohoemi.Core;

public sealed record HistoryEntry(DateTime At, string Sender, string Text);

/// <summary>届いたコメントの記録。自分で保存しない限り、アプリを閉じると消える。</summary>
public sealed class History
{
    public ObservableCollection<HistoryEntry> Entries { get; } = [];

    /// <summary>今ある分をすべて保存したか。</summary>
    public bool IsSaved { get; private set; }

    public void Add(Comment comment, DateTime at)
    {
        Entries.Add(new HistoryEntry(at, comment.Sender, comment.Text));
        IsSaved = false;
    }

    public void Save(string path)
    {
        File.WriteAllLines(path,
            Entries.Select(e => $"{e.At:yyyy-MM-dd HH:mm:ss}\t{e.Sender}\t{e.Text}"), new UTF8Encoding(true));
        IsSaved = true;
    }
}
