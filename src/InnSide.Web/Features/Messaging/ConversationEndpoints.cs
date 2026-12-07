using System.Security.Claims;
using InnSide.Contracts;
using InnSide.Contracts.Messaging;
using Microsoft.AspNetCore.Http.HttpResults;

namespace InnSide.Web.Features.Messaging;

public static class ConversationEndpoints
{
    public static IEndpointRouteBuilder MapConversationEndpoints(this IEndpointRouteBuilder app)
    {
        var conversations = app.MapGroup(ApiRoutes.Conversations.Prefix).RequireAuthorization().WithTags("Messaging");

        conversations.MapGet("/", GetConversationsAsync);
        conversations.MapGet("/{id:guid}", GetConversationAsync);
        conversations.MapGet("/{id:guid}/messages", GetMessagesAsync);

        return app;
    }

    private static Task<List<ConversationSummaryDto>> GetConversationsAsync(
        ClaimsPrincipal user, ConversationService service, CancellationToken cancellationToken) =>
        service.GetConversationsAsync(user, cancellationToken);

    private static async Task<Results<Ok<ConversationSummaryDto>, NotFound>> GetConversationAsync(
        Guid id, ClaimsPrincipal user, ConversationService service, CancellationToken cancellationToken) =>
        await service.GetConversationAsync(user, id, cancellationToken) is { } conversation
            ? TypedResults.Ok(conversation)
            : TypedResults.NotFound();

    private static async Task<Results<Ok<MessagePageDto>, NotFound>> GetMessagesAsync(
        Guid id, DateTimeOffset? before, ClaimsPrincipal user, ConversationService service, CancellationToken cancellationToken) =>
        await service.GetMessagesAsync(user, id, before, cancellationToken) is { } page
            ? TypedResults.Ok(page)
            : TypedResults.NotFound();
}
