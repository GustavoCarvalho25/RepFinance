using Microsoft.AspNetCore.Diagnostics;
using RepFinance.Application.Common;
using RepFinance.Domain.Exceptions;

namespace RepFinance.Api.ErrorHandling;

/// <summary>
/// The single place where exceptions become HTTP responses (RFC 9457 "Problem Details").
/// Services and repositories just throw; nobody needs try/catch + log + rethrow.
/// </summary>
internal sealed class ApiExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<ApiExceptionHandler> logger,
    IHostEnvironment environment)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var (status, title) = exception switch
        {
            NotFoundException => (StatusCodes.Status404NotFound, "Resource not found"),
            ForbiddenException => (StatusCodes.Status403Forbidden, "Not allowed"),
            DomainException => (StatusCodes.Status422UnprocessableEntity, "Business rule violated"),
            BadHttpRequestException badRequest => (badRequest.StatusCode, "Invalid request"),
            ArgumentException or System.Text.Json.JsonException => (StatusCodes.Status400BadRequest, "Invalid request"),
            _ => (StatusCodes.Status500InternalServerError, "Unexpected error")
        };

        if (status >= StatusCodes.Status500InternalServerError)
            logger.LogError(exception, "Unhandled exception for {Method} {Path}", httpContext.Request.Method, httpContext.Request.Path);

        httpContext.Response.StatusCode = status;

        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails =
            {
                Status = status,
                Title = title,
                // Never leak internal details of unexpected errors in production; locally they save a trip to the logs.
                Detail = status < StatusCodes.Status500InternalServerError || environment.IsDevelopment()
                    ? exception.Message
                    : null
            }
        });
    }
}
