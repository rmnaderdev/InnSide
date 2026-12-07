using Microsoft.AspNetCore.Http.HttpResults;

namespace InnSide.Web.Features;

public enum ServiceFailureKind
{
    NotFound,
    Forbidden,
    Conflict,
    Invalid,
}

/// <summary>Why a feature service didn't make a change. The message is written for the user; the app shows it as is.</summary>
/// <param name="Field">For <see cref="ServiceFailureKind.Invalid"/>: the input field at fault.</param>
public sealed record ServiceFailure(ServiceFailureKind Kind, string Message, string? Field = null)
{
    public static ServiceFailure NotFound(string message) => new(ServiceFailureKind.NotFound, message);

    public static ServiceFailure Forbidden(string message) => new(ServiceFailureKind.Forbidden, message);

    public static ServiceFailure Conflict(string message) => new(ServiceFailureKind.Conflict, message);

    public static ServiceFailure Invalid(string field, string message) => new(ServiceFailureKind.Invalid, message, field);

    /// <summary>The problem response for this failure. Every one carries the message as its <c>detail</c>.</summary>
    public ProblemHttpResult ToProblem() => Kind switch
    {
        ServiceFailureKind.Invalid => TypedResults.Problem(
            new HttpValidationProblemDetails(new Dictionary<string, string[]> { [Field ?? ""] = [Message] })
            {
                Status = StatusCodes.Status400BadRequest,
                Detail = Message,
            }),
        ServiceFailureKind.NotFound => TypedResults.Problem(Message, statusCode: StatusCodes.Status404NotFound),
        ServiceFailureKind.Forbidden => TypedResults.Problem(Message, statusCode: StatusCodes.Status403Forbidden),
        _ => TypedResults.Problem(Message, statusCode: StatusCodes.Status409Conflict),
    };
}

/// <summary>
/// What a feature service's change returns: the result, or why it didn't happen. Services return
/// either one directly (<c>return dto;</c> or <c>return ServiceFailure.NotFound(...);</c>) through
/// the implicit conversions.
/// </summary>
public sealed record ServiceResult<T>(T? Value, ServiceFailure? Failure)
    where T : class
{
    public static implicit operator ServiceResult<T>(T value) => new(value, null);

    public static implicit operator ServiceResult<T>(ServiceFailure failure) => new(null, failure);

    /// <summary>200 with the value, or the failure's problem response.</summary>
    public Results<Ok<T>, ProblemHttpResult> ToOk() =>
        Value is { } value ? TypedResults.Ok(value) : Failure!.ToProblem();
}
