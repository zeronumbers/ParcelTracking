using Microsoft.AspNetCore.Mvc;
using ParcelTracking.Domain.Common;

namespace ParcelTracking.Api.Controllers;

public abstract class AppControllerBase : ControllerBase
{
    protected ActionResult<T> FromResult<T>(Result<T> result)
        => result.Match<ActionResult<T>>(
            onSuccess: value => Ok(value),
            onFailure: error => ToProblemResult(error)
        );

    protected ActionResult<TResponse> FromResult<T, TResponse>(
        Result<T> result,
        Func<T, ActionResult<TResponse>> onSuccess)
        => result.Match(
            onSuccess: onSuccess,
            onFailure: error => (ActionResult<TResponse>)ToProblemResult(error)
        );

    protected ObjectResult ToProblemResult(ServiceError error)
    {
        int statusCode = error.Type switch
        {
            ErrorType.NotFound => StatusCodes.Status404NotFound,
            ErrorType.Validation => StatusCodes.Status400BadRequest,
            ErrorType.Conflict => StatusCodes.Status409Conflict,
            ErrorType.Unauthorized => StatusCodes.Status403Forbidden,
            ErrorType.UnprocessableEntity => StatusCodes.Status422UnprocessableEntity,
            ErrorType.Infrastructure => StatusCodes.Status503ServiceUnavailable,
            _ => StatusCodes.Status500InternalServerError
        };

        return Problem(
            title: error.Code,
            detail: error.Message,
            statusCode: statusCode,
            extensions: error.Extensions
        );
    }
}
