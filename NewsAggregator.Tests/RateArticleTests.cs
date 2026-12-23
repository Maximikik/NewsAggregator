using Microsoft.EntityFrameworkCore;
using NewsAggregator.Application.Common.Ai;
using NewsAggregator.Application.Features.Articles.Commands.Rate;
using NewsAggregator.Domain.Entities;

namespace NewsAggregator.Tests;

public sealed class RateArticleTests : IDisposable
{
    private readonly TestApp _app = new();
    private readonly Article _article = new("Title", "Text", "https://a/1", DateTime.UtcNow, Guid.NewGuid());

    public void Dispose() => _app.Dispose();

    private Task<Article> Reload()
        => _app.Db(db => db.Articles.SingleAsync(x => x.Id == _article.Id));

    [Fact]
    public async Task Saves_the_rating()
    {
        await _app.Add(_article);

        var result = await _app.Send(new RateArticleCommand(_article.Id));

        Assert.True(result.IsSuccess);

        var article = await Reload();
        Assert.Equal(7, article.Rating);
        Assert.Equal("Solid article", article.RatingReason);
        Assert.NotNull(article.RatedAt);
    }

    [Fact]
    public async Task Does_not_pay_twice_for_the_same_article()
    {
        await _app.Add(_article);

        await _app.Send(new RateArticleCommand(_article.Id));
        await _app.Send(new RateArticleCommand(_article.Id));

        Assert.Equal(1, _app.Rater.Calls);
    }

    [Fact]
    public async Task Throws_when_the_api_is_down_so_the_worker_retries()
    {
        await _app.Add(_article);
        _app.Rater.IsDown = true;

        await Assert.ThrowsAsync<RatingUnavailableException>(
            () => _app.Send(new RateArticleCommand(_article.Id)));

        Assert.Null((await Reload()).Rating);
    }

    [Fact]
    public async Task Fails_when_the_article_does_not_exist()
    {
        var result = await _app.Send(new RateArticleCommand(Guid.NewGuid()));

        Assert.True(result.IsFailure);
        Assert.Equal(0, _app.Rater.Calls);
    }
}