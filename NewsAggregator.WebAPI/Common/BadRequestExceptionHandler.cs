using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;

namespace NewsAggregator.WebAPI.Common;

internal sealed class BadRequestExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var response = exception switch
        {
            ValidationException validation => Results.ValidationProblem(
                validation.Errors
                    .GroupBy(x => x.PropertyName)
                    .ToDictionary(
                        x => x.Key,
                        x => x.Select(e => e.ErrorMessage).ToArray())),

            BadHttpRequestException badRequest => Results.Problem(
                title: "The request could not be read.",
                detail: badRequest.Message,
                statusCode: badRequest.StatusCode),

            _ => null
        };

        if (response is null)
        {
            return false;
        }

        await response.ExecuteAsync(httpContext);

        return true;
    }
}