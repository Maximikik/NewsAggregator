namespace NewsAggregator.Application.Common.Ai;

public sealed record ArticleRating(int Score, string Reason);

public sealed class RatingUnavailableException(string message, Exception? inner = null)
    : Exception(message, inner);

public interface IArticleRater
{
    bool IsAvailable { get; }

    Task<ArticleRating> RateAsync(string title, string description, CancellationToken cancellationToken);
}