using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using Hohoemi.Core;

namespace Hohoemi.Tests;

[TestClass]
public class MqttTests
{
    private static MqttChannel Join(Broker broker, string user)
    {
        var channel = new MqttChannel(new ConnectionSettings("127.0.0.1", broker.Port, "team"), user,
            TimeSpan.FromMilliseconds(100));
        channel.Start();
        return channel;
    }

    [TestMethod, TestCategory("T02")]
    public async Task T02_送ったコメントが全員に届く()
    {
        await using var broker = new Broker();
        await broker.StartAsync();
        await using var a = Join(broker, "a");
        await using var b = Join(broker, "b");
        var (atA, atB) = (new ConcurrentQueue<Comment>(), new ConcurrentQueue<Comment>());
        a.Arrived += atA.Enqueue;
        b.Arrived += atB.Enqueue;
        await Support.WaitUntil(() => a.IsConnected && b.IsConnected, "接続");

        var comment = new Comment("a", "それな", "laugh");
        Assert.IsTrue(await a.SendAsync(comment));
        await Support.WaitUntil(() => !atA.IsEmpty && !atB.IsEmpty, "到着");
        Assert.AreEqual(comment, atA.Single());
        Assert.AreEqual(comment, atB.Single());
    }

    [TestMethod, TestCategory("T08"), TestCategory("F3")]
    public async Task T08_F3_中継サーバーが止まったら送れたことにしない()
    {
        await using var broker = new Broker();
        await broker.StartAsync();
        await using var a = Join(broker, "a");
        await Support.WaitUntil(() => a.IsConnected, "接続");

        await broker.StopAsync();
        Assert.IsFalse(await a.SendAsync(new Comment("a", "止まった直後")));
        await Support.WaitUntil(() => !a.IsConnected, "切断に気づく");
        Assert.IsFalse(await a.SendAsync(new Comment("a", "気づいた後")));
    }

    [TestMethod, TestCategory("T08"), TestCategory("F3")]
    [DataRow(true, DisplayName = "送った直後に切れる")]
    [DataRow(false, DisplayName = "返事が来ないまま")]
    public async Task T08_F3_届いたと返事が来なければ送れたことにしない(bool close)
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var server = AnswerAllButCommentsAsync(listener, close);
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        await using (var a = new MqttChannel(new ConnectionSettings("127.0.0.1", port, "team"), "a",
            TimeSpan.FromMinutes(1), TimeSpan.FromSeconds(1)))
        {
            a.Start();
            await Support.WaitUntil(() => a.IsConnected, "接続");
            Assert.IsFalse(await a.SendAsync(new Comment("a", "届いたか分からない")));
        }
        await server;
    }

    /// <summary>接続と受信の登録には返事をし、コメントには返事をしない中継サーバー。</summary>
    private static async Task AnswerAllButCommentsAsync(TcpListener listener, bool close)
    {
        using var client = await listener.AcceptTcpClientAsync();
        var stream = client.GetStream();
        var packet = new byte[4096];
        try
        {
            while (await stream.ReadAsync(packet) > 0)
            {
                switch (packet[0] >> 4)
                {
                    case 1: await stream.WriteAsync(new byte[] { 0x20, 2, 0, 0 }); break;
                    case 8: await stream.WriteAsync(new byte[] { 0x90, 3, packet[2], packet[3], 2 }); break;
                    case 3 when close: return;
                }
            }
        }
        catch (IOException) { } // 相手が先に切った
    }

    [TestMethod, TestCategory("T13")]
    public async Task T13_中継サーバーが戻ると自動でつながる()
    {
        await using var broker = new Broker();
        await using var a = Join(broker, "a"); // サーバーより先に開いてもよい
        var arrived = new ConcurrentQueue<Comment>();
        a.Arrived += arrived.Enqueue;
        await Task.Delay(200);
        Assert.IsFalse(a.IsConnected);

        for (var round = 1; round <= 2; round++)
        {
            await broker.StartAsync();
            await Support.WaitUntil(() => a.IsConnected, "接続");
            Assert.IsTrue(await a.SendAsync(new Comment("a", "戻った")));
            await Support.WaitUntil(() => arrived.Count == round, "到着");
            await broker.StopAsync();
            await Support.WaitUntil(() => !a.IsConnected, "切断に気づく");
        }
    }

    [TestMethod, TestCategory("T15")]
    public async Task T15_同じユーザー名の2人がどちらも切られない()
    {
        await using var broker = new Broker();
        await broker.StartAsync();
        await using var a = Join(broker, "same");
        await using var b = Join(broker, "same");
        await Support.WaitUntil(() => a.IsConnected && b.IsConnected, "接続");
        await Task.Delay(500);
        Assert.AreEqual(0, broker.Disconnections);
        Assert.IsTrue(await a.SendAsync(new Comment("same", "1")));
        Assert.IsTrue(await b.SendAsync(new Comment("same", "2")));
    }
}
