using System.Net;
using System.Net.Sockets;
using System.Windows.Threading;
using Hohoemi.App;
using Hohoemi.Core;
using MQTTnet.Server;

[assembly: DoNotParallelize]

namespace Hohoemi.Tests;

internal static class Support
{
    public static readonly Display Main = new("main", "メイン", 0, 0, 1280, 720, true);
    public static readonly Display Second = new("second", "2枚目", 1280, 0, 1280, 720, false);

    public static string TempFile() => Path.Combine(Path.GetTempPath(), $"hohoemi-test-{Guid.NewGuid():N}", "file");

    /// <summary>画面を動かしながら、条件が成り立つまで待つ。</summary>
    public static void PumpUntil(Func<bool> done, string what)
    {
        var limit = DateTime.UtcNow.AddSeconds(5);
        while (!done())
        {
            Assert.IsLessThan(limit, DateTime.UtcNow, $"時間切れ: {what}");
            var frame = new DispatcherFrame();
            var timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(10) };
            timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
            timer.Start();
            Dispatcher.PushFrame(frame);
        }
    }

    public static async Task WaitUntil(Func<bool> done, string what)
    {
        var limit = DateTime.UtcNow.AddSeconds(10);
        while (!done())
        {
            Assert.IsLessThan(limit, DateTime.UtcNow, $"時間切れ: {what}");
            await Task.Delay(20);
        }
    }
}

/// <summary>届くときと返事が来るときを、テストから決められる通り道。</summary>
internal sealed class ManualChannel : ICommentChannel
{
    private TaskCompletionSource<bool>? _reply;
    private Comment? _sending;

    public bool IsConnected
    {
        get;
        set { field = value; ConnectionChanged?.Invoke(); }
    } = true;

    public event Action? ConnectionChanged;
    public event Action<Comment>? Arrived;

    public Task<bool> SendAsync(Comment comment)
    {
        if (!IsConnected) return Task.FromResult(false);
        _sending = comment;
        _reply = new TaskCompletionSource<bool>();
        return _reply.Task;
    }

    public void FromOther(Comment comment) => Arrived?.Invoke(comment);
    public void Deliver() => Arrived?.Invoke(_sending!);
    public void Reply(bool sent) => _reply!.SetResult(sent);
}

/// <summary>テストの中だけで動く中継サーバー。</summary>
internal sealed class Broker : IAsyncDisposable
{
    private MqttServer? _server;

    public int Port { get; } = FreePort();
    public int Disconnections;

    public async Task StartAsync()
    {
        var factory = new MqttServerFactory();
        _server = factory.CreateMqttServer(factory.CreateServerOptionsBuilder()
            .WithDefaultEndpoint()
            .WithDefaultEndpointBoundIPAddress(IPAddress.Loopback)
            .WithDefaultEndpointBoundIPV6Address(IPAddress.IPv6None)
            .WithDefaultEndpointPort(Port).Build());
        _server.ClientDisconnectedAsync += _ => { Interlocked.Increment(ref Disconnections); return Task.CompletedTask; };
        await _server.StartAsync();
    }

    public async Task StopAsync()
    {
        if (_server is null) return;
        await _server.StopAsync();
        _server.Dispose();
        _server = null;
    }

    public async ValueTask DisposeAsync() => await StopAsync();

    private static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}
