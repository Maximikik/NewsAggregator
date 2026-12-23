using RabbitMQ.Client;

namespace NewsAggregator.Infrastructure.Messaging;

public static class RabbitMqTopology
{
    public const string Exchange = "news-aggregator.direct";
    public const string DeadLetterExchange = "news-aggregator.dlx";

    public const string ArticleImportQueue = "article-import-queue";
    public const string ArticleImportRetryQueue = "article-import-queue.retry";
    public const string ArticleImportDeadLetterQueue = "article-import-queue.dead";
    public const string ArticleImportRoutingKey = "article.import";

    public const int RetryDelayMilliseconds = 30_000;
    public const int MaxRetryAttempts = 3;

    public static async Task DeclareAsync(IChannel channel, CancellationToken cancellationToken = default)
    {
        await channel.ExchangeDeclareAsync(DeadLetterExchange, ExchangeType.Fanout, durable: true, cancellationToken: cancellationToken);
        await channel.QueueDeclareAsync(ArticleImportDeadLetterQueue, durable: true, exclusive: false, autoDelete: false, cancellationToken: cancellationToken);
        await channel.QueueBindAsync(ArticleImportDeadLetterQueue, DeadLetterExchange, routingKey: "", cancellationToken: cancellationToken);

        await channel.ExchangeDeclareAsync(Exchange, ExchangeType.Direct, durable: true, cancellationToken: cancellationToken);
        await channel.QueueDeclareAsync(
            queue: ArticleImportQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: new Dictionary<string, object?>
            {
                ["x-dead-letter-exchange"] = DeadLetterExchange
            },
            cancellationToken: cancellationToken);
        await channel.QueueBindAsync(ArticleImportQueue, Exchange, ArticleImportRoutingKey, cancellationToken: cancellationToken);

        await channel.QueueDeclareAsync(
            queue: ArticleImportRetryQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: new Dictionary<string, object?>
            {
                ["x-message-ttl"] = RetryDelayMilliseconds,
                ["x-dead-letter-exchange"] = Exchange,
                ["x-dead-letter-routing-key"] = ArticleImportRoutingKey
            },
            cancellationToken: cancellationToken);
    }
}