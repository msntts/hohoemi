using System.Buffers;
using MQTTnet;
using MQTTnet.Formatter;
using MQTTnet.Protocol;

namespace Hohoemi.Core;

/// <summary>MQTT でコメントをやり取りする。切れたら、つながるまでつなぎ直す。</summary>
public sealed class MqttChannel : ICommentChannel, IAsyncDisposable
{
    private readonly IMqttClient _client = new MqttClientFactory().CreateMqttClient();
    private readonly MqttClientOptions _options;
    private readonly string _topic;
    private readonly TimeSpan _retryInterval;
    private readonly TimeSpan _timeout;
    private readonly CancellationTokenSource _stop = new();
    private Task _loop = Task.CompletedTask;
    private volatile bool _isConnected;

    public MqttChannel(ConnectionSettings settings, string user, TimeSpan? retryInterval = null,
        TimeSpan? timeout = null)
    {
        _topic = settings.Channel;
        _retryInterval = retryInterval ?? TimeSpan.FromSeconds(2);
        _timeout = timeout ?? TimeSpan.FromSeconds(5);
        _options = new MqttClientOptionsBuilder()
            .WithTcpServer(settings.Host, settings.Port)
            .WithProtocolVersion(MqttProtocolVersion.V311)
            // 同じ名前の人が同じチャンネルにいても、互いを切らないよう毎回変える
            .WithClientId($"{user}-{Guid.NewGuid():N}")
            .WithKeepAlivePeriod(TimeSpan.FromSeconds(5))
            .WithTimeout(_timeout)
            .Build();

        _client.ApplicationMessageReceivedAsync += e =>
        {
            Arrived?.Invoke(CommentPayload.FromBytes(e.ApplicationMessage.Payload.ToArray()));
            return Task.CompletedTask;
        };
        _client.DisconnectedAsync += _ =>
        {
            SetConnected(false);
            return Task.CompletedTask;
        };
    }

    public bool IsConnected => _isConnected;
    public event Action? ConnectionChanged;
    public event Action<Comment>? Arrived;

    public void Start() => _loop = Task.Run(KeepConnectedAsync);

    public async Task<bool> SendAsync(Comment comment)
    {
        if (!IsConnected) return false;
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
            timeout.CancelAfter(_timeout);
            // 中継サーバーが受け取ったと返事をするまで待つ
            var result = await _client.PublishAsync(new MqttApplicationMessageBuilder()
                .WithTopic(_topic)
                .WithPayload(CommentPayload.ToBytes(comment))
                .WithQualityOfServiceLevel(MqttQualityOfServiceLevel.ExactlyOnce)
                .Build(), timeout.Token).ConfigureAwait(false);
            return result.IsSuccess;
        }
        catch (Exception)
        {
            // 理由が何であれ、届いたと確かめられなければ送れていない扱いにする
            return false;
        }
    }

    private async Task KeepConnectedAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            try
            {
                if (!_client.IsConnected)
                {
                    await _client.ConnectAsync(_options, _stop.Token).ConfigureAwait(false);
                    await _client.SubscribeAsync(_topic, MqttQualityOfServiceLevel.ExactlyOnce, _stop.Token)
                        .ConfigureAwait(false);
                    SetConnected(_client.IsConnected);
                }
            }
            catch (Exception) when (!_stop.IsCancellationRequested)
            {
                // 受信の登録だけ失敗したときも、次の回で最初からやり直す
                if (_client.IsConnected) await _client.TryDisconnectAsync().ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            try { await Task.Delay(_retryInterval, _stop.Token).ConfigureAwait(false); }
            catch (OperationCanceledException) { return; }
        }
    }

    private void SetConnected(bool value)
    {
        if (_isConnected == value) return;
        _isConnected = value;
        ConnectionChanged?.Invoke();
    }

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync().ConfigureAwait(false);
        await _loop.ConfigureAwait(false);
        if (_client.IsConnected) await _client.TryDisconnectAsync().ConfigureAwait(false);
        _client.Dispose();
    }
}
