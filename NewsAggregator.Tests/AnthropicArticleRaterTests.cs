using Microsoft.Extensions.Options;
using NewsAggregator.Application.Common.Ai;
using NewsAggregator.Infrastructure.Ai;
using System.Net;
using System.Text.Json;

namespace NewsAggregator.Tests;

public sealed class AnthropicArticleRaterTests
{
    private sealed class FakeHttp(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public HttpRequestMessage? Request { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Request = request;
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body) });
        }
    }

    private static FakeHttp Reply(string text)
        => new(HttpStatusCode.OK, JsonSerializer.Serialize(new { content = new[] { new { type = "text", text } } }));

    private static Task<ArticleRating> Rate(HttpMessageHandler http, string apiKey = "test-key")
        => new AnthropicArticleRater(new HttpClient(http), Options.Create(new LlmOptions { ApiKey = apiKey }))
            .RateAsync("Title", "Text", CancellationToken.None);

    [Theory]
    [InlineData("""{"score": 8, "reason": "Good"}""")]
    [InlineData("""Here you go: {"score": 8, "reason": "Good"} Enjoy!""")]
    public async Task Reads_the_rating(string reply)
    {
        var http = Reply(reply);

        var rating = await Rate(http);

        Assert.Equal(new ArticleRating(8, "Good"), rating);
        Assert.Equal("test-key", http.Request!.Headers.GetValues("x-api-key").Single());
    }

    [Theory]
    [InlineData("I can't rate this")]
    [InlineData("""{"score": 0, "reason": "x"}""")]
    [InlineData("""{"score": 11, "reason": "x"}""")]
    public async Task Rejects_a_bad_answer(string reply)
        => await Assert.ThrowsAsync<RatingUnavailableException>(() => Rate(Reply(reply)));

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task Reports_api_errors_as_unavailable(HttpStatusCode status)
        => await Assert.ThrowsAsync<RatingUnavailableException>(() => Rate(new FakeHttp(status, "{}")));

    [Fact]
    public async Task Does_not_call_the_api_without_a_key()
    {
        var http = Reply("{}");

        await Assert.ThrowsAsync<RatingUnavailableException>(() => Rate(http, apiKey: ""));

        Assert.Null(http.Request);
    }
}