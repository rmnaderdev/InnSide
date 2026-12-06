using System.Text.Json.Serialization;

namespace InnSide.Contracts.Requests;

[JsonConverter(typeof(JsonStringEnumConverter<RequestPriority>))]
public enum RequestPriority
{
    Normal,
    Urgent,
}

/// <summary>Open → In progress (someone claims it) → Done. The creator can cancel while it's Open or In progress.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<RequestStatus>))]
public enum RequestStatus
{
    Open,
    InProgress,
    Done,
    Cancelled,
}

/// <summary>What happened to a request, in a <see cref="RequestChangedEvent"/>.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<RequestChange>))]
public enum RequestChange
{
    Created,
    Claimed,
    Completed,
    Cancelled,
    Commented,
}
