using NewsAggregator.Application.Features.Articles.Queries.GetArticleById;
using NewsAggregator.Domain.Entities;
using Riok.Mapperly.Abstractions;

namespace NewsAggregator.Application.Features.Articles.Shared;

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public static partial class ArticleMapper
{
    [MapProperty("Source.Name", nameof(ArticleResponse.Source))]
    public static partial ArticleResponse ToResponse(Article article);
}