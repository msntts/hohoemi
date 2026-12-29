using System.Windows.Forms;

namespace Hohoemi.App;

/// <summary>つながっている画面。大きさと位置は実際のピクセル。</summary>
public sealed record Display(string Id, string Name, int X, int Y, int Width, int Height, bool IsPrimary)
{
    public static IReadOnlyList<Display> All() => Screen.AllScreens.Select((s, i) => new Display(s.DeviceName,
        $"画面{i + 1} ({s.Bounds.Width}×{s.Bounds.Height}){(s.Primary ? " メイン" : "")}",
        s.Bounds.X, s.Bounds.Y, s.Bounds.Width, s.Bounds.Height, s.Primary)).ToList();

    /// <summary>選んだ画面が外されていたら、メインの画面にする。</summary>
    public static Display Pick(IReadOnlyList<Display> displays, string? id) =>
        displays.FirstOrDefault(d => d.Id == id) ?? displays.FirstOrDefault(d => d.IsPrimary) ?? displays[0];
}
