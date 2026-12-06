using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using InnSide.Contracts.Properties;

namespace InnSide.Contracts.Requests;

/// <summary>Field lengths shared by the validation attributes below and the database columns.</summary>
public static class RequestLimits
{
    public const int TitleMaxLength = 200;
    public const int DetailsMaxLength = 2000;
    public const int CommentMaxLength = 1000;
}

/// <summary>A request as lists show it: the department queue, "Sent by me" and Home.</summary>
public sealed record RequestSummaryDto(
    Guid Id,
    int Number,
    string Title,
    RequestPriority Priority,
    RequestStatus Status,
    DepartmentDto Department,
    LocationDto? Location,
    UserSummaryDto CreatedBy,
    DateTimeOffset CreatedAt,
    UserSummaryDto? ClaimedBy,
    DateTimeOffset? ClaimedAt,
    UserSummaryDto? CompletedBy,
    DateTimeOffset? CompletedAt,
    DateTimeOffset? CancelledAt,
    RequestCommentDto? LatestComment)
{
    /// <summary>The number as people say it, e.g. "R-1042".</summary>
    [JsonIgnore]
    public string DisplayNumber => FormatNumber(Number);

    [JsonIgnore]
    public bool IsActive => Status is RequestStatus.Open or RequestStatus.InProgress;

    public static string FormatNumber(int number) => $"R-{number}";
}

/// <summary>A request with its details and every comment, oldest first.</summary>
public sealed record RequestDetailDto(RequestSummaryDto Request, string? Details, IReadOnlyList<RequestCommentDto> Comments);

public sealed record RequestCommentDto(Guid Id, UserSummaryDto Author, string Text, DateTimeOffset CreatedAt);

/// <summary>Pushed to everyone at the property whenever a request is created or changes.</summary>
/// <param name="ActorId">The user who made the change, so clients can skip alerting people about their own actions.</param>
public sealed record RequestChangedEvent(RequestChange Change, Guid ActorId, RequestSummaryDto Request);

public sealed class CreateRequestDto
{
    [Required(ErrorMessage = "Choose who it's for.")]
    public Guid? DepartmentId { get; set; }

    [Required(ErrorMessage = "Say what's needed.")]
    [StringLength(RequestLimits.TitleMaxLength, ErrorMessage = "Keep it under 200 characters.")]
    public string Title { get; set; } = "";

    public Guid? LocationId { get; set; }

    [EnumDataType(typeof(RequestPriority), ErrorMessage = "Choose Normal or Urgent.")]
    public RequestPriority Priority { get; set; } = RequestPriority.Normal;

    [StringLength(RequestLimits.DetailsMaxLength, ErrorMessage = "Keep the details under 2,000 characters.")]
    public string? Details { get; set; }
}

public sealed class AddRequestCommentDto
{
    [Required(ErrorMessage = "Write a comment.")]
    [StringLength(RequestLimits.CommentMaxLength, ErrorMessage = "Keep comments under 1,000 characters.")]
    public string Text { get; set; } = "";
}
