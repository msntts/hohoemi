namespace Hohoemi.Core;

/// <summary>コメントをやり取りする通り道。</summary>
public interface ICommentChannel
{
    bool IsConnected { get; }

    event Action? ConnectionChanged;

    /// <summary>別のスレッドから呼ばれることがある。</summary>
    event Action<Comment>? Arrived;

    /// <returns>届いたことを確かめられたときだけ true。</returns>
    Task<bool> SendAsync(Comment comment);
}

/// <summary>通信せず、送ったものがそのまま自分に届く通り道。試すときに使う。</summary>
public sealed class LoopbackChannel : ICommentChannel
{
    private bool _isConnected = true;

    public bool IsConnected
    {
        get => _isConnected;
        set
        {
            if (_isConnected == value) return;
            _isConnected = value;
            ConnectionChanged?.Invoke();
        }
    }

    public event Action? ConnectionChanged;
    public event Action<Comment>? Arrived;

    public Task<bool> SendAsync(Comment comment)
    {
        if (!IsConnected) return Task.FromResult(false);
        Arrived?.Invoke(comment);
        return Task.FromResult(true);
    }
}
