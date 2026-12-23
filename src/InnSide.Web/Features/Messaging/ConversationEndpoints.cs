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
        conversations.MapPost("/{id:guid}/messages", SendAsync);
        conversations.MapDelete("/{id:guid}/messages/{messageId:guid}", DeleteMessageAsync);
        conversations.MapPost("/{id:guid}/read", MarkReadAsync);
        conversations.MapPost("/{id:guid}/typing", NotifyTypingAsync);
        conversations.MapPost("/direct", StartDirectAsync);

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

    private static async Task<Results<Ok<MessageDto>, ProblemHttpResult>> SendAsync(
        Guid id, SendMessageDto input, ClaimsPrincipal user, ConversationService service, CancellationToken cancellationToken) =>
        (await service.SendAsync(user, id, input, cancellationToken)).ToOk();

    private static async Task<Results<NoContent, ProblemHttpResult>> DeleteMessageAsync(
        Guid id, Guid messageId, ClaimsPrincipal user, ConversationService service, CancellationToken cancellationToken) =>
        await service.DeleteMessageAsync(user, id, messageId, cancellationToken) is { } failure
            ? failure.ToProblem()
            : TypedResults.NoContent();

    private static async Task<Results<Ok<ConversationSummaryDto>, ProblemHttpResult>> MarkReadAsync(
        Guid id, ClaimsPrincipal user, ConversationService service, CancellationToken cancellationToken) =>
        (await service.MarkReadAsync(user, id, cancellationToken)).ToOk();

    private static async Task<Results<NoContent, ProblemHttpResult>> NotifyTypingAsync(
        Guid id, ClaimsPrincipal user, ConversationService service, CancellationToken cancellationToken) =>
        await service.NotifyTypingAsync(user, id, cancellationToken) is { } failure
            ? failure.ToProblem()
            : TypedResults.NoContent();

    private static async Task<Results<Ok<ConversationSummaryDto>, ProblemHttpResult>> StartDirectAsync(
        StartDirectMessageDto input, ClaimsPrincipal user, ConversationService service, CancellationToken cancellationToken) =>
        (await service.StartDirectAsync(user, input, cancellationToken)).ToOk();
}
