using System.Collections.Concurrent;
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
