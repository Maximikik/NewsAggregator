namespace NewsAggregator.Application.Features.Articles.Queries.GetArticleById;

public sealed record ArticleResponse(
    Guid Id,
    string Title,
    string Description,
    string Source,
    int? Rating,
    string? RatingReason);