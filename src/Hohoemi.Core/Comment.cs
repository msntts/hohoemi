namespace Hohoemi.Core;

/// <summary>画面を流れる1件のコメント。ReactionId があれば特殊コメント。</summary>
/// <param name="Text">本文。特殊コメントでは、相手がその反応を持っていないときの代わりの文字。</param>
/// <param name="Color">#RRGGBB。送る人が選んだ文字の色。なければ白。</param>
public sealed record Comment(string Sender, string Text, string? ReactionId = null, string? Color = null);
