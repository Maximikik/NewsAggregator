using NewsAggregator.Application.Common.Messaging;
using NewsAggregator.Application.Features.Articles.Commands.Import;
using NewsAggregator.Application.Features.Articles.Commands.Rate;
using RabbitMQ.Client;
using System.Text;
using System.Text.Json;

namespace NewsAggregator.Infrastructure.Messaging;

public sealed class RabbitMqMessagePublisher(
    RabbitMqConnection _connection
    ) : IMessagePublisher
{
    public async Task PublishAsync<TMessage>(TMessage message, CancellationToken cancellationToken = default)
    {
        var routingKey = GetRoutingKey<TMessage>();

        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message));

        await using var channel = await _connection.CreateChannelAsync(
            new CreateChannelOptions(
                publisherConfirmationsEnabled: true,
                publisherConfirmationTrackingEnabled: true),
            cancellationToken);

        await channel.BasicPublishAsync(
            exchange: RabbitMqTopology.Exchange,
            routingKey: routingKey,
            mandatory: true,
            basicProperties: new BasicProperties { Persistent = true },
            body: body,
            cancellationToken: cancellationToken);
    }

    private static string GetRoutingKey<TMessage>()
    {
        if (typeof(TMessage) == typeof(ImportArticlesCommand))
        {
            return RabbitMqTopology.ArticleImport.RoutingKey;
        }

        if (typeof(TMessage) == typeof(RateArticleCommand))
        {
            return RabbitMqTopology.ArticleRating.RoutingKey;
        }

        throw new InvalidOperationException(
            $"No RabbitMQ route is configured for message type {typeof(TMessage).Name}.");
    }
}