using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;

namespace Ledgerline.Api.Errors;

/// <summary>
/// Turns a FluentValidation failure, thrown by any module service, into a 400
/// with an error list per field. One place for the whole API, so no controller
/// needs its own try/catch, and none can forget one and return a 500 for bad
/// input. Any other exception is left to the built-in handler: a logged 500
/// with no details for the client.
/// </summary>
public sealed class ValidationExceptionHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not ValidationException validation)
        {
            return false;
        }

        var errors = validation.Errors
            .GroupBy(e => e.PropertyName)
            .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());

        httpContext.Response.StatusCode = StatusCodes.Status400BadRequest;

        // Not logged: a client sending bad input isn't a server problem, and
        // the request log line already records the 400.
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = new HttpValidationProblemDetails(errors)
            {
                Status = StatusCodes.Status400BadRequest
            },
            Exception = exception
        });
    }
}
