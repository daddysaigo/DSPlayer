using System.IO;
using DSPlayer.Models;
using DSPlayer.Services;
using DSPlayer.Services.Bbs;
using Xunit;

namespace DSPlayer.Tests;

public sealed class PlayerLogTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("dsplayer-log-").FullName;
    private string LogFile => Path.Combine(_dir, "player.log");

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact]
    public void Dispose_FlushesEverythingInOrder()
    {
        using (var log = new PlayerLog(LogFile))
            for (var i = 0; i < 500; i++)
                log.Write("line " + i);

        var lines = File.ReadAllLines(LogFile);
        Assert.Equal(Enumerable.Range(0, 500).Select(i => "line " + i), lines.Select(l => l[24..]));
    }

    [Fact]
    public async Task TwoPlayers_ShareTheFileWithoutLosingLines()
    {
        await Task.WhenAll(Enumerable.Range(0, 2).Select(p => Task.Run(async () =>
        {
            using var log = new PlayerLog(LogFile);
            for (var i = 0; i < 40; i++)
            {
                log.Write(p + ":" + i);
                await Task.Delay(1);
            }
        })));

        Assert.Equal(80, File.ReadAllLines(LogFile).Length);
    }

    [Fact]
    public void OversizedLog_IsMovedAside()
    {
        File.WriteAllText(LogFile, new string('x', 200));
        using (var log = new PlayerLog(LogFile, maxBytes: 100))
            log.Write("fresh");

        Assert.EndsWith("fresh", Assert.Single(File.ReadAllLines(LogFile)));
        Assert.Equal(200, new FileInfo(LogFile + ".old").Length);
    }

    [Fact]
    public void Throttle_LimitsMessagesThatDifferOnlyInNumbers()
    {
        var t = new LogThrottle();
        var now = new DateTime(2026, 12, 24, 0, 0, 0, DateTimeKind.Utc);
        var kept = Enumerable.Range(0, 100)
            .Count(i => t.Filter($"Invalid video timestamp: -{i}.5 -> -{i}.6", now) is not null);

        Assert.Equal(LogThrottle.MaxPerWindow, kept);
        Assert.Equal("Audio underrun", t.Filter("Audio underrun", now));
        Assert.Equal("Invalid video timestamp: -7.5 -> -7.6 (+97 similar skipped)",
            t.Filter("Invalid video timestamp: -7.5 -> -7.6", now + LogThrottle.Window));
    }

    [Fact]
    public void CommentHeader_NotifiesOnceWhenSettingsChange()
    {
        var item = new CommentItem(
            new BbsPost { Number = 5, Name = "n", DateId = "2026/12/24 ID:Ab12Xy" }, new AppSettings());
        var changed = new List<string?>();
        item.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        item.IdCount = 3;
        item.IdCount = 3;
        Assert.Equal(new[] { nameof(CommentItem.Header) }, changed);
        Assert.Equal(("Ab12Xy", 3), (item.Header.PosterId, item.Header.IdCount));

        changed.Clear();
        item.RefreshHeader(new AppSettings { ShowResName = false, ShowResDate = false });
        Assert.Single(changed, nameof(CommentItem.Header));
        Assert.Equal(3, item.Header.IdCount);
    }
}
