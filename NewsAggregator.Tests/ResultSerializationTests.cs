using NewsAggregator.Application.Common.Results;
using System.Text.Json;

namespace NewsAggregator.Tests;

public sealed class ResultSerializationTests
{
    private static Result<T> RoundTrip<T>(Result<T> result)
        => JsonSerializer.Deserialize<Result<T>>(JsonSerializer.Serialize(result))!;

    [Fact]
    public void Success_keeps_its_value()
    {
        var result = RoundTrip(Result<List<int>>.Success([1, 2]));

        Assert.True(result.IsSuccess);
        Assert.Equal([1, 2], result.Value!);
    }

    [Fact]
    public void Failure_keeps_its_error()
    {
        var result = RoundTrip(Result<string>.Failure(Errors.NotFound("Article")));

        Assert.True(result.IsFailure);
        Assert.Equal(Errors.NotFound("Article"), result.Error);
    }
}