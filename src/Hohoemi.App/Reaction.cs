using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Hohoemi.App;

public enum Motion { Flow, Bounce, Big, Rain }

/// <summary>1回押すだけで送れる特殊コメント。Reactions/reactions.json に足すと増える。</summary>
/// <param name="Emoji">ボタンに出す絵文字。相手がこの反応を持っていないときは、これが流れる。</param>
/// <param name="Image">Reactions フォルダーに置いた画像の名前。あれば絵文字の代わりに流す。</param>
public sealed record Reaction(string Id, string Emoji, Motion Motion = Motion.Bounce, string? Image = null)
{
    /// <summary>一覧から選んだ絵文字に使う Id。どの相手も持っている。</summary>
    public const string AnyEmojiId = "emoji";

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public static string DefaultFolder => Path.Combine(AppContext.BaseDirectory, "Reactions");

    public static Reaction FromEmoji(string emoji) => new(AnyEmojiId, emoji);

    /// <summary>画像の場所は、フォルダーの中のファイルに限る。</summary>
    public static IReadOnlyList<Reaction> Load(string folder) =>
        (JsonSerializer.Deserialize<List<Reaction>>(File.ReadAllText(Path.Combine(folder, "reactions.json")), Options) ?? [])
        .Select(r => r.Image is null ? r : r with { Image = Path.Combine(folder, Path.GetFileName(r.Image)) })
        .ToList();
}
