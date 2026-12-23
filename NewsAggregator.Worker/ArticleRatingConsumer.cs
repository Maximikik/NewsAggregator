using Microsoft.Extensions.Options;
using NewsAggregator.Application.Features.Articles.Commands.Rate;
using NewsAggregator.Infrastructure.Ai;
using NewsAggregator.Infrastructure.Messaging;

namespace NewsAggregator.Worker;

public sealed class ArticleRatingConsumer(
    RabbitMqConnection connection,
    IServiceScopeFactory scopeFactory,
    ILogger<ArticleRatingConsumer> logger,
    IOptions<LlmOptions> llm)
    : CommandConsumer<RateArticleCommand>(connection, scopeFactory, logger, RabbitMqTopology.ArticleRating)
{
    // no API key -> don't consume, messages wait in the queue
    protected override bool IsEnabled => llm.Value.IsConfigured;
}