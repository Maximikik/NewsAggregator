using Mediator;
using Microsoft.EntityFrameworkCore;
using NewsAggregator.Application.Common.Ai;
using NewsAggregator.Application.Common.Caching;
using NewsAggregator.Application.Common.Interfaces;
using NewsAggregator.Application.Common.Results;

namespace NewsAggregator.Application.Features.Articles.Commands.Rate;

internal sealed class RateArticleCommandHandler(
    INewsAggregatorDbContext _context,
    IArticleRater _rater,
    IDateTime _dateTime,
    ICacheService _cache)
    : ICommandHandler<RateArticleCommand, Result>
{
    public async ValueTask<Result> Handle(RateArticleCommand command, CancellationToken cancellationToken)
    {
        var article = await _context.Articles
            .FirstOrDefaultAsync(x => x.Id == command.ArticleId, cancellationToken);

        if (article is null)
        {
            return Result.Failure(Errors.NotFound("Article"));
        }

        if (article.Rating is not null)
        {
            return Result.Success();
        }

        var rating = await _rater.RateAsync(article.Title, article.Description, cancellationToken);

        article.Rate(rating.Score, rating.Reason, _dateTime.Now);

        await _context.SaveChangesAsync(cancellationToken);

        await _cache.RemoveByPrefixAsync(CacheKeys.Articles, cancellationToken);

        return Result.Success();
    }
}