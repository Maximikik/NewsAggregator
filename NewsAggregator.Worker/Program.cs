using NewsAggregator.Application;
using NewsAggregator.Infrastructure;
using NewsAggregator.Worker;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddMemoryCache();
builder.Services.AddApplication();
builder.Services.AddWorkerInfrastructure(builder.Configuration);

builder.Services.AddHostedService<ArticleImportConsumer>();
builder.Services.AddHostedService<ArticleRatingConsumer>();

var host = builder.Build();
host.Run();