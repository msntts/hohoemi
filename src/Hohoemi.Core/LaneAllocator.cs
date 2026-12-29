namespace Hohoemi.Core;

/// <summary>
/// コメントを流す段を選ぶ。どのコメントも同じ秒数で画面を横切るので、
/// 長いコメントほど速い。前のコメントに追いつかない、いちばん上の段を使う。
/// </summary>
public sealed class LaneAllocator(int laneCount, double screenWidth, TimeSpan duration, double gap = 40)
{
    private readonly (TimeSpan Start, double Width)?[] _last = new (TimeSpan, double)?[Math.Max(1, laneCount)];

    /// <summary>続けて laneSpan 段を使うコメントの、いちばん上の段を返す。</summary>
    public int Allocate(TimeSpan now, double width, int laneSpan = 1)
    {
        laneSpan = Math.Clamp(laneSpan, 1, _last.Length);

        var best = 0;
        var bestOverlap = double.PositiveInfinity;
        for (var top = 0; top + laneSpan <= _last.Length; top++)
        {
            var overlap = 0.0;
            for (var i = top; i < top + laneSpan; i++) overlap = Math.Max(overlap, Overlap(i, now, width));
            if (overlap >= bestOverlap) continue;
            best = top;
            bestOverlap = overlap;
            if (overlap <= 0) break;
        }

        for (var i = best; i < best + laneSpan; i++) _last[i] = (now, width);
        return best;
    }

    /// <summary>その段に流したとき、前のコメントといちばん重なる長さ。0以下なら重ならない。</summary>
    private double Overlap(int lane, TimeSpan now, double width)
    {
        if (_last[lane] is not { } last) return 0;

        var elapsed = (now - last.Start) / duration;
        if (elapsed >= 1) return 0;

        // 入ってくるとき: 前のコメントの右端が、画面の右端を抜けているか
        var tailAtStart = screenWidth - (screenWidth + last.Width) * elapsed + last.Width;
        // 出ていくとき: 前のコメントが消える瞬間に、新しいコメントの左端がまだ画面の中にいるか
        var headAtEnd = screenWidth - (screenWidth + width) * (1 - elapsed);

        return Math.Max(0, Math.Max(tailAtStart + gap - screenWidth, gap - headAtEnd));
    }
}
