using Mediator;
using NewsAggregator.Application.Common.Results;

namespace NewsAggregator.Application.Features.Articles.Commands.Rate;

public sealed record RateArticleCommand(Guid ArticleId) : ICommand<Result>;