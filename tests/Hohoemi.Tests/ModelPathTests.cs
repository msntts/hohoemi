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

        // 窓を開くのは遅いので、手順ごとに中身だけ空にして使い回す
        var overlay = new OverlayWindow([], TimeSpan.FromMilliseconds(80));
        overlay.Cover(Support.Main);
        overlay.Show();
        Support.PumpUntil(() => overlay.ActualWidth > 100, "窓が開く");

        foreach (var (path, index) in paths.Select((p, i) => (p, i)))
        {
            using var world = new World(overlay);
            foreach (var step in path.Steps)
            {
                world.Do(step.Action);
                foreach (var (name, expected) in step.After)
                    Assert.AreEqual(expected, world.Read(name), $"手順{index} {step.Text} のあとの「{name}」");
            }
        }
        overlay.Close();
    }

    private sealed class World : IDisposable
    {
        private readonly ManualChannel _channel = new();
        private readonly OverlayWindow _overlay;
        private readonly string _settings = Support.TempFile();
        private readonly string _file = Path.GetTempFileName();
        private readonly Queue<Comment> _waiting = [];
        private History _history = new();
        private SenderViewModel _viewModel;
        private bool _finished;
        private bool _kept;
        private int _sent;
        private string _reach = "まだ";

        public World(OverlayWindow overlay)
        {
            _viewModel = Open();
            _overlay = overlay;
            _overlay.IsShowing = false; // 前の手順で流れていた分を消す
            _overlay.IsShowing = true;
            _channel.Arrived += comment =>
            {
                if (comment.Sender == "taro") _reach = "届いた";
                _history.Add(comment, DateTime.Now);
                _waiting.Enqueue(comment);
            };
        }

        private SenderViewModel Open() => new(_channel, [], "taro", _settings, [Support.Main]);

        public void Do(string action)
        {
            switch (action)
            {
                case "A1" or "A10":
                    _reach = _channel.IsConnected ? "まだ" : "届いていない";
                    _viewModel.Text = $"コメント{++_sent}";
                    _viewModel.SendCommand.Execute(null);
                    break;
                case "A12": _channel.Deliver(); break;
                case "A13": Reply(true); break;
                case "A14": Reply(false); break;
                case "A2" or "A19":
                    while (_waiting.TryDequeue(out var comment)) _overlay.Add(comment);
                    if (action == "A19") _finished = true;
                    break;
                case "A16": _overlay.IsShowing = _viewModel.IsShowing = false; break;
                case "A17": _overlay.IsShowing = _viewModel.IsShowing = false; _finished = true; break;
                case "A18": _overlay.IsShowing = _viewModel.IsShowing = true; break;
                case "A3":
                    Support.PumpUntil(() => !_overlay.Flowing.Any(), "流れ終わる");
                    _finished = true;
                    break;
                case "A7": _channel.IsConnected = false; break;
                case "A8": _channel.IsConnected = true; break;
                case "A11": _history.Save(_file); break;
                case "A20": _channel.FromOther(new Comment("jiro", "ほかの人のコメント")); break;
                case "A15" or "A21":
                    _kept = Read("履歴") == "保存した" && new FileInfo(_file).Length > 0;
                    Support.PumpUntil(() => !_overlay.Flowing.Any(), "流れ終わる");
                    _waiting.Clear();
                    (_history, _viewModel) = (new History(), Open());
                    _overlay.IsShowing = _viewModel.IsShowing;
                    (_finished, _sent, _reach) = (false, 0, "まだ");
                    break;
                default: Assert.Fail($"知らない操作: {action}"); break;
            }
        }

        private void Reply(bool sent)
        {
            _channel.Reply(sent);
            Support.PumpUntil(() => _viewModel.SendCommand.CanExecute(null), "返事を受け取る");
        }

        public string Read(string variable) => variable switch
        {
            "接続" => _viewModel.IsDisconnected ? "切れている" : "つながっている",
            "表示" => _overlay.IsShowing && _viewModel.IsShowing ? "流す" : "止める",
            "コメント" => _waiting.Count > 0 ? "届いた" : _overlay.Flowing.Any() ? "流れている" : _finished ? "流れ終わった" : "なし",
            "履歴" => _history.Entries.Count == 0 ? (_kept ? "保存した" : "なし") : _history.IsSaved ? "保存した" : "アプリの中だけ",
            // 利用者の目に見えるもので判断する。文が消えてエラーもなければ「送れた」と見える
            "送信結果" => _sent == 0 ? "なし"
                : _viewModel is { Text: "", Error: "" } ? "送れた"
                : _viewModel.SendCommand.CanExecute(null) ? "送れなかった" : "返事待ち",
            "到達" => _reach,
            _ => throw new InvalidOperationException($"知らない変数: {variable}"),
        };

        public void Dispose()
        {
            File.Delete(_file);
            var folder = Path.GetDirectoryName(_settings)!;
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }
    }
}
