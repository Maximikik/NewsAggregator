using Microsoft.EntityFrameworkCore;
using NewsAggregator.Application.Features.Users.Commands.LikeArticle;
using NewsAggregator.Application.Features.Users.Queries.GetFeed;
using NewsAggregator.Domain.Entities;

namespace NewsAggregator.Tests;

public sealed class LikeAndFeedTests : IDisposable
{
    private readonly TestApp _app = new();
    private readonly User _user = new("user@example.com", "hash");
    private readonly Article _oldTech;
    private readonly Article _newSport;

    public LikeAndFeedTests()
    {
        var source = new Source("Test source", "https://example.com/rss");
        var tech = new Category("Tech");
        var sport = new Category("Sport");

        _oldTech = new Article("Old tech", "Text", "https://a/1", DateTime.UtcNow.AddDays(-5), source.Id);
        _oldTech.AddCategory(tech);

        _newSport = new Article("New sport", "Text", "https://a/2", DateTime.UtcNow, source.Id);
        _newSport.AddCategory(sport);

        _app.Add(_user, source, tech, sport, _oldTech, _newSport).GetAwaiter().GetResult();
    }

    public void Dispose() => _app.Dispose();

    [Fact]
    public async Task Feed_without_likes_shows_newest_first()
    {
        var feed = await _app.Send(new GetFeedQuery(_user.Id));

        Assert.Equal(["New sport", "Old tech"], feed.Value!.Select(x => x.Title));
    }

    [Fact]
    public async Task Liked_category_moves_to_the_top_of_the_feed()
    {
        await _app.Send(new LikeArticleCommand(_user.Id, _oldTech.Id));

        var feed = await _app.Send(new GetFeedQuery(_user.Id));

        Assert.Equal(["Old tech", "New sport"], feed.Value!.Select(x => x.Title));
    }

    [Fact]
    public async Task Liking_twice_counts_once()
    {
        await _app.Send(new LikeArticleCommand(_user.Id, _oldTech.Id));
        await _app.Send(new LikeArticleCommand(_user.Id, _oldTech.Id));

        Assert.Equal(1, await _app.Db(db => db.UserArticleLikes.CountAsync()));
        Assert.Equal(1, await _app.Db(db => db.UserCategoryPreferences.CountAsync()));
    }

    [Fact]
    public async Task Liking_a_missing_article_fails()
    {
        var result = await _app.Send(new LikeArticleCommand(_user.Id, Guid.NewGuid()));

        Assert.True(result.IsFailure);
        Assert.Equal("not_found", result.Error!.Code);
    }
}