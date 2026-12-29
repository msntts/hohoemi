using System.Text;
using System.Text.Json;

namespace Hohoemi.Core;

/// <summary>
/// 旧版 (2.x) と同じ形式。本文は Base64 にして Message に入れる。
/// Reaction は 3.0 で足した項目で、旧版は読み飛ばして Message を流す。
/// </summary>
public static class CommentPayload
{
    private const int MaxLength = 200;

    private sealed record Wire(string? Sender, string? Message, string? Reaction = null);

    public static byte[] ToBytes(Comment comment) => JsonSerializer.SerializeToUtf8Bytes(
        new Wire(comment.Sender, Convert.ToBase64String(Encoding.UTF8.GetBytes(comment.Text)), comment.ReactionId));

    public static Comment FromBytes(ReadOnlySpan<byte> payload)
    {
        try
        {
            if (JsonSerializer.Deserialize<Wire>(payload) is { Message: { } message } wire)
                return new Comment(Clean(wire.Sender ?? ""),
                    Clean(Encoding.UTF8.GetString(Convert.FromBase64String(message))), wire.Reaction);
        }
        catch (Exception e) when (e is JsonException or FormatException)
        {
            // hohoemi 以外から届いたもの。旧版と同じく、そのまま流す
        }
        return new Comment("unknown", Clean(Encoding.UTF8.GetString(payload)));
    }

    /// <summary>相手は何を送ってくるか分からないので、1行に収め、長さを切る。</summary>
    private static string Clean(string text)
    {
        var line = text.ReplaceLineEndings(" ").Trim();
        return line.Length <= MaxLength ? line : line[..MaxLength];
    }
}
