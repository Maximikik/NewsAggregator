using Mediator;
using NewsAggregator.Application.Common.Caching;
using NewsAggregator.Application.Common.Results;

namespace NewsAggregator.Application.Features.Articles.Queries.GetAll;

public sealed record GetAllArticlesQuery(
    int PageNumber,
    int PageSize,
    ArticleSort Sort = ArticleSort.Newest)
    : IQuery<Result<ArticlesResponse>>,
    ICacheableQuery
{
    public string CacheKey =>
      $"{CacheKeys.Articles}:{PageNumber}:{PageSize}:{Sort}";

    public TimeSpan Expiration =>
        TimeSpan.FromMinutes(5);
}