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
        channel.ConnectionChanged += () => Changed(nameof(IsDisconnected));
        ShowRecent();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>すぐ押せる所に並べる反応。決まったものの後ろに、最近選んだ絵文字が並ぶ。</summary>
    public ObservableCollection<Reaction> Reactions { get; } = [];

    public IReadOnlyList<string> Palette { get; } =
        ("😀 😆 🤣 😊 😍 🥰 😎 🤔 🤨 😴 😭 😱 🥺 😡 🤯 🥳 🙏 🙌 💪 👌 ✌️ 👋 🤝 🙇 " +
         "💯 🔥 ✨ ⭐ 💡 💦 💤 💢 ❓ ❗ ✅ ❌ ☕ 🍺 🍣 🍕 🍰 🐱 🐶 🦀 🚀 🎵 🌸 👀").Split(' ');

    public IReadOnlyList<TextSize> TextSizes => TextSize.All;

    public ICommand SendCommand { get; }
    public ICommand ReactCommand { get; }
    public ICommand PickCommand { get; }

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
        var text = Text.Trim();
        if (text.Length == 0) return;
        if (await SendAsync(new Comment(_sender, text))) Text = "";
    }

    private Task ReactAsync(Reaction reaction) => SendAsync(new Comment(_sender, reaction.Emoji, reaction.Id));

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
