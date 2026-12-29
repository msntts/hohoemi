using System.Text.Json;

namespace Hohoemi.Core;

/// <summary>接続先。旧版の hohoemi.conf をそのまま読める。</summary>
public sealed record ConnectionSettings(string Host, int Port, string Channel, bool IsMock = false)
{
    public static ConnectionSettings Load(string path)
    {
        var values = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(path),
            new JsonSerializerOptions { ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true })
            ?? throw new InvalidDataException("設定が空です");

        string Get(string key) => values.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value)
            ? value : throw new InvalidDataException($"{key} がありません");

        return Get("Type") switch
        {
            "Mock" => new ConnectionSettings("", 0, "", IsMock: true),
            "Mqtt" => new ConnectionSettings(Get("IP"),
                int.TryParse(Get("Port"), out var port) ? port : throw new InvalidDataException("Port は数字で書いてください"),
                Get("Channel")),
            var type => throw new InvalidDataException($"知らない Type です: {type}"),
        };
    }

    public ICommentChannel CreateChannel(string user) =>
        IsMock ? new LoopbackChannel() : new MqttChannel(this, user);
}
