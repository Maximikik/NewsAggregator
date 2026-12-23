using Mediator;
using Microsoft.EntityFrameworkCore;
using NewsAggregator.Application.Common.Ai;
using NewsAggregator.Application.Common.Caching;
using NewsAggregator.Application.Common.Interfaces;
using NewsAggregator.Application.Common.Messaging;
using NewsAggregator.Application.Common.Results;
using NewsAggregator.Application.Features.Articles.Commands.Import;
using NewsAggregator.Application.Features.Articles.Commands.Rate;
using NewsAggregator.Domain.Entities;

namespace NewsAggregator.Application.Features.Articles.Import;

internal sealed class ImportArticlesCommandHandler(
    INewsAggregatorDbContext _context,
    IRssParser _rssParser,
    ICacheService _cache,
    IMessagePublisher _publisher,
    IArticleRater _rater)
    : ICommandHandler<ImportArticlesCommand, Result>
{
    private const int MaxTitleLength = 500;
    private const int MaxDescriptionLength = 4000;
    private const int MaxUrlLength = 2000;

    public async ValueTask<Result> Handle(ImportArticlesCommand command, CancellationToken cancellationToken)
    {
        var source = await _context.Sources
            .FirstOrDefaultAsync(x => x.Id == command.SourceId, cancellationToken);

        if (source is null)
        {
            return Result.Failure(Errors.NotFound("Source"));
        }

        var rssArticles = await _rssParser.ParseAsync(source.BaseUrl, cancellationToken);

        var categories = await _context.Categories
            .ToDictionaryAsync(x => x.Name, cancellationToken);

        // one query for the whole feed instead of one per article
        var feedUrls = rssArticles
            .Select(x => x.Url)
            .Distinct()
            .ToList();

        var existingUrls = await _context.Articles
            .Where(x => feedUrls.Contains(x.Url))
            .Select(x => x.Url)
            .ToListAsync(cancellationToken);

        var knownUrls = existingUrls.ToHashSet();

        var newArticleIds = new List<Guid>();

        foreach (var rssArticle in rssArticles)
        {
            // skip broken items instead of failing the whole feed
            if (string.IsNullOrWhiteSpace(rssArticle.Title)
                || string.IsNullOrWhiteSpace(rssArticle.Url)
                || rssArticle.Url.Length > MaxUrlLength)
            {
                continue;
            }

            // false = already in the database, or repeated inside this feed
            if (!knownUrls.Add(rssArticle.Url))
            {
                continue;
            }

            var article = new Article(
                Truncate(rssArticle.Title, MaxTitleLength),
                Truncate(rssArticle.Description, MaxDescriptionLength),
                rssArticle.Url,
                rssArticle.PublishedAt,
                source.Id);

            foreach (var categoryName in rssArticle.Categories)
            {
                if (!categories.TryGetValue(categoryName, out var category))
                {
                    category = new Category(categoryName);
                    categories.Add(categoryName, category);
                    _context.Categories.Add(category);
                }

                article.AddCategory(category);
            }

            _context.Articles.Add(article);
            newArticleIds.Add(article.Id);
        }

        await _context.SaveChangesAsync(cancellationToken);

        await _cache.RemoveByPrefixAsync(CacheKeys.Articles, cancellationToken);

        if (_rater.IsAvailable)
        {
            foreach (var articleId in newArticleIds)
            {
                await _publisher.PublishAsync(new RateArticleCommand(articleId), cancellationToken);
            }
        }

        return Result.Success();
    }

    private static string Truncate(string value, int maxLength)
        => value.Length <= maxLength ? value : value[..maxLength];
}