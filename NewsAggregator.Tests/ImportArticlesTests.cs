using Microsoft.EntityFrameworkCore;
using NewsAggregator.Application.Common.Models;
using NewsAggregator.Application.Features.Articles.Commands.Import;
using NewsAggregator.Application.Features.Articles.Commands.Rate;
using NewsAggregator.Application.Features.Articles.Queries.GetAll;
using NewsAggregator.Domain.Entities;

namespace NewsAggregator.Tests;

public sealed class ImportArticlesTests : IDisposable
{
    private readonly TestApp _app = new();
    private readonly Source _source = new("Test source", "https://example.com/rss");

    public void Dispose() => _app.Dispose();

    private static RssArticleModel Item(string url, string title = "Title", string description = "Text")
        => new(title, description, url, DateTime.UtcNow, ["Tech"]);

    private Task<List<Article>> Articles()
        => _app.Db(db => db.Articles.ToListAsync());

    [Fact]
    public async Task Saves_articles_and_queues_a_rating_for_each()
    {
        await _app.Add(_source);
        _app.Rss.Items.AddRange([Item("https://a/1"), Item("https://a/2")]);

        var result = await _app.Send(new ImportArticlesCommand(_source.Id));

        Assert.True(result.IsSuccess);

        var articles = await Articles();
        Assert.Equal(2, articles.Count);
        Assert.Equal(
            articles.Select(x => x.Id).Order(),
            _app.Publisher.Messages.Cast<RateArticleCommand>().Select(x => x.ArticleId).Order());
    }

    [Fact]
    public async Task Does_not_queue_ratings_without_an_api_key()
    {
        await _app.Add(_source);
        _app.Rater.IsAvailable = false;
        _app.Rss.Items.Add(Item("https://a/1"));

        await _app.Send(new ImportArticlesCommand(_source.Id));

        Assert.Single(await Articles());
        Assert.Empty(_app.Publisher.Messages);
    }

    [Fact]
    public async Task Importing_twice_does_not_create_duplicates()
    {
        await _app.Add(_source);
        _app.Rss.Items.Add(Item("https://a/1"));

        await _app.Send(new ImportArticlesCommand(_source.Id));
        await _app.Send(new ImportArticlesCommand(_source.Id));

        Assert.Single(await Articles());
        Assert.Single(_app.Publisher.Messages);
    }

    [Fact]
    public async Task Skips_broken_and_repeated_items()
    {
        await _app.Add(_source);
        _app.Rss.Items.AddRange(
        [
            Item("https://a/1"),
            Item("https://a/1"),
            Item("https://a/2", title: ""),
            Item("")
        ]);

        await _app.Send(new ImportArticlesCommand(_source.Id));

        Assert.Single(await Articles());
    }

    [Fact]
    public async Task Cuts_text_that_is_too_long_for_the_database()
    {
        await _app.Add(_source);
        _app.Rss.Items.Add(Item("https://a/1", new string('t', 900), new string('d', 9000)));

        await _app.Send(new ImportArticlesCommand(_source.Id));

        var article = Assert.Single(await Articles());
        Assert.Equal(500, article.Title.Length);
        Assert.Equal(4000, article.Description.Length);
    }

    [Fact]
    public async Task Fails_when_the_source_does_not_exist()
    {
        var result = await _app.Send(new ImportArticlesCommand(Guid.NewGuid()));

        Assert.True(result.IsFailure);
        Assert.Equal("not_found", result.Error!.Code);
    }

    [Fact]
    public async Task Clears_the_cached_article_list()
    {
        await _app.Add(_source);
        _app.Rss.Items.Add(Item("https://a/1"));

        var before = await _app.Send(new GetAllArticlesQuery(1, 10));
        await _app.Send(new ImportArticlesCommand(_source.Id));
        var after = await _app.Send(new GetAllArticlesQuery(1, 10));

        Assert.Empty(before.Value!.articles);
        Assert.Equal("Test source", Assert.Single(after.Value!.articles).Source);
    }
}