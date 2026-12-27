using NewsAggregator.Application.Features.Articles.Queries.GetAll;

namespace NewsAggregator.WebAPI.Contracts.Articles;

internal sealed record GetAllArticlesRequest(
    int PageNumber,
    int PageSize,
    ArticleSort? Sort);