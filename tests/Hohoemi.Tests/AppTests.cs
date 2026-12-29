using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using Hohoemi.App;
using Hohoemi.Core;

namespace Hohoemi.Tests;

[TestClass]
public class AppTests
{
    private readonly LoopbackChannel _channel = new();
    private readonly List<Comment> _arrived = [];
    private readonly string _settings = Support.TempFile();

    [TestInitialize]
    public void Listen() => _channel.Arrived += _arrived.Add;

    [TestCleanup]
    public void Clean()
    {
        var folder = Path.GetDirectoryName(_settings)!;
        if (Directory.Exists(folder)) Directory.Delete(folder, true);
    }

    private SenderViewModel Open(params Display[] displays) => new(_channel, Reaction.Load(Reaction.DefaultFolder),
        "taro", _settings, displays.Length > 0 ? displays : [Support.Main]);

    private static OverlayWindow Overlay(IReadOnlyList<Reaction>? reactions = null, double seconds = 6)
    {
        var overlay = new OverlayWindow(reactions ?? Reaction.Load(Reaction.DefaultFolder), TimeSpan.FromSeconds(seconds));
        overlay.Cover(Support.Main);
        overlay.Show();
        Support.PumpUntil(() => overlay.Flowing is not null && overlay.ActualWidth > 100, "窓が開く");
        return overlay;
    }

    [STATestMethod, TestCategory("T01")]
    public void T01_コメントの真上のクリックが下のアプリに届く()
    {
        var under = new Window
        {
            Left = 0, Top = 0, Width = 900, Height = 500, WindowStyle = WindowStyle.None,
            Topmost = true, ShowActivated = false,
        };
        under.Show();
        var overlay = Overlay();
        try
        {
            // 別のアプリにクリックを通すには、窓そのものにこの印が要る。下の実測は同じアプリの窓でしか試せない
            const nint transparent = 0x20;
            Assert.AreEqual(transparent, GetWindowLongPtr(new WindowInteropHelper(overlay).Handle, -20) & transparent);

            overlay.Add(new Comment("a", "かぶせても操作できる、すこし長めのコメント"));
            var comment = overlay.Flowing.Single();
            // 縁取りした文字の上も含めて、横にいくつも調べる
            Support.PumpUntil(() => comment.PointToScreen(new Point(0, 0)).X < 500, "画面の中まで流れる");
            var from = comment.PointToScreen(new Point(0, comment.Height / 2));
            for (var x = 0; x < 200; x += 4)
            {
                var hit = WindowFromPoint(new ScreenPoint { X = (int)from.X + x, Y = (int)from.Y });
                Assert.AreNotEqual(new WindowInteropHelper(overlay).Handle, hit, "コメントがクリックを奪った");
            }
        }
        finally { overlay.Close(); under.Close(); }
    }

    [STATestMethod, TestCategory("L01")]
    public void L01_右端から左端へ流れて消える()
    {
        var overlay = Overlay(seconds: 0.4);
        try
        {
            overlay.Add(new Comment("a", "それな"));
            var comment = overlay.Flowing.Single();
            var positions = new List<double>();
            Support.PumpUntil(() =>
            {
                if (overlay.Flowing.Any()) positions.Add(((TranslateTransform)comment.RenderTransform).X);
                return !overlay.Flowing.Any();
            }, "流れ終わる");
            Assert.IsGreaterThan(overlay.ActualWidth * 0.7, positions[0]);
            CollectionAssert.AreEqual(positions.OrderDescending().ToList(), positions);
        }
        finally { overlay.Close(); }
    }

    [TestMethod, TestCategory("T03")]
    public void T03_保存せずに閉じると何も残らない()
    {
        var viewModel = Open();
        viewModel.Text = "ひみつの話";
        viewModel.SendCommand.Execute(null);
        viewModel.PickCommand.Execute("🍣");
        Assert.DoesNotContain("ひみつ", File.ReadAllText(_settings));
    }

    [TestMethod, TestCategory("T04")]
    public void T04_反応を1回押すだけで送る()
    {
        var viewModel = Open();
        viewModel.ReactCommand.Execute(viewModel.Reactions.First(r => r.Id == "clap"));
        Assert.AreEqual(new Comment("taro", "👏", "clap"), _arrived.Single());
    }

    [STATestMethod, TestCategory("T05")]
    public void T05_設定に画像と動きを足すとボタンが増えて流れる()
    {
        var folder = Directory.CreateDirectory(Path.GetDirectoryName(_settings)!).FullName;
        File.WriteAllText(Path.Combine(folder, "reactions.json"),
            """[{ "id": "logo", "emoji": "⭐", "motion": "big", "image": "..\\logo.png" }]""");
        var image = Path.Combine(folder, "logo.png"); // フォルダーの外を指しても、中のファイルだけを見る
        using (var file = File.Create(image))
        {
            var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
            encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(EmojiImage.Get("⭐", 32)!));
            encoder.Save(file);
        }

        var reactions = Reaction.Load(folder);
        Assert.AreEqual(image, reactions.Single().Image);
        var viewModel = new SenderViewModel(_channel, reactions, "taro", _settings, [Support.Main]);
        Assert.AreEqual("logo", viewModel.Reactions.Single().Id);

        var overlay = Overlay(reactions);
        try
        {
            overlay.Add(new Comment("a", "⭐", "logo"));
            Assert.IsInstanceOfType<Image>(overlay.Flowing.Single());
            Assert.IsGreaterThan(overlay.TextSize.Pixels * 3, overlay.Flowing.Single().Height);
        }
        finally { overlay.Close(); }
    }

    [STATestMethod, TestCategory("T06")]
    public void T06_知らない特殊コメントは代わりの文字で流れる()
    {
        var overlay = Overlay();
        try
        {
            overlay.Add(new Comment("a", "未来の反応", "from-future"));
            Assert.IsInstanceOfType<CommentVisual>(overlay.Flowing.Single());
        }
        finally { overlay.Close(); }
    }

    [TestMethod, TestCategory("T07")]
    public void T07_選んだ画面が外されたらメインに流す()
    {
        var viewModel = Open(Support.Main, Support.Second);
        viewModel.SelectedDisplay = Support.Second;
        Assert.AreEqual(Support.Second, viewModel.SelectedDisplay);

        var changed = new List<string?>();
        viewModel.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        viewModel.Displays = [Support.Main];
        Assert.AreEqual(Support.Main, viewModel.SelectedDisplay);
        Assert.Contains(nameof(viewModel.SelectedDisplay), changed);

        viewModel.Displays = [Support.Main, Support.Second];
        Assert.AreEqual(Support.Second, viewModel.SelectedDisplay, "つなぎ直したら、選んだ画面に戻る");
    }

    [TestMethod, TestCategory("T08"), TestCategory("F3")]
    public void T08_F3_切れているときは文が残り送れなかったと出る()
    {
        var viewModel = Open();
        _channel.IsConnected = false;
        Assert.IsTrue(viewModel.IsDisconnected);
        viewModel.Text = "大事な一言";
        viewModel.SendCommand.Execute(null);
        Assert.AreEqual("大事な一言", viewModel.Text);
        Assert.AreEqual("送れませんでした", viewModel.Error);

        _channel.IsConnected = true;
        viewModel.SendCommand.Execute(null);
        Assert.AreEqual("", viewModel.Text);
        Assert.AreEqual("", viewModel.Error);
        Assert.AreEqual("大事な一言", _arrived.Single().Text);
    }

    [TestMethod, TestCategory("T16")]
    [DataRow("1つ目", "1つ目つづき", "つづき")]
    [DataRow("1つ目", "書き直した2つ目", "書き直した2つ目")]
    [DataRow("1つ目", "1つ目", "")]
    public void T16_返事を待つ間に書いた文は消えない(string sent, string whileWaiting, string left)
    {
        var channel = new ManualChannel();
        var viewModel = new SenderViewModel(channel, [], "taro", _settings, [Support.Main]) { Text = sent };
        viewModel.SendCommand.Execute(null);
        viewModel.Text = whileWaiting;
        channel.Reply(true);
        Assert.AreEqual(left, viewModel.Text);
    }

    [STATestMethod, TestCategory("T17")]
    public void T17_止めると流れている分も消え届いても流れない()
    {
        var overlay = Overlay();
        try
        {
            overlay.Add(new Comment("a", "流れている途中"));
            overlay.Add(new Comment("a", "👏", "clap"));
            overlay.IsShowing = false;
            Assert.IsFalse(overlay.Flowing.Any());
            overlay.Add(new Comment("a", "止めている間"));
            overlay.Add(new Comment("a", "👏", "clap"));
            Assert.IsFalse(overlay.Flowing.Any());
            overlay.IsShowing = true;
            Assert.IsFalse(overlay.Flowing.Any(), "止めている間の分が、あとから流れてきた");
            overlay.Add(new Comment("a", "再開したあと"));
            Assert.HasCount(1, overlay.Flowing.ToList());
        }
        finally { overlay.Close(); }
    }

    [STATestMethod, TestCategory("T18")]
    public void T18_選んだ色で受け取った側の画面に流れる()
    {
        var viewModel = Open();
        viewModel.PickColorCommand.Execute("#FF6B6B");
        viewModel.Text = "赤で送る";
        viewModel.SendCommand.Execute(null);
        var overlay = Overlay();
        try
        {
            overlay.Add(CommentPayload.FromBytes(CommentPayload.ToBytes(_arrived.Single())));
            overlay.Add(new Comment("旧版の人", "色の指定なし"));
            var colors = overlay.Flowing.Cast<CommentVisual>().Select(c => c.Fill.ToString()).ToArray();
            CollectionAssert.AreEqual(new[] { "#FFFF6B6B", "#FFFFFFFF" }, colors);
        }
        finally { overlay.Close(); }
    }

    [TestMethod, TestCategory("T10")]
    public void T10_一覧から選んだ絵文字が反応として送られる()
    {
        var viewModel = Open();
        viewModel.IsPaletteOpen = true;
        viewModel.PickCommand.Execute("🍣");
        Assert.AreEqual(new Comment("taro", "🍣", Reaction.AnyEmojiId), _arrived.Single());
        Assert.IsFalse(viewModel.IsPaletteOpen);
    }

    [STATestMethod, TestCategory("T10")]
    public void T10_一覧の絵文字はどれも色付きで描ける()
    {
        foreach (var emoji in Open().Palette)
        {
            var image = EmojiImage.Get(emoji, 48);
            Assert.IsNotNull(image, emoji);
            var pixels = new byte[48 * 48 * 4];
            image.CopyPixels(pixels, 48 * 4, 0);
            Assert.IsTrue(pixels.Chunk(4).Any(p => Math.Max(p[0], Math.Max(p[1], p[2])) - Math.Min(p[0], Math.Min(p[1], p[2])) > 25),
                $"{emoji} に色がない");
        }
    }

    [STATestMethod, TestCategory("T11")]
    public void T11_文字の大きさは次のコメントから変わる()
    {
        var overlay = Overlay();
        try
        {
            foreach (var size in TextSize.All)
            {
                overlay.TextSize = size;
                overlay.Add(new Comment("a", "同じ文"));
            }
            var heights = overlay.Flowing.Select(f => f.Height).ToList();
            Assert.HasCount(4, heights);
            CollectionAssert.AreEqual(heights.Order().Distinct().ToList(), heights);
        }
        finally { overlay.Close(); }
    }

    [TestMethod, TestCategory("T12")]
    public void T12_選んだ絵文字と大きさを次に開いたときも覚えている()
    {
        var first = Open();
        first.SelectedTextSize = TextSize.Find("特大");
        first.PickColorCommand.Execute("#FFD93D");
        foreach (var emoji in new[] { "🍣", "🔥", "🚀", "🐱", "🔥", "👀" }) first.PickCommand.Execute(emoji);

        var second = Open();
        Assert.AreEqual("特大", second.SelectedTextSize.Name);
        Assert.AreEqual("#FFD93D", second.SelectedColor);
        CollectionAssert.AreEqual(new[] { "👀", "🔥", "🐱", "🚀" },
            second.Reactions.Where(r => r.Id == Reaction.AnyEmojiId).Select(r => r.Emoji).ToArray());
    }

    [TestMethod, TestCategory("T12")]
    public void T12_覚えた内容が壊れていても開ける()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_settings)!);
        File.WriteAllText(_settings, "{ こわれた");
        Assert.AreEqual("中", Open().SelectedTextSize.Name);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ScreenPoint { public int X, Y; }

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern nint GetWindowLongPtr(nint window, int index);

    [DllImport("user32.dll")]
    private static extern nint WindowFromPoint(ScreenPoint point);
}
