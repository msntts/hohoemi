using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Hohoemi.App;

/// <summary>
/// 縁取りした文字。輪郭を図形として描くので、背景の明るさによらず縁がなめらかに出る。
/// 混ざっている絵文字は色付きで描く。
/// </summary>
public sealed class CommentVisual : FrameworkElement
{
    private static readonly Typeface Face = new(
        new FontFamily("BIZ UDPGothic, Yu Gothic UI, Meiryo, Segoe UI Emoji"),
        FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);

    private static readonly Brush DarkEdge = Frozen(new SolidColorBrush(Color.FromArgb(0xE0, 0x10, 0x14, 0x1C)));
    private static readonly Brush LightEdge = Frozen(new SolidColorBrush(Color.FromArgb(0xE0, 0xFF, 0xFF, 0xFF)));

    private readonly List<Geometry> _shapes = [];
    private readonly List<(ImageSource Image, Rect Area)> _emoji = [];
    private readonly Pen _edge;
    private readonly Brush _fill;

    /// <param name="scale">画面の拡大率。絵文字を実際のピクセルに合わせて描くため。</param>
    public CommentVisual(string text, double fontSize, double scale, string? color = null)
    {
        var edge = fontSize * 0.13;
        var fill = color is null ? Colors.White : (Color)ColorConverter.ConvertFromString(color);
        _fill = Frozen(new SolidColorBrush(fill));
        // 暗い色が届いたら、縁を明るくして読めるようにする
        var isDark = 0.299 * fill.R + 0.587 * fill.G + 0.114 * fill.B < 90;
        _edge = Frozen(new Pen(isDark ? LightEdge : DarkEdge, edge) { LineJoin = PenLineJoin.Round });

        var lineHeight = Format("あ", fontSize).Height;
        var x = edge;
        foreach (var (part, isEmoji) in Split(text))
        {
            var size = fontSize * 1.3;
            if (isEmoji && EmojiImage.Get(part, (int)Math.Ceiling(size * scale)) is { } image)
            {
                _emoji.Add((image, new Rect(x, edge + (lineHeight - size) / 2, size, size)));
                x += size;
                continue;
            }

            var formatted = Format(part, fontSize);
            _shapes.Add(Frozen(formatted.BuildGeometry(new Point(x, edge))));
            x += formatted.WidthIncludingTrailingWhitespace;
        }

        Width = x + edge;
        Height = lineHeight + edge * 2;
    }

    public Color Fill => ((SolidColorBrush)_fill).Color;

    protected override void OnRender(DrawingContext dc)
    {
        foreach (var shape in _shapes) dc.DrawGeometry(null, _edge, shape);
        foreach (var shape in _shapes) dc.DrawGeometry(_fill, null, shape);
        foreach (var (image, area) in _emoji) dc.DrawImage(image, area);
    }

    /// <summary>絵文字1つずつと、その間の文字に分ける。</summary>
    private static IEnumerable<(string Part, bool IsEmoji)> Split(string text)
    {
        var plain = "";
        var elements = StringInfo.GetTextElementEnumerator(text);
        while (elements.MoveNext())
        {
            var element = elements.GetTextElement();
            if (!EmojiImage.IsEmoji(element)) { plain += element; continue; }
            if (plain.Length > 0) yield return (plain, false);
            plain = "";
            yield return (element, true);
        }
        if (plain.Length > 0) yield return (plain, false);
    }

    private static FormattedText Format(string text, double size) =>
        new(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Face, size, Brushes.White, 1.0);

    private static T Frozen<T>(T value) where T : Freezable
    {
        value.Freeze();
        return value;
    }
}
