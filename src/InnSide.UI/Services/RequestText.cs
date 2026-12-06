using InnSide.Contracts.Properties;
using InnSide.Contracts.Requests;

namespace InnSide.UI.Services;

/// <summary>How requests read in lists, cards and toasts.</summary>
public static class RequestText
{
    /// <summary>The request's detail page, relative to the app's base.</summary>
    public static string Href(RequestSummaryDto request, string? from = null) =>
        from is null ? $"requests/{request.Number}" : $"requests/{request.Number}?from={from}";

    /// <summary>"Room 305", "Lobby", or null when the request has no room or area.</summary>
    public static string? Place(LocationDto? location) => location switch
    {
        null => null,
        { Kind: LocationKind.Room } => $"Room {location.Name}",
        _ => location.Name,
    };

    /// <summary>"You" for the viewer (or "you" after "by"), otherwise the person's name.</summary>
    public static string Name(UserSummaryDto? user, Guid viewerId, bool midSentence = false) => user switch
    {
        null => midSentence ? "someone" : "Someone",
        _ when user.Id == viewerId => midSentence ? "you" : "You",
        _ => user.DisplayName,
    };

    /// <summary>
    /// The latest thing that happened, for "Sent by me" cards, e.g.
    /// <c>Dave claimed it 4 min ago: "On my way up."</c> or <c>Alex marked done · 1 hr ago</c>.
    /// </summary>
    public static string LatestActivity(RequestSummaryDto request, Guid viewerId, PropertyClock clock)
    {
        switch (request.Status)
        {
            case RequestStatus.Done:
                return $"{Name(request.CompletedBy, viewerId)} marked done · {clock.Ago(request.CompletedAt ?? request.CreatedAt)}";
            case RequestStatus.Cancelled:
                return $"{Name(request.CreatedBy, viewerId)} cancelled it · {clock.Ago(request.CancelledAt ?? request.CreatedAt)}";
        }

        var statusAt = request.ClaimedAt ?? request.CreatedAt;
        var comment = request.LatestComment is { } latest && latest.CreatedAt >= statusAt ? latest : null;

        if (request.Status == RequestStatus.InProgress)
        {
            var claimed = $"{Name(request.ClaimedBy, viewerId)} claimed it {clock.Ago(statusAt)}";

            // A note from whoever claimed it reads as part of the claim.
            if (comment is null || comment.Author.Id == request.ClaimedBy?.Id)
            {
                return comment is null ? claimed : $"{claimed}: \"{comment.Text}\"";
            }
        }

        return comment is not null
            ? $"{Name(comment.Author, viewerId)} commented {clock.Ago(comment.CreatedAt)}: \"{comment.Text}\""
            : $"Waiting for {request.Department.Name} · sent {clock.Ago(request.CreatedAt)}";
    }
}
