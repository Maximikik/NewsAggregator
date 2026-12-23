using NewsAggregator.Application.Common.Ai;
using NewsAggregator.Application.Common.Interfaces;
using NewsAggregator.Application.Common.Messaging;
using NewsAggregator.Application.Common.Models;

namespace NewsAggregator.Tests;

public sealed class FakePublisher : IMessagePublisher
{
    public List<object> Messages { get; } = [];

    public Task PublishAsync<TMessage>(TMessage message, CancellationToken cancellationToken = default)
    {
        Messages.Add(message!);
        return Task.CompletedTask;
    }
}

public sealed class FakeRssParser : IRssParser
{
    public List<RssArticleModel> Items { get; } = [];

    public Task<IReadOnlyCollection<RssArticleModel>> ParseAsync(string url, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyCollection<RssArticleModel>>(Items);
}

public sealed class FakeRater : IArticleRater
{
    public bool IsAvailable { get; set; } = true;

    public bool IsDown { get; set; }

    public int Calls { get; private set; }

    public Task<ArticleRating> RateAsync(string title, string description, CancellationToken cancellationToken)
    {
        Calls++;

        return IsDown
            ? throw new RatingUnavailableException("API is down")
            : Task.FromResult(new ArticleRating(7, "Solid article"));
    }
}