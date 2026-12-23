using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using DSPlayer.Services.Bbs;
using Xunit;

namespace DSPlayer.Tests;

public class BbsClientCacheTests
{
    private const string Line1 = "a<>sage<>2026/12/24(木) 12:00:00 ID:Ab12Xy<>one<>title\n";
    private const string Line2 = "b<>sage<>2026/12/24(木) 12:00:07 ID:Cd34Zw<>two<>\n";
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 3, 0, 30, TimeSpan.Zero);

    private readonly BbsThreadRef _thread =
        BbsThreadRef.TryParse("https://bbs.example.com/test/read.cgi/board/1797952799/")!;

    public BbsClientCacheTests() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    [Fact]
    public async Task NotModified_ReturnsPreviousResult()
    {
        var server = new FakeServer(_ => Dat(Line1, etag: "\"v1\""), _ => new(HttpStatusCode.NotModified));
        using var client = new BbsClient(new HttpClient(server));

        var first = await client.FetchAsync(_thread);
        var second = await client.FetchAsync(_thread);

        Assert.Empty(server.Requests[0].Headers.IfNoneMatch);
        Assert.Equal("\"v1\"", Assert.Single(server.Requests[1].Headers.IfNoneMatch).ToString());
        Assert.Same(first, second);
        Assert.Equal("one", Assert.Single(second.Posts).BodyText);
    }

    [Fact]
    public async Task SameBytes_AreNotParsedAgain_AndNewPostsAreSeen()
    {
        var server = new FakeServer(_ => Dat(Line1), _ => Dat(Line1), _ => Dat(Line1 + Line2));
        using var client = new BbsClient(new HttpClient(server));

        var first = await client.FetchAsync(_thread);
        Assert.Same(first, await client.FetchAsync(_thread));

        var third = await client.FetchAsync(_thread);
        Assert.Equal(new[] { "one", "two" }, third.Posts.Select(p => p.BodyText));
        Assert.Equal("Cd34Zw", third.Posts[1].PosterId);
    }

    [Theory]
    [InlineData(1, false)] // another res could still land in the same second
    [InlineData(20, true)]
    public async Task LastModified_IsUsedOnlyOnceItsSecondHasPassed(int ageSeconds, bool conditional)
    {
        var server = new FakeServer(
            _ => Dat(Line1, modified: Now.AddSeconds(-ageSeconds)), _ => Dat(Line1 + Line2));
        using var client = new BbsClient(new HttpClient(server));

        await client.FetchAsync(_thread);
        var second = await client.FetchAsync(_thread);

        Assert.Equal(conditional, server.Requests[1].Headers.IfModifiedSince is not null);
        Assert.Equal(2, second.Posts.Count);
    }

    [Fact]
    public async Task AnotherThread_DoesNotReuseTheCache()
    {
        var server = new FakeServer(_ => Dat(Line1, etag: "\"v1\""), _ => Dat(Line2, etag: "\"v1\""));
        using var client = new BbsClient(new HttpClient(server));

        await client.FetchAsync(_thread);
        var other = await client.FetchAsync(_thread.WithThread("1797952800"));

        Assert.Empty(server.Requests[1].Headers.IfNoneMatch);
        Assert.Equal("two", Assert.Single(other.Posts).BodyText);
    }

    [Fact]
    public async Task DefaultClient_AsksForCompression_AndDecodesIt()
    {
        using var listener = new HttpListener();
        var port = Random.Shared.Next(20000, 60000);
        listener.Prefixes.Add($"http://127.0.0.1:{port}/");
        listener.Start();
        string? accept = null;
        var serve = Task.Run(async () =>
        {
            var ctx = await listener.GetContextAsync();
            accept = ctx.Request.Headers["Accept-Encoding"];
            ctx.Response.ContentType = "text/plain; charset=Shift_JIS";
            ctx.Response.AddHeader("Content-Encoding", "gzip");
            await using (var gz = new GZipStream(ctx.Response.OutputStream, CompressionLevel.Fastest))
                await gz.WriteAsync(Encoding.GetEncoding("shift_jis").GetBytes(Line1));
            ctx.Response.Close();
        });

        using var client = new BbsClient();
        var result = await client.FetchAsync(
            BbsThreadRef.TryParse($"http://127.0.0.1:{port}/test/read.cgi/board/1797952799/")!);
        await serve;

        Assert.Contains("gzip", accept);
        Assert.Equal("one", Assert.Single(result.Posts).BodyText);
    }

    private static HttpResponseMessage Dat(string text, string? etag = null, DateTimeOffset? modified = null)
    {
        var content = new ByteArrayContent(Encoding.GetEncoding("shift_jis").GetBytes(text));
        content.Headers.ContentType = MediaTypeHeaderValue.Parse("text/plain; charset=Shift_JIS");
        content.Headers.LastModified = modified;
        var resp = new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
        resp.Headers.Date = Now;
        if (etag is not null) resp.Headers.ETag = EntityTagHeaderValue.Parse(etag);
        return resp;
    }

    private sealed class FakeServer(params Func<HttpRequestMessage, HttpResponseMessage>[] replies)
        : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Requests.Add(request);
            return Task.FromResult(replies[Requests.Count - 1](request));
        }
    }
}
