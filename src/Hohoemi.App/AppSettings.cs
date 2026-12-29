using System.IO;
using System.Text.Json;

namespace Hohoemi.App;

/// <summary>次に開いたときも覚えておく、この PC での好み。</summary>
public sealed record AppSettings
{
    public const int MaxRecent = 4;

    public string TextSize { get; init; } = "中";
    public string TextColor { get; init; } = TextColors.All[0];
    public string? Screen { get; init; }
    public IReadOnlyList<string> RecentEmoji { get; init; } = [];

    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "hohoemi", "settings.json");

    public static AppSettings Load(string path)
    {
        try { return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path)) ?? new AppSettings(); }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            return new AppSettings(); // 初回や壊れたときは、最初の好みで始める
        }
    }

    public void Save(string path)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, JsonSerializer.Serialize(this));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // 好みを覚えられないだけなので、会議は続ける
        }
    }

    public AppSettings WithRecent(string emoji) =>
        this with { RecentEmoji = [emoji, .. RecentEmoji.Where(e => e != emoji).Take(MaxRecent - 1)] };
}

/// <summary>送るコメントに選べる色。暗い縁取りの上で読める明るさにしてある。</summary>
public static class TextColors
{
    public static IReadOnlyList<string> All { get; } =
        ["#FFFFFF", "#FF6B6B", "#FF9F43", "#FFD93D", "#6BE36B", "#4DD8E6", "#7FA8FF", "#FF8AD8"];

    public static string Find(string color) => All.Contains(color) ? color : All[0];
}

public sealed record TextSize(string Name, double Pixels)
{
    public static IReadOnlyList<TextSize> All { get; } =
        [new("小", 22), new("中", 30), new("大", 40), new("特大", 54)];

    public static TextSize Find(string name) => All.FirstOrDefault(s => s.Name == name) ?? All[1];
}
