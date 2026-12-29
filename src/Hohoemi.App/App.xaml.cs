using System.IO;
using System.Windows;
using System.Windows.Threading;
using Hohoemi.Core;
using Microsoft.Win32;

namespace Hohoemi.App;

public partial class App : Application
{
    private static readonly string[] DemoTexts =
        ["きこえてるよー", "それな", "なるほど👀", "ここ大事", "もう一回おねがいします🙏", "お茶のんでる☕", "いいね！", "長めのコメントは少しだけ速く流れて、前のコメントには追いつきません"];

    private ICommentChannel? _channel;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var isDemo = e.Args.Contains("--demo");
        IReadOnlyList<Reaction> reactions;
        var file = "hohoemi.conf";
        try
        {
            _channel = isDemo
                ? new LoopbackChannel()
                : ConnectionSettings.Load(Path.Combine(AppContext.BaseDirectory, file)).CreateChannel(Environment.UserName);
            file = "Reactions/reactions.json";
            reactions = Reaction.Load(Reaction.DefaultFolder);
        }
        catch (Exception error)
        {
            MessageBox.Show($"{file} を読めませんでした。\n{error.Message}\n\n場所: {AppContext.BaseDirectory}", "hohoemi");
            Shutdown(1);
            return;
        }

        var history = new History();
        var overlay = new OverlayWindow(reactions);
        var viewModel = new SenderViewModel(_channel, reactions, Environment.UserName, AppSettings.DefaultPath, Display.All());

        _channel.Arrived += comment => Dispatcher.BeginInvoke(() =>
        {
            history.Add(comment, DateTime.Now);
            overlay.Add(comment);
        });
        viewModel.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName == nameof(SenderViewModel.SelectedTextSize)) overlay.TextSize = viewModel.SelectedTextSize;
            if (change.PropertyName == nameof(SenderViewModel.IsShowing)) overlay.IsShowing = viewModel.IsShowing;
            if (change.PropertyName == nameof(SenderViewModel.SelectedDisplay)) overlay.Cover(viewModel.SelectedDisplay!);
        };
        SystemEvents.DisplaySettingsChanged += (_, _) => Dispatcher.BeginInvoke(() => viewModel.Displays = Display.All());

        MainWindow = new SenderWindow(viewModel, history);
        MainWindow.Show();
        overlay.TextSize = viewModel.SelectedTextSize;
        overlay.Cover(viewModel.SelectedDisplay!);
        overlay.Show();

        (_channel as MqttChannel)?.Start();
        if (isDemo) StartDemo(_channel, reactions);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_channel is MqttChannel mqtt) Task.Run(async () => await mqtt.DisposeAsync()).Wait(TimeSpan.FromSeconds(3));
        base.OnExit(e);
    }

    private static void StartDemo(ICommentChannel channel, IReadOnlyList<Reaction> reactions)
    {
        var count = 0;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };
        timer.Tick += (_, _) =>
        {
            count++;
            var reaction = reactions.Count > 0 && count % 5 == 0 ? reactions[count / 5 % reactions.Count] : null;
            channel.SendAsync(reaction is null
                ? new Comment("デモ", DemoTexts[count % DemoTexts.Length])
                : new Comment("デモ", reaction.Emoji, reaction.Id));
        };
        timer.Start();
    }
}
