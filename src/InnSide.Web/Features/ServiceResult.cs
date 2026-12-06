using Microsoft.AspNetCore.Http.HttpResults;

namespace InnSide.Web.Features;

public enum FailureKind
{
    NotFound,
    Forbidden,
    Conflict,
    Invalid,
}

/// <summary>Why a feature service refused an action, with a message the app shows as is.</summary>
/// <param name="Field">For <see cref="FailureKind.Invalid"/>: the input field at fault.</param>
public sealed record ServiceFailure(FailureKind Kind, string Message, string? Field = null)
{
    public static ServiceFailure NotFound(string message) => new(FailureKind.NotFound, message);

    public static ServiceFailure Forbidden(string message) => new(FailureKind.Forbidden, message);

    public static ServiceFailure Conflict(string message) => new(FailureKind.Conflict, message);

    public static ServiceFailure Invalid(string field, string message) => new(FailureKind.Invalid, message, field);

    /// <summary>An RFC 7807 response whose <c>detail</c> is <see cref="Message"/>.</summary>
    public ProblemHttpResult ToProblem() => Kind switch
    {
        FailureKind.Invalid => TypedResults.Problem(
            new HttpValidationProblemDetails(new Dictionary<string, string[]> { [Field ?? ""] = [Message] })
            {
                Status = StatusCodes.Status400BadRequest,
                Detail = Message,
            }),
        FailureKind.NotFound => TypedResults.Problem(Message, statusCode: StatusCodes.Status404NotFound),
        FailureKind.Forbidden => TypedResults.Problem(Message, statusCode: StatusCodes.Status403Forbidden),
        _ => TypedResults.Problem(Message, statusCode: StatusCodes.Status409Conflict),
    };
}

/// <summary>Either the result of an action, or why it didn't happen.</summary>
public sealed class ServiceResult<T>
    where T : class
{
    private ServiceResult(T? value, ServiceFailure? failure)
    {
        Value = value;
        Failure = failure;
    }

    public T? Value { get; }

    public ServiceFailure? Failure { get; }

    public static implicit operator ServiceResult<T>(T value) => new(value, null);

    public static implicit operator ServiceResult<T>(ServiceFailure failure) => new(null, failure);

    /// <summary>200 with the value, or the failure as a problem response.</summary>
    public Results<Ok<T>, ProblemHttpResult> ToHttpResult() =>
        Value is { } value ? TypedResults.Ok(value) : Failure!.ToProblem();
}
