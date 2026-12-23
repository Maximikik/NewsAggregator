using FluentValidation;
using NewsAggregator.Application.Features.Sources.Create;

namespace NewsAggregator.Tests;

public sealed class CreateSourceTests : IDisposable
{
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    [Theory]
    [InlineData("")]
    [InlineData("not a url")]
    [InlineData("ftp://8.8.8.8/rss")]
    [InlineData("http://localhost/rss")]
    [InlineData("http://127.0.0.1/rss")]
    [InlineData("http://10.0.0.1/rss")]
    [InlineData("http://172.16.0.1/rss")]
    [InlineData("http://192.168.1.1/rss")]
    [InlineData("http://169.254.169.254/rss")]
    [InlineData("http://[::1]/rss")]
    [InlineData("http://[::ffff:10.0.0.1]/rss")]
    public async Task Rejects_invalid_and_private_urls(string url)
    {
        await Assert.ThrowsAsync<ValidationException>(
            () => _app.Send(new CreateSourceCommand("Name", url)));
    }

    [Fact]
    public async Task Accepts_a_public_url()
    {
        // an IP address, so the test needs no internet
        var result = await _app.Send(new CreateSourceCommand("Name", "http://8.8.8.8/rss"));

        Assert.True(result.IsSuccess);
    }
}