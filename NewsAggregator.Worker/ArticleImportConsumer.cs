using NewsAggregator.Application.Features.Articles.Commands.Import;
using NewsAggregator.Infrastructure.Messaging;

namespace NewsAggregator.Worker;

public sealed class ArticleImportConsumer(
    RabbitMqConnection connection,
    IServiceScopeFactory scopeFactory,
    ILogger<ArticleImportConsumer> logger)
    : CommandConsumer<ImportArticlesCommand>(connection, scopeFactory, logger, RabbitMqTopology.ArticleImport);