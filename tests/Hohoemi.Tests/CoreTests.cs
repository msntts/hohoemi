using System.Text;
using System.Text.Json;
using Hohoemi.Core;

namespace Hohoemi.Tests;

[TestClass]
public class CoreTests
{
    [TestMethod, TestCategory("T02")]
    public void T02_旧版の形式で届いたコメントを読める()
    {
        // 旧版 HohoemiPayload.ToBytes が作る形
        var bytes = Encoding.UTF8.GetBytes(
            $$"""{"Sender":"taro","Message":"{{Convert.ToBase64String(Encoding.UTF8.GetBytes("こんにちは"))}}"}""");
        Assert.AreEqual(new Comment("taro", "こんにちは"), CommentPayload.FromBytes(bytes));
    }

    [TestMethod, TestCategory("T02")]
    public void T02_旧版が読める形式で送る()
    {
        using var json = JsonDocument.Parse(CommentPayload.ToBytes(new Comment("taro", "👏", "clap")));
        Assert.AreEqual("taro", json.RootElement.GetProperty("Sender").GetString());
        Assert.AreEqual("👏", Encoding.UTF8.GetString(json.RootElement.GetProperty("Message").GetBytesFromBase64()));
    }

    [TestMethod, TestCategory("T02")]
    public void T02_知らない形式でもそのまま流す()
    {
        foreach (var text in new[] { "ただの文字", "123", "null", "[]", "{\"Message\":\"%%\"}", "{\"Message\":5}" })
            Assert.AreEqual(text, CommentPayload.FromBytes(Encoding.UTF8.GetBytes(text)).Text);
    }

    [TestMethod, TestCategory("T02")]
    public void T02_長すぎる文や改行は1行に収める()
    {
        var comment = CommentPayload.FromBytes(CommentPayload.ToBytes(new Comment("a", "1\r\n2" + new string('x', 5000))));
        Assert.StartsWith("1 2", comment.Text);
        Assert.AreEqual(200, comment.Text.Length);
    }

    [TestMethod, TestCategory("T18")]
    public void T18_おかしな色の指定は白で流す()
    {
        foreach (var color in new[] { "red", "#12", "#GGGGGG", "#FFFFFF\n", "", "sc#1,1,1,1" })
            Assert.IsNull(CommentPayload.FromBytes(CommentPayload.ToBytes(new Comment("a", "b", null, color))).Color, color);
        Assert.AreEqual("#12abEF",
            CommentPayload.FromBytes(CommentPayload.ToBytes(new Comment("a", "b", null, "#12abEF"))).Color);
    }

    [TestMethod, TestCategory("T02")]
    public void T02_旧版の設定ファイルを読める()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, """
                { "Type": "Mqtt", "Channel": "team", // コメント付きでもよい
                  "IP": "127.0.0.1", "Port": "1883" }
                """);
            Assert.AreEqual(new ConnectionSettings("127.0.0.1", 1883, "team"), ConnectionSettings.Load(path));

            File.WriteAllText(path, """{ "Type": "Mqtt", "IP": "127.0.0.1", "Port": "1883" }""");
            Assert.Contains("Channel", Assert.ThrowsExactly<InvalidDataException>(() => ConnectionSettings.Load(path)).Message);
        }
        finally { File.Delete(path); }
    }

    [TestMethod, TestCategory("T03")]
    public void T03_保存すると名前と本文がファイルに残る()
    {
        var path = Path.GetTempFileName();
        try
        {
            var history = new History();
            history.Add(new Comment("Aさん", "それな👏"), new DateTime(2026, 12, 29, 10, 0, 0));
            history.Save(path);
            Assert.AreEqual("2026-12-29 10:00:00\tAさん\tそれな👏", File.ReadAllLines(path).Single());
        }
        finally { File.Delete(path); }
    }

    [TestMethod, TestCategory("T09")]
    public void T09_前のコメントと重ならない段に流れる()
    {
        const double screen = 1920, cross = 6;
        var random = new Random(1);
        for (var round = 0; round < 100; round++)
        {
            var lanes = new LaneAllocator(60, screen, TimeSpan.FromSeconds(cross));
            var all = new List<(double Start, double Width, int Lane, int Span)>();
            var now = 0.0;
            for (var i = 0; i < 25; i++)
            {
                now += random.NextDouble();
                var (width, span) = (60 + random.NextDouble() * 1200, random.Next(1, 5));
                all.Add((now, width, lanes.Allocate(TimeSpan.FromSeconds(now), width, span), span));
            }

            double Left((double Start, double Width, int Lane, int Span) c, double at) =>
                screen - (screen + c.Width) * (at - c.Start) / cross;

            foreach (var a in all)
            foreach (var b in all.Where(b => b.Start > a.Start && a.Lane < b.Lane + b.Span && b.Lane < a.Lane + a.Span))
                for (var at = b.Start; at <= a.Start + cross; at += 0.1)
                    Assert.IsLessThanOrEqualTo(Left(b, at) + 0.01, Left(a, at) + a.Width, "前のコメントに重なった");
        }
    }
}
