using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using WattWise.Infrastructure;

namespace WattWise.API;

public sealed class WattWiseExceptionHandler(ILogger<WattWiseExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is DbUpdateConcurrencyException ||
            exception is DbUpdateException { InnerException: PostgresException { SqlState: "23503" or "23505" or "23514" } })
        {
            context.Response.StatusCode = 409;
            await context.Response.WriteAsJsonAsync(new ProblemDetails
            {
                Status = 409,
                Title = "The change conflicts with an existing or linked record."
            }, cancellationToken);
            return true;
        }
        logger.LogError(exception, "Unhandled request error {TraceId}", context.TraceIdentifier);
        if (exception is MlServiceException mlError)
        {
            var status = mlError.StatusCode is >= 400 and < 500 ? mlError.StatusCode : StatusCodes.Status502BadGateway;
            context.Response.StatusCode = status;
            await context.Response.WriteAsJsonAsync(new ProblemDetails
            {
                Status = status,
                Title = "The machine-learning service could not complete the request.",
                Detail = mlError.Message,
                Extensions = { ["traceId"] = context.TraceIdentifier }
            }, cancellationToken);
            return true;
        }
        if (exception is HttpRequestException)
        {
            context.Response.StatusCode = StatusCodes.Status502BadGateway;
            await context.Response.WriteAsJsonAsync(new ProblemDetails
            {
                Status = 502,
                Title = "The machine-learning service is unavailable.",
                Extensions = { ["traceId"] = context.TraceIdentifier }
            }, cancellationToken);
            return true;
        }
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        await context.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = 500,
            Title = "The request could not be completed.",
            Extensions = { ["traceId"] = context.TraceIdentifier }
        }, cancellationToken);
        return true;
    }
}
