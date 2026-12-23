using Mediator;
using NewsAggregator.Application.Common.Results;
using NewsAggregator.Infrastructure.Messaging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using System.Text;
using System.Text.Json;

namespace NewsAggregator.Worker;

public abstract class CommandConsumer<TCommand>(
    RabbitMqConnection _connection,
    IServiceScopeFactory _scopeFactory,
    ILogger _logger,
    QueueDefinition _queue)
    : BackgroundService
    where TCommand : ICommand<Result>
{
    private const string RetryCountHeader = "x-retry-count";

    /// false = the consumer doesn't start and messages stay in the queue
    protected virtual bool IsEnabled => true;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!IsEnabled)
        {
            _logger.LogWarning("Consumer for {Queue} is disabled, not consuming", _queue.Name);
            return;
        }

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
            await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 2, global: false, cancellationToken: stoppingToken);

            var consumer = new AsyncEventingBasicConsumer(channel);
            consumer.ReceivedAsync += (_, args) => HandleAsync(channel, args, stoppingToken);

            await channel.BasicConsumeAsync(_queue.Name, autoAck: false, consumer: consumer, cancellationToken: stoppingToken);

            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
    }

    private async Task HandleAsync(IChannel channel, BasicDeliverEventArgs args, CancellationToken stoppingToken)
    {
        try
        {
            var command = JsonSerializer.Deserialize<TCommand>(Encoding.UTF8.GetString(args.Body.Span));

            if (command is null)
            {
                _logger.LogError("Empty message on {Queue}, sending to DLQ", _queue.Name);
                await RejectAsync(channel, args, stoppingToken);
                return;
            }

            using var scope = _scopeFactory.CreateScope();
            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();

            var result = await mediator.Send(command, stoppingToken);

            if (result.IsFailure)
            {
                _logger.LogError("{Queue}: {Command} failed: {Error}, sending to DLQ",
                    _queue.Name, command, result.Error?.Message);
                await RejectAsync(channel, args, stoppingToken);
                return;
            }

            await channel.BasicAckAsync(args.DeliveryTag, multiple: false, cancellationToken: stoppingToken);

            _logger.LogInformation("{Queue}: processed {Command}", _queue.Name, command);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // shutting down: leave the message unacked, the broker redelivers it
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "{Queue}: failed to process message", _queue.Name);
            await RetryOrRejectAsync(channel, args, stoppingToken);
        }
    }

    private async Task RetryOrRejectAsync(IChannel channel, BasicDeliverEventArgs args, CancellationToken cancellationToken)
    {
        var attempt = GetRetryCount(args.BasicProperties) + 1;

        if (attempt > RabbitMqTopology.MaxRetryAttempts)
        {
            _logger.LogError("{Queue}: giving up after {Attempts} retries, sending to DLQ",
                _queue.Name, RabbitMqTopology.MaxRetryAttempts);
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
            routingKey: _queue.RetryName,
            mandatory: true,
            basicProperties: properties,
            body: args.Body,
            cancellationToken: cancellationToken);

        await channel.BasicAckAsync(args.DeliveryTag, multiple: false, cancellationToken: cancellationToken);

        _logger.LogWarning("{Queue}: retry {Attempt}/{Max} in {Delay}s",
            _queue.Name, attempt, RabbitMqTopology.MaxRetryAttempts, RabbitMqTopology.RetryDelayMilliseconds / 1000);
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