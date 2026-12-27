using NewsAggregator.Application.Features.Articles.Commands.Rate;
using NewsAggregator.Application.Features.Articles.Queries.GetAll;
using NewsAggregator.Application.Features.Articles.Queries.GetArticleById;
using NewsAggregator.Application.Features.Users.Queries.GetFeed;
using NewsAggregator.Domain.Entities;

namespace NewsAggregator.Tests;

public sealed class ShowRatingsTests : IDisposable
{
    private static readonly DateTime Today = new(2026, 1, 10, 12, 0, 0, DateTimeKind.Utc);

    private readonly TestApp _app = new();
    private readonly Source _source = new("Test source", "https://example.com/rss");

    public void Dispose() => _app.Dispose();

    private Article Article(string title, int? rating, DateTime publishedAt)
    {
        var article = new Article(title, "Text", $"https://a/{title}", publishedAt, _source.Id);

        if (rating is not null)
        {
            article.Rate(rating.Value, $"Reason for {title}", publishedAt);
        }

        return article;
    }

    private async Task<IEnumerable<string>> Titles(ArticleSort sort, int page = 1, int size = 10)
    {
        var result = await _app.Send(new GetAllArticlesQuery(page, size, sort));

        return result.Value!.articles.Select(x => x.Title);
    }

    private async Task<IEnumerable<string>> Feed()
    {
        var result = await _app.Send(new GetFeedQuery(Guid.NewGuid()));

        return result.Value!.Select(x => x.Title);
    }

    [Fact]
    public async Task Article_shows_its_rating_as_soon_as_it_is_rated()
    {
        var article = Article("a", null, Today);
        await _app.Add(_source, article);

        // this answer gets cached, rating must clear it
        var before = await _app.Send(new GetArticleByIdQuery(article.Id));
        Assert.Null(before.Value!.Rating);

        await _app.Send(new RateArticleCommand(article.Id));

        var after = await _app.Send(new GetArticleByIdQuery(article.Id));
        Assert.Equal(7, after.Value!.Rating);
        Assert.Equal("Solid article", after.Value.RatingReason);
    }

    [Fact]
    public async Task Sort_by_rating_shows_best_first_and_unrated_last()
    {
        await _app.Add(
            _source,
            Article("unrated", null, Today),
            Article("bad", 2, Today),
            Article("good-old", 9, Today.AddDays(-1)),
            Article("good-new", 9, Today));

        Assert.Equal(["good-new", "good-old", "bad", "unrated"], await Titles(ArticleSort.Rating));
        Assert.Equal(["bad", "unrated"], await Titles(ArticleSort.Rating, page: 2, size: 2));
    }

    [Fact]
    public async Task Each_sort_has_its_own_cache()
    {
        var best = Article("best", 9, Today);
        var newest = Article("newest", 1, Today);

        await _app.Add(_source, best);
        await Task.Delay(20);
        await _app.Add(newest);

        Assert.Equal(["newest", "best"], await Titles(ArticleSort.Newest));
        Assert.Equal(["best", "newest"], await Titles(ArticleSort.Rating));
    }

    [Fact]
    public async Task Feed_shows_the_best_articles_of_a_day_first()
    {
        await _app.Add(
            _source,
            Article("bad", 2, Today.AddHours(3)),
            Article("unrated", null, Today.AddHours(2)),
            Article("good", 9, Today));

        Assert.Equal(["good", "unrated", "bad"], await Feed());
    }

    [Fact]
    public async Task Feed_shows_todays_news_before_a_great_old_article()
    {
        await _app.Add(
            _source,
            Article("great-old", 10, Today.AddDays(-1)),
            Article("poor-today", 2, Today));

        Assert.Equal(["poor-today", "great-old"], await Feed());
    }
}