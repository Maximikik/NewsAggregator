using Mediator;
using Microsoft.EntityFrameworkCore;
using NewsAggregator.Application.Common.Interfaces;
using NewsAggregator.Application.Common.Results;
using NewsAggregator.Domain.Entities;

namespace NewsAggregator.Application.Features.Users.Commands.LikeArticle;

internal sealed class LikeArticleCommandHandler(
    INewsAggregatorDbContext _context)
    : ICommandHandler<LikeArticleCommand, Result>
{
    public async ValueTask<Result> Handle(LikeArticleCommand command, CancellationToken cancellationToken)
    {
        var alreadyLiked = await _context.UserArticleLikes
            .AnyAsync(
                x => x.UserId == command.UserId && x.ArticleId == command.ArticleId,
                cancellationToken);

        if (alreadyLiked)
        {
            return Result.Success();
        }

        var article = await _context.Articles
            .Include(x => x.ArticleCategories)
            .FirstOrDefaultAsync(x => x.Id == command.ArticleId, cancellationToken);

        if (article is null)
        {
            return Result.Failure(Errors.NotFound("Article"));
        }

        _context.UserArticleLikes.Add(
            new UserArticleLike(command.UserId, command.ArticleId));

        var categoryIds = article.ArticleCategories
            .Select(x => x.CategoryId)
            .ToList();

        var preferences = await _context.UserCategoryPreferences
            .Where(x => x.UserId == command.UserId && categoryIds.Contains(x.CategoryId))
            .ToDictionaryAsync(x => x.CategoryId, cancellationToken);

        foreach (var categoryId in categoryIds)
        {
            if (preferences.TryGetValue(categoryId, out var preference))
            {
                preference.IncreaseWeight();
            }
            else
            {
                _context.UserCategoryPreferences.Add(
                    new UserCategoryPreference(command.UserId, categoryId));
            }
        }

        await _context.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}