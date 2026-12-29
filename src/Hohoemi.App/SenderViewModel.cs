using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using Hohoemi.Core;

namespace Hohoemi.App;

public sealed class SenderViewModel : INotifyPropertyChanged
{
    private readonly ICommentChannel _channel;
    private readonly string _sender;
    private readonly string _settingsPath;
    private readonly IReadOnlyList<Reaction> _fixed;
    private AppSettings _settings;

    public SenderViewModel(ICommentChannel channel, IReadOnlyList<Reaction> reactions, string sender,
        string settingsPath, IReadOnlyList<Display> displays)
    {
        _channel = channel;
        _sender = sender;
        _settingsPath = settingsPath;
        _settings = AppSettings.Load(settingsPath);
        _fixed = reactions;
        Displays = displays;

        SendCommand = new AsyncCommand(_ => SendTextAsync());
        ReactCommand = new AsyncCommand(r => r is Reaction reaction ? ReactAsync(reaction) : Task.CompletedTask);
        PickCommand = new AsyncCommand(e => e is string emoji ? PickAsync(emoji) : Task.CompletedTask);
        PickColorCommand = new AsyncCommand(c => { if (c is string color) PickColor(color); return Task.CompletedTask; });
        channel.ConnectionChanged += () => Changed(nameof(IsDisconnected));
        ShowRecent();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>すぐ押せる所に並べる反応。決まったものの後ろに、最近選んだ絵文字が並ぶ。</summary>
    public ObservableCollection<Reaction> Reactions { get; } = [];

    public IReadOnlyList<string> Palette { get; } =
        ("😀 😆 🤣 😊 😍 🥰 😎 🤔 🤨 😴 😭 😱 🥺 😡 🤯 🥳 🙏 🙌 💪 👌 ✌️ 👋 🤝 🙇 " +
         "💯 🔥 ✨ ⭐ 💡 💦 💤 💢 ❓ ❗ ✅ ❌ ☕ 🍺 🍣 🍕 🍰 🐱 🐶 🦀 🚀 🎵 🌸 👀").Split(' ');

    public IReadOnlyList<string> Colors => TextColors.All;
    public IReadOnlyList<TextSize> TextSizes => TextSize.All;

    public ICommand SendCommand { get; }
    public ICommand ReactCommand { get; }
    public ICommand PickCommand { get; }
    public ICommand PickColorCommand { get; }

    public bool IsDisconnected => !_channel.IsConnected;

    public string Text
    {
        get;
        set { field = value; Changed(); }
    } = "";

    public string Error
    {
        get;
        private set { field = value; Changed(); }
    } = "";

    public bool IsPaletteOpen
    {
        get;
        set { field = value; Changed(); }
    }

    public bool IsColorsOpen
    {
        get;
        set { field = value; Changed(); }
    }

    /// <summary>届いたコメントを、自分の画面に流すか。止めている間も履歴には残る。</summary>
    public bool IsShowing
    {
        get;
        set { field = value; Changed(); Changed(nameof(IsStopped)); }
    } = true;

    public bool IsStopped => !IsShowing;

    /// <summary>送るコメントの文字の色。</summary>
    public string SelectedColor => TextColors.Find(_settings.TextColor);

    public TextSize SelectedTextSize
    {
        get => TextSize.Find(_settings.TextSize);
        set { Remember(_settings with { TextSize = value.Name }); Changed(); }
    }

    public IReadOnlyList<Display> Displays
    {
        get;
        set { field = value; Changed(); Changed(nameof(SelectedDisplay)); }
    }

    public Display? SelectedDisplay
    {
        get => Display.Pick(Displays, _settings.Screen);
        set
        {
            if (value is null) return; // 一覧を入れ替える途中で、画面の部品が空を入れてくる
            Remember(_settings with { Screen = value.Id });
            Changed();
        }
    }

    private async Task SendTextAsync()
    {
        var sent = Text;
        if (string.IsNullOrWhiteSpace(sent)) return;
        if (!await SendAsync(new Comment(_sender, sent.Trim(), Color: SelectedColor))) return;
        // 返事を待つ間に書き足された分は、まだ送っていないので残す
        Text = Text.StartsWith(sent, StringComparison.Ordinal) ? Text[sent.Length..] : Text;
    }

    private Task ReactAsync(Reaction reaction) => SendAsync(new Comment(_sender, reaction.Emoji, reaction.Id));

    private void PickColor(string color)
    {
        IsColorsOpen = false;
        Remember(_settings with { TextColor = color });
        Changed(nameof(SelectedColor));
    }

    private async Task PickAsync(string emoji)
    {
        IsPaletteOpen = false;
        Remember(_settings.WithRecent(emoji));
        ShowRecent();
        await ReactAsync(Reaction.FromEmoji(emoji));
    }

    private async Task<bool> SendAsync(Comment comment)
    {
        var sent = await _channel.SendAsync(comment);
        Error = sent ? "" : "送れませんでした";
        return sent;
    }

    private void ShowRecent()
    {
        Reactions.Clear();
        foreach (var reaction in _fixed.Concat(_settings.RecentEmoji.Select(Reaction.FromEmoji))) Reactions.Add(reaction);
    }

    private void Remember(AppSettings settings)
    {
        _settings = settings;
        settings.Save(_settingsPath);
    }

    private void Changed([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

/// <summary>終わるまで、もう一度押せないコマンド。</summary>
public sealed class AsyncCommand(Func<object?, Task> run) : ICommand
{
    private bool _running;

    public event EventHandler? CanExecuteChanged;

    public bool CanExecute(object? parameter) => !_running;

    public async void Execute(object? parameter)
    {
        _running = true;
        CanExecuteChanged?.Invoke(this, EventArgs.Empty);
        try { await run(parameter); }
        finally
        {
            _running = false;
            CanExecuteChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
