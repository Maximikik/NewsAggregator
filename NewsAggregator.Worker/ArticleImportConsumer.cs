using Mediator;
using NewsAggregator.Application.Features.Articles.Commands.Import;
using NewsAggregator.Infrastructure.Messaging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using System.Text;
using System.Text.Json;

namespace NewsAggregator.Worker;

public sealed class ArticleImportConsumer(
    RabbitMqConnection _connection,
    IServiceScopeFactory _scopeFactory,
    ILogger<ArticleImportConsumer> _logger)
    : BackgroundService
{
    private const string RetryCountHeader = "x-retry-count";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        IChannel channel;
        while (true)
        {
            try
            {
                channel = await _connection.CreateChannelAsync(cancellationToken: stoppingToken);
                break;
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogWarning(ex, "RabbitMQ is not reachable, retrying in 5 seconds");
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }

        await using (channel)
        {
            await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 5, global: false, cancellationToken: stoppingToken);

            var consumer = new AsyncEventingBasicConsumer(channel);

            consumer.ReceivedAsync += (_, args) => HandleAsync(channel, args, stoppingToken);

            await channel.BasicConsumeAsync(
                queue: RabbitMqTopology.ArticleImportQueue,
                autoAck: false,
                consumer: consumer,
                cancellationToken: stoppingToken);

            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
    }

    private async Task HandleAsync(IChannel channel, BasicDeliverEventArgs args, CancellationToken stoppingToken)
    {
        try
        {
            var command = JsonSerializer.Deserialize<ImportArticlesCommand>(
                Encoding.UTF8.GetString(args.Body.Span));

            if (command is null)
            {
                _logger.LogError("Received an empty import message, sending to DLQ");
                await RejectAsync(channel, args, stoppingToken);
                return;
            }

            using var scope = _scopeFactory.CreateScope();
            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();

            var result = await mediator.Send(command, stoppingToken);

            if (result.IsFailure)
            {
                _logger.LogError(
                    "Import of source {SourceId} failed: {Error}, sending to DLQ",
                    command.SourceId, result.Error?.Message);

                await RejectAsync(channel, args, stoppingToken);
                return;
            }

            await channel.BasicAckAsync(args.DeliveryTag, multiple: false, cancellationToken: stoppingToken);

            _logger.LogInformation("Imported source {SourceId}", command.SourceId);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {

        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to process import message");

            await RetryOrRejectAsync(channel, args, stoppingToken);
        }
    }

    private async Task RetryOrRejectAsync(IChannel channel, BasicDeliverEventArgs args, CancellationToken cancellationToken)
    {
        var attempt = GetRetryCount(args.BasicProperties) + 1;

        if (attempt > RabbitMqTopology.MaxRetryAttempts)
        {
            _logger.LogError("Giving up after {Attempts} retries, sending to DLQ", RabbitMqTopology.MaxRetryAttempts);
            await RejectAsync(channel, args, cancellationToken);
            return;
        }

        var properties = new BasicProperties
        {
            Persistent = true,
            Headers = new Dictionary<string, object?> { [RetryCountHeader] = attempt }
        };

        await channel.BasicPublishAsync(
            exchange: "",
            routingKey: RabbitMqTopology.ArticleImportRetryQueue,
            mandatory: true,
            basicProperties: properties,
            body: args.Body,
            cancellationToken: cancellationToken);

        await channel.BasicAckAsync(args.DeliveryTag, multiple: false, cancellationToken: cancellationToken);

        _logger.LogWarning(
            "Retry {Attempt}/{Max} scheduled in {Delay}s",
            attempt, RabbitMqTopology.MaxRetryAttempts, RabbitMqTopology.RetryDelayMilliseconds / 1000);
    }

    private static Task RejectAsync(IChannel channel, BasicDeliverEventArgs args, CancellationToken cancellationToken)
        => channel.BasicNackAsync(args.DeliveryTag, multiple: false, requeue: false, cancellationToken: cancellationToken).AsTask();

    private static int GetRetryCount(IReadOnlyBasicProperties properties)
        => properties.Headers is not null
           && properties.Headers.TryGetValue(RetryCountHeader, out var value)
           && value is int count
            ? count
            : 0;
}