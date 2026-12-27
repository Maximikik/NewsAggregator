using System.Text.Json.Serialization;

namespace NewsAggregator.Application.Features.Articles.Queries.GetAll;

[JsonConverter(typeof(JsonStringEnumConverter<ArticleSort>))]
public enum ArticleSort
{
    Newest,
    Rating
}