using Mediator;
using Microsoft.EntityFrameworkCore;
using NewsAggregator.Application.Common.Interfaces;
using NewsAggregator.Application.Common.Results;
using NewsAggregator.Application.Features.Articles.Queries.GetArticleById;
using NewsAggregator.Application.Features.Articles.Shared;

namespace NewsAggregator.Application.Features.Users.Queries.GetFeed;

internal sealed class GetFeedQueryHandler(
    INewsAggregatorDbContext _context)
    : IQueryHandler<GetFeedQuery, Result<List<ArticleResponse>>>
{
    private const int CandidateCount = 500;
    private const int FeedSize = 50;
    private const int DefaultRating = 5;

    public async ValueTask<Result<List<ArticleResponse>>> Handle(GetFeedQuery query, CancellationToken cancellationToken)
    {
        var weights = await _context.UserCategoryPreferences
            .AsNoTracking()
            .Where(x => x.UserId == query.UserId)
            .ToDictionaryAsync(x => x.CategoryId, x => x.Weight, cancellationToken);

        var articles = await _context.Articles
            .AsNoTracking()
            .Include(x => x.ArticleCategories)
            .Include(x => x.Source)
            .OrderByDescending(x => x.PublishedAt)
            .Take(CandidateCount)
            .ToListAsync(cancellationToken);

        var feed = articles
            .OrderByDescending(article => article.ArticleCategories
                .Sum(x => weights.GetValueOrDefault(x.CategoryId)))
            .ThenByDescending(article => article.PublishedAt.Date)
            .ThenByDescending(article => article.Rating ?? DefaultRating)
            .ThenByDescending(article => article.PublishedAt)
            .Take(FeedSize)
            .Select(ArticleMapper.ToResponse)
            .ToList();

        return Result<List<ArticleResponse>>.Success(feed);
    }
}