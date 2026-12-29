using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using Hohoemi.Core;

namespace Hohoemi.App;

/// <summary>画面全体にかぶせる透明な窓。コメントを流すだけで、操作は下のアプリに通す。</summary>
public partial class OverlayWindow : Window
{
    private readonly Dictionary<string, Reaction> _reactions;
    private readonly TimeSpan _crossTime;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private LaneAllocator? _lanes;
    private double _laneHeight;

    public OverlayWindow(IEnumerable<Reaction> reactions, TimeSpan? crossTime = null)
    {
        InitializeComponent();
        _reactions = reactions.ToDictionary(r => r.Id);
        _reactions.TryAdd(Reaction.AnyEmojiId, Reaction.FromEmoji(""));
        _crossTime = crossTime ?? TimeSpan.FromSeconds(6);
        SizeChanged += (_, _) => _lanes = null;
    }

    /// <summary>次のコメントから使う大きさ。</summary>
    public TextSize TextSize
    {
        get;
        set { field = value; _lanes = null; }
    } = TextSize.All[1];

    /// <summary>止めると、流れている途中のコメントもすぐ消す。</summary>
    public bool IsShowing
    {
        get;
        set
        {
            field = value;
            if (!value) Stage.Children.Clear();
        }
    } = true;

    public IEnumerable<FrameworkElement> Flowing => Stage.Children.Cast<FrameworkElement>();

    public void Cover(Display display)
    {
        var handle = new WindowInteropHelper(this).EnsureHandle();
        // 拡大率の違う画面に移ると Windows が大きさを変えるので、移ってからもう一度合わせる
        for (var i = 0; i < 2; i++)
            SetWindowPos(handle, TopMost, display.X, display.Y, display.Width, display.Height, NoActivateFlag);
    }

    public void Add(Comment comment)
    {
        if (!IsShowing || string.IsNullOrWhiteSpace(comment.Text)) return;

        var reaction = comment.ReactionId is { } id ? _reactions.GetValueOrDefault(id) : null;
        var size = TextSize.Pixels;
        switch (reaction?.Motion ?? Motion.Flow)
        {
            case Motion.Rain: Rain(comment, reaction!); break;
            case Motion.Big: Flow(CreateVisual(comment, reaction, size * 3), 4, bounce: false); break;
            case Motion.Bounce: Flow(CreateVisual(comment, reaction, size * 1.5), 2, bounce: true); break;
            default: Flow(CreateVisual(comment, reaction, size), 1, bounce: false); break;
        }
    }

    private FrameworkElement CreateVisual(Comment comment, Reaction? reaction, double size)
    {
        if (reaction?.Image is { } path && File.Exists(path))
            return new Image { Source = LoadImage(path), Height = size * 1.4, Width = size * 1.4 };
        return new CommentVisual(comment.Text, size, VisualTreeHelper.GetDpi(this).DpiScaleX, comment.Color);
    }

    private static BitmapImage LoadImage(string path)
    {
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad; // ファイルをつかんだままにしない
        image.UriSource = new Uri(path);
        image.EndInit();
        return image;
    }

    private void Flow(FrameworkElement visual, int laneSpan, bool bounce)
    {
        if (_lanes is null)
        {
            _laneHeight = TextSize.Pixels * 1.45;
            _lanes = new LaneAllocator((int)(Stage.ActualHeight / _laneHeight), Stage.ActualWidth, _crossTime);
        }

        var lane = _lanes.Allocate(_clock.Elapsed, visual.Width, laneSpan);
        var move = new TranslateTransform(Stage.ActualWidth, 0); // 動き出す前の一瞬も、画面の外に置く
        Place(visual, 0, lane * _laneHeight + (laneSpan * _laneHeight - visual.Height) / 2, move);

        if (bounce)
        {
            move.BeginAnimation(TranslateTransform.YProperty,
                new DoubleAnimation(6, -12, TimeSpan.FromMilliseconds(280))
                {
                    AutoReverse = true,
                    RepeatBehavior = RepeatBehavior.Forever,
                    EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut },
                });
        }

        Run(visual, move, TranslateTransform.XProperty,
            new DoubleAnimation(Stage.ActualWidth, -visual.Width, _crossTime));
    }

    private void Rain(Comment comment, Reaction reaction)
    {
        for (var i = 0; i < 16; i++)
        {
            var visual = CreateVisual(comment, reaction, TextSize.Pixels * (0.9 + Random.Shared.NextDouble()));
            var move = new TranslateTransform(0, -visual.Height);
            Place(visual, Random.Shared.NextDouble() * Math.Max(0, Stage.ActualWidth - visual.Width), 0, move);
            Run(visual, move, TranslateTransform.YProperty,
                new DoubleAnimation(-visual.Height, Stage.ActualHeight, _crossTime * (0.3 + 0.2 * Random.Shared.NextDouble()))
                {
                    BeginTime = _crossTime * (0.15 * Random.Shared.NextDouble()),
                });
        }
    }

    private void Place(FrameworkElement visual, double left, double top, TranslateTransform move)
    {
        Canvas.SetLeft(visual, left);
        Canvas.SetTop(visual, top);
        visual.RenderTransform = move;
        visual.CacheMode = new BitmapCache(VisualTreeHelper.GetDpi(this).DpiScaleX);
        Stage.Children.Add(visual);
    }

    private void Run(UIElement visual, TranslateTransform move, DependencyProperty axis, DoubleAnimation animation)
    {
        animation.Completed += (_, _) => Stage.Children.Remove(visual);
        move.BeginAnimation(axis, animation);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var handle = new WindowInteropHelper(this).Handle;
        SetWindowLongPtr(handle, ExStyle,
            GetWindowLongPtr(handle, ExStyle) | Transparent | ToolWindow | NoActivate);
    }

    private const int ExStyle = -20;
    private const nint Transparent = 0x20, ToolWindow = 0x80, NoActivate = 0x08000000, TopMost = -1;
    private const uint NoActivateFlag = 0x10;

    [LibraryImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static partial nint GetWindowLongPtr(nint window, int index);

    [LibraryImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static partial nint SetWindowLongPtr(nint window, int index, nint value);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);
}
