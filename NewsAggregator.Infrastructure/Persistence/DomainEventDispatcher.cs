using Microsoft.Extensions.DependencyInjection;
using NewsAggregator.Application.Common.Interfaces;
using NewsAggregator.Domain.Common;
using System.Collections.Concurrent;
using System.Reflection;

namespace NewsAggregator.Infrastructure.Persistence;

internal sealed class DomainEventDispatcher(
    IServiceProvider serviceProvider)
    : IDomainEventDispatcher
{
    private static readonly ConcurrentDictionary<Type, MethodInfo> HandleMethods = new();

    public async Task DispatchAsync(
        DomainEvent domainEvent,
        CancellationToken cancellationToken = default)
    {
        var handle = HandleMethods.GetOrAdd(
            domainEvent.GetType(),
            eventType => typeof(IDomainEventHandler<>)
                .MakeGenericType(eventType)
                .GetMethod("Handle")!);

        foreach (var handler in serviceProvider.GetServices(handle.DeclaringType!))
        {
            await (Task)handle.Invoke(handler, [domainEvent, cancellationToken])!;
        }
    }
}