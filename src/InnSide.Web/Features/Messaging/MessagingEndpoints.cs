using System.Security.Claims;
using InnSide.Contracts;
using InnSide.Contracts.Messaging;
using Microsoft.AspNetCore.Http.HttpResults;

namespace InnSide.Web.Features.Messaging;

public static class MessagingEndpoints
{
    public static IEndpointRouteBuilder MapMessagingEndpoints(this IEndpointRouteBuilder app)
    {
        var conversations = app.MapGroup(ApiRoutes.Conversations.Prefix).RequireAuthorization().WithTags("Messaging");

        conversations.MapGet("/", GetConversationsAsync);
        conversations.MapPost("/direct", StartDirectAsync);
        conversations.MapGet("/{id:guid}", GetConversationAsync);
        conversations.MapGet("/{id:guid}/messages", GetMessagesAsync);
        conversations.MapPost("/{id:guid}/messages", SendAsync);
        conversations.MapPost("/{id:guid}/read", MarkReadAsync);

        app.MapGet(ApiRoutes.People, GetPeopleAsync).RequireAuthorization().WithTags("Messaging");

        return app;
    }

    private static Task<List<ConversationDto>> GetConversationsAsync(
        ClaimsPrincipal user, MessagingService service, CancellationToken cancellationToken) =>
        service.GetConversationsAsync(user, cancellationToken);

    private static async Task<Results<Ok<ConversationDto>, ProblemHttpResult>> StartDirectAsync(
        StartDirectMessageDto input, ClaimsPrincipal user, MessagingService service, CancellationToken cancellationToken) =>
        (await service.StartDirectAsync(user, input.UserId, cancellationToken)).ToHttpResult();

    private static async Task<Results<Ok<ConversationDto>, ProblemHttpResult>> GetConversationAsync(
        Guid id, ClaimsPrincipal user, MessagingService service, CancellationToken cancellationToken) =>
        (await service.GetConversationAsync(user, id, cancellationToken)).ToHttpResult();

    private static async Task<Results<Ok<MessagePageDto>, ProblemHttpResult>> GetMessagesAsync(
        Guid id, Guid? before, ClaimsPrincipal user, MessagingService service, CancellationToken cancellationToken) =>
        (await service.GetMessagesAsync(user, id, before, cancellationToken)).ToHttpResult();

    private static async Task<Results<Created<MessageDto>, ProblemHttpResult>> SendAsync(
        Guid id, SendMessageDto input, ClaimsPrincipal user, MessagingService service, CancellationToken cancellationToken)
    {
        var result = await service.SendAsync(user, id, input, cancellationToken);
        return result.Value is { } message
            ? TypedResults.Created(ApiRoutes.Conversations.Messages(id), message)
            : result.Failure!.ToProblem();
    }

    private static async Task<Results<Ok<ConversationReadEvent>, ProblemHttpResult>> MarkReadAsync(
        Guid id, ClaimsPrincipal user, MessagingService service, CancellationToken cancellationToken) =>
        (await service.MarkReadAsync(user, id, cancellationToken)).ToHttpResult();

    private static Task<List<PersonDto>> GetPeopleAsync(MessagingService service, CancellationToken cancellationToken) =>
        service.GetPeopleAsync(cancellationToken);
}
