using RabbitMQ.Client;

namespace NewsAggregator.Infrastructure.Messaging;

public sealed record QueueDefinition(string Name, string RoutingKey)
{
    public string RetryName => Name + ".retry";
    public string DeadName => Name + ".dead";
}

public static class RabbitMqTopology
{
    public const string Exchange = "news-aggregator.direct";
    public const string DeadLetterExchange = "news-aggregator.dlx";

    public const int RetryDelayMilliseconds = 30_000;
    public const int MaxRetryAttempts = 3;

    public static readonly QueueDefinition ArticleImport = new("article-import-queue", "article.import");
    public static readonly QueueDefinition ArticleRating = new("article-rating-queue", "article.rating");

    public static async Task DeclareAsync(IChannel channel, CancellationToken cancellationToken = default)
    {
        await channel.ExchangeDeclareAsync(DeadLetterExchange, ExchangeType.Direct, durable: true, cancellationToken: cancellationToken);
        await channel.ExchangeDeclareAsync(Exchange, ExchangeType.Direct, durable: true, cancellationToken: cancellationToken);

        await DeclareQueueAsync(channel, ArticleImport, cancellationToken);
        await DeclareQueueAsync(channel, ArticleRating, cancellationToken);
    }

    private static async Task DeclareQueueAsync(IChannel channel, QueueDefinition queue, CancellationToken cancellationToken)
    {
        await channel.QueueDeclareAsync(queue.DeadName, durable: true, exclusive: false, autoDelete: false, cancellationToken: cancellationToken);
        await channel.QueueBindAsync(queue.DeadName, DeadLetterExchange, queue.DeadName, cancellationToken: cancellationToken);

        await channel.QueueDeclareAsync(
            queue: queue.Name,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: new Dictionary<string, object?>
            {
                ["x-dead-letter-exchange"] = DeadLetterExchange,
                ["x-dead-letter-routing-key"] = queue.DeadName
            },
            cancellationToken: cancellationToken);
        await channel.QueueBindAsync(queue.Name, Exchange, queue.RoutingKey, cancellationToken: cancellationToken);

        await channel.QueueDeclareAsync(
            queue: queue.RetryName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: new Dictionary<string, object?>
            {
                ["x-message-ttl"] = RetryDelayMilliseconds,
                ["x-dead-letter-exchange"] = Exchange,
                ["x-dead-letter-routing-key"] = queue.RoutingKey
            },
            cancellationToken: cancellationToken);
    }
}