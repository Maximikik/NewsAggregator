using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NewsAggregator.Application;
using NewsAggregator.Application.Common.Ai;
using NewsAggregator.Application.Common.Interfaces;
using NewsAggregator.Application.Common.Messaging;
using NewsAggregator.Infrastructure;

namespace NewsAggregator.Tests;

/// The real Application + Infrastructure with an in-memory database.
/// Only RabbitMQ, RSS and the LLM are fake. Every test gets its own database.
public sealed class TestApp : IDisposable
{
    private readonly ServiceProvider _services;

    public FakePublisher Publisher { get; } = new();
    public FakeRssParser Rss { get; } = new();
    public FakeRater Rater { get; } = new();

    public TestApp()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["UseInMemoryDatabase"] = "true"
            })
            .Build();

        var databaseName = Guid.NewGuid().ToString();

        var services = new ServiceCollection();

        services.AddLogging();
        services.AddMemoryCache();
        services.AddApplication();
        services.AddWorkerInfrastructure(configuration);

        services.AddDbContext<NewsAggregatorDbContext>(x => x.UseInMemoryDatabase(databaseName));
        services.AddSingleton<IMessagePublisher>(Publisher);
        services.AddSingleton<IRssParser>(Rss);
        services.AddSingleton<IArticleRater>(Rater);

        _services = services.BuildServiceProvider();
    }

    public async Task<TResponse> Send<TResponse>(ICommand<TResponse> command)
    {
        using var scope = _services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IMediator>().Send(command);
    }

    public async Task<TResponse> Send<TResponse>(IQuery<TResponse> query)
    {
        using var scope = _services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IMediator>().Send(query);
    }

    public async Task<TResponse> Send<TResponse>(IRequest<TResponse> request)
    {
        using var scope = _services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IMediator>().Send(request);
    }

    public async Task<T> Db<T>(Func<NewsAggregatorDbContext, Task<T>> action)
    {
        using var scope = _services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<NewsAggregatorDbContext>());
    }

    public Task Add(params object[] entities)
        => Db(db =>
        {
            db.AddRange(entities);
            return db.SaveChangesAsync();
        });

    public void Dispose() => _services.Dispose();
}