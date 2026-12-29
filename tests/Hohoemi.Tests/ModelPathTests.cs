using System.Text.Json;
using Hohoemi.App;
using Hohoemi.Core;

namespace Hohoemi.Tests;

/// <summary>domain/model.json から作った手順を、1手ずつ実装と見比べる。</summary>
[TestClass]
public class ModelPathTests
{
    private sealed record Step(string Action, string Text, Dictionary<string, string> After);
    private sealed record ModelPath(List<Step> Steps);

    [STATestMethod, TestCategory("T14")]
    public void T14_モデルの手順どおりに動く()
    {
        var paths = JsonSerializer.Deserialize<List<ModelPath>>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "paths.json")), JsonSerializerOptions.Web)!;
        Assert.IsNotEmpty(paths);

        foreach (var (path, index) in paths.Select((p, i) => (p, i)))
        {
            using var world = new World();
            foreach (var step in path.Steps)
            {
                world.Do(step.Action);
                foreach (var (name, expected) in step.After)
                    Assert.AreEqual(expected, world.Read(name), $"手順{index} {step.Text} のあとの「{name}」");
            }
        }
    }

    private sealed class World : IDisposable
    {
        private readonly LoopbackChannel _channel = new();
        private readonly History _history = new();
        private readonly OverlayWindow _overlay = new([], TimeSpan.FromMilliseconds(150));
        private readonly SenderViewModel _viewModel;
        private readonly string _settings = Support.TempFile();
        private readonly string _file = Path.GetTempFileName();
        private Comment? _waiting;
        private bool _finished;
        private int _sent, _arrivedCount;
        private bool? _lastArrived;

        public World()
        {
            _viewModel = new SenderViewModel(_channel, [], "taro", _settings, [Support.Main]);
            _overlay.Cover(Support.Main);
            _overlay.Show();
            Support.PumpUntil(() => _overlay.ActualWidth > 100, "窓が開く");
            _channel.Arrived += comment =>
            {
                _arrivedCount++;
                _history.Add(comment, DateTime.Now);
                _waiting = comment;
                _finished = false;
            };
        }

        public void Do(string action)
        {
            switch (action)
            {
                case "A1" or "A10":
                    var before = _arrivedCount;
                    _viewModel.Text = $"コメント{++_sent}";
                    _viewModel.SendCommand.Execute(null);
                    _lastArrived = _arrivedCount > before;
                    break;
                case "A2":
                    _overlay.Add(_waiting!);
                    _waiting = null;
                    break;
                case "A3":
                    Support.PumpUntil(() => !_overlay.Flowing.Any(), "流れ終わる");
                    _finished = true;
                    break;
                case "A7": _channel.IsConnected = false; break;
                case "A8": _channel.IsConnected = true; break;
                case "A11": _history.Save(_file); break;
                default: Assert.Fail($"知らない操作: {action}"); break;
            }
        }

        public string Read(string variable) => variable switch
        {
            "接続" => _viewModel.IsDisconnected ? "切れている" : "つながっている",
            "コメント" => _waiting is not null ? "届いた" : _overlay.Flowing.Any() ? "流れている" : _finished ? "流れ終わった" : "なし",
            "履歴" => _history.Entries.Count == 0 ? "なし" : _history.IsSaved ? "保存した" : "アプリの中だけ",
            // 利用者の目に見えるもので判断する。文が消えてエラーもなければ「送れた」と見える
            "送信結果" => _sent == 0 ? "なし" : _viewModel is { Text: "", Error: "" } ? "送れた" : "送れなかった",
            "到達" => _lastArrived switch { null => "まだ", true => "届いた", false => "届いていない" },
            _ => throw new InvalidOperationException($"知らない変数: {variable}"),
        };

        public void Dispose()
        {
            _overlay.Close();
            File.Delete(_file);
            var folder = Path.GetDirectoryName(_settings)!;
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }
    }
}
