using Mediator;
using Microsoft.EntityFrameworkCore;
using NewsAggregator.Application.Common.Interfaces;
using NewsAggregator.Application.Common.Results;
using NewsAggregator.Application.Features.Articles.Shared;

namespace NewsAggregator.Application.Features.Articles.Queries.GetAll;

internal sealed class GetAllArticlesQueryHandler(
    INewsAggregatorDbContext _context)
    : IQueryHandler<
        GetAllArticlesQuery, Result<ArticlesResponse>>
{
    public async ValueTask<Result<ArticlesResponse>> Handle(GetAllArticlesQuery request, CancellationToken cancellationToken)
    {
        var query = _context.Articles
            .AsNoTracking()
            .Include(x => x.Source);

        var sorted = request.Sort == ArticleSort.Rating
            ? query
                .OrderByDescending(x => x.Rating ?? 0)
                .ThenByDescending(x => x.PublishedAt)
            : query
                .OrderByDescending(x => x.CreatedAt);

        var articles = await sorted
            .ThenBy(x => x.Id)
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);

        return Result<ArticlesResponse>
            .Success(new ArticlesResponse(
                request.PageNumber,
                request.PageSize,
                articles.Select(ArticleMapper.ToResponse))
            );
    }
}