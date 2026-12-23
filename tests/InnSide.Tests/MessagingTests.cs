using System.Net;
using System.Net.Http.Json;
using InnSide.Contracts;
using InnSide.Contracts.Auth;
using InnSide.Contracts.Messaging;
using InnSide.Tests.Infrastructure;
using InnSide.Web.Data;
using InnSide.Web.Data.Seed;
using InnSide.Web.Features.Messaging;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace InnSide.Tests;

/// <summary>
/// Messaging (Phase 5). Tests share the demo hotel and run in parallel, so tests that write use a
/// hotel of their own (<see cref="OtherProperty"/>), and the demo hotel's conversations stay as seeded.
/// </summary>
public sealed class MessagingTests(InnSideAppFactory factory)
{
    private static readonly TimeZoneInfo PropertyZone = TimeZoneInfo.FindSystemTimeZoneById(DemoData.TimeZoneId);

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_demo_hotel_has_an_all_staff_channel_and_one_for_each_department()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<InnSideDbContext>();

        // The app seeded on startup. Seeding again only fills in what's missing, so it adds no channels.
        await scope.ServiceProvider.GetRequiredService<DemoSeeder>().SeedAsync(CancellationToken);

        var propertyId = await db.Properties
            .Where(p => p.Name == DemoData.PropertyName)
            .Select(p => p.Id)
            .SingleAsync(CancellationToken);
        using var _ = scope.ServiceProvider.GetRequiredService<TenantContext>().BeginScope(propertyId);

        var channels = await db.Conversations
            .Where(c => c.Kind != ConversationKind.Direct)
            .Select(c => new { c.Kind, Department = c.Department == null ? null : c.Department.Name })
            .ToListAsync(CancellationToken);

        Assert.Equal(5, channels.Count);
        Assert.Single(channels, c => c.Kind == ConversationKind.AllStaff && c.Department == null);
        Assert.Equal(
            ["Front desk", "Housekeeping", "Maintenance", "Management"],
            channels.Where(c => c.Kind == ConversationKind.Department).Select(c => c.Department).Order());
    }

    [Fact]
    public async Task A_property_cant_have_two_conversations_with_the_same_key()
    {
        var other = await OtherProperty.CreateAsync(factory);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<InnSideDbContext>();
        var organizationId = await db.Properties
            .Where(p => p.Id == other.PropertyId)
            .Select(p => p.OrganizationId)
            .SingleAsync(CancellationToken);

        // Keys only have to be unique within a property, so the other hotel can have its own All staff channel...
        db.Conversations.Add(AllStaffChannel());
        await db.SaveChangesAsync(CancellationToken);

        // ...but not a second one.
        db.Conversations.Add(AllStaffChannel());
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(CancellationToken));

        var postgres = Assert.IsType<PostgresException>(error.InnerException);
        Assert.Equal(PostgresErrorCodes.UniqueViolation, postgres.SqlState);
        Assert.Equal("IX_Conversations_PropertyId_Key", postgres.ConstraintName);

        Conversation AllStaffChannel() => new()
        {
            OrganizationId = organizationId,
            PropertyId = other.PropertyId,
            Kind = ConversationKind.AllStaff,
            Key = ConversationKeys.AllStaff,
        };
    }

    [Fact]
    public void A_direct_messages_key_is_the_same_whichever_person_starts_it()
    {
        var alex = Guid.NewGuid();
        var maria = Guid.NewGuid();

        Assert.Equal(ConversationKeys.Direct(alex, maria), ConversationKeys.Direct(maria, alex));
        Assert.NotEqual(ConversationKeys.Direct(alex, maria), ConversationKeys.Direct(alex, Guid.NewGuid()));
    }

    [Fact]
    public async Task Marias_list_has_the_channels_then_her_direct_messages_latest_first()
    {
        using var maria = await factory.CreateSignedInClientAsync("maria");

        var conversations = await GetConversationsAsync(maria);

        // All staff, then her own department's channel, the other channels, and her direct messages.
        Assert.Equal(
            ["All staff", "Housekeeping", "Front desk", "Maintenance", "Management", "Alex", "Dave", "Jordan"],
            conversations.Select(c => c.Name));

        // Each shows its latest message.
        Assert.Equal(
            [
                ("Jordan", "Fire alarm test Monday at 10 AM"),
                ("Maria", "On it. Starting on 3 now."),
                ("Alex", "312 late checkout approved for 1 PM"),
                ("Dave", "Ice machine part arrives Tuesday"),
                ("Jordan", "Holiday schedule draft is posted"),
                ("Alex", "Is 210 likely ready by noon?"),
                ("Maria", "Thanks, towels are down in 211"),
                ("Jordan", "Great work on the inspection."),
            ],
            conversations.Select(c => (c.LastMessage?.Sender.DisplayName, c.LastMessage?.Text)));

        // A direct message says who it's with, and their department.
        Assert.Equal(
            ["Front desk", "Maintenance", "Management"],
            conversations.Where(c => c.Kind == ConversationKind.Direct).Select(c => c.OtherPerson?.Department.Name));
    }

    [Fact]
    public async Task Marias_only_unread_message_is_alexs_question()
    {
        using var maria = await factory.CreateSignedInClientAsync("maria");

        var conversations = await GetConversationsAsync(maria);

        // She has read everything else that's seeded, Housekeeping included: she replied there at 7:02.
        var unread = Assert.Single(conversations, c => c.UnreadCount > 0);
        Assert.Equal(("Alex", 1), (unread.Name, unread.UnreadCount));
        Assert.Null(unread.LastReadAt);

        // On its own, the conversation reads the same as in the list.
        Assert.Equal(unread, await GetConversationAsync(maria, unread.Id));
    }

    [Fact]
    public async Task Everyone_sees_every_channel_but_only_their_own_direct_messages()
    {
        using var alex = await factory.CreateSignedInClientAsync("alex");
        using var sam = await factory.CreateSignedInClientAsync("sam");

        // Front desk comes right after All staff for Alex. He's in one direct message, and he has read everything.
        var alexs = await GetConversationsAsync(alex);
        Assert.Equal(["All staff", "Front desk", "Housekeeping", "Maintenance", "Management", "Maria"], alexs.Select(c => c.Name));
        Assert.All(alexs, c => Assert.Equal(0, c.UnreadCount));

        // Sam isn't in any direct messages yet.
        var sams = await GetConversationsAsync(sam);
        Assert.Equal(["All staff", "Front desk", "Housekeeping", "Maintenance", "Management"], sams.Select(c => c.Name));
    }

    [Fact]
    public async Task A_direct_message_doesnt_exist_for_anyone_outside_it()
    {
        using var maria = await factory.CreateSignedInClientAsync("maria");
        var withDave = Assert.Single(await GetConversationsAsync(maria), c => c.Name == "Dave");

        // Not even for the general manager.
        foreach (var outsider in new[] { "alex", "jordan" })
        {
            using var client = await factory.CreateSignedInClientAsync(outsider);

            Assert.DoesNotContain(await GetConversationsAsync(client), c => c.Id == withDave.Id);
            await AssertNotFoundAsync(client, withDave.Id);
        }
    }

    [Fact]
    public async Task A_conversation_shows_its_messages_oldest_first()
    {
        using var maria = await factory.CreateSignedInClientAsync("maria");
        var housekeeping = Assert.Single(await GetConversationsAsync(maria), c => c.Name == "Housekeeping");

        var page = await GetMessagesAsync(maria, housekeeping.Id);

        Assert.False(page.HasMore);
        Assert.Equal(
            [
                ("Jordan", "Inspection walk at 10, floors 2 and 3."),
                ("Jordan", "Maria, can you start with 3?"),
                ("Maria", "On it. Starting on 3 now."),
            ],
            page.Messages.Select(m => (m.Sender.DisplayName, m.Text)));

        // This morning by the property's clock (yesterday morning if the seed ran before 7:52 AM), so never in the future.
        Assert.Equal(
            [new TimeOnly(6, 55), new TimeOnly(6, 55, 40), new TimeOnly(7, 2)],
            page.Messages.Select(m => TimeOnly.FromDateTime(TimeZoneInfo.ConvertTime(m.CreatedAt, PropertyZone).DateTime)));
        Assert.All(page.Messages, m => Assert.True(m.CreatedAt < DateTimeOffset.UtcNow));
    }

    [Fact]
    public async Task Messages_come_thirty_at_a_time_latest_page_first()
    {
        var other = await OtherProperty.CreateAsync(factory);
        var channelId = await AddAllStaffChannelAsync(other, messageCount: 35);
        using var olivia = await factory.CreateSignedInClientAsync(other.UserName);

        var latest = await GetMessagesAsync(olivia, channelId);

        Assert.True(latest.HasMore);
        Assert.Equal(Numbered(6, 30), latest.Messages.Select(m => m.Text));

        // The page before the oldest message on screen.
        var earlier = await GetMessagesAsync(olivia, channelId, before: latest.Messages[0].CreatedAt);

        Assert.False(earlier.HasMore);
        Assert.Equal(Numbered(1, 5), earlier.Messages.Select(m => m.Text));

        static IEnumerable<string> Numbered(int first, int count) => Enumerable.Range(first, count).Select(i => $"Message {i}");
    }

    [Fact]
    public async Task Conversations_from_another_hotel_are_invisible()
    {
        var other = await OtherProperty.CreateAsync(factory);
        var theirChannelId = await AddAllStaffChannelAsync(other, messageCount: 1);
        using var alex = await factory.CreateSignedInClientAsync("alex");
        using var olivia = await factory.CreateSignedInClientAsync(other.UserName);

        var alexs = await GetConversationsAsync(alex);
        Assert.DoesNotContain(alexs, c => c.Id == theirChannelId);
        await AssertNotFoundAsync(alex, theirChannelId);

        Assert.Equal(theirChannelId, Assert.Single(await GetConversationsAsync(olivia)).Id);
        await AssertNotFoundAsync(olivia, alexs.First(c => c.Kind == ConversationKind.AllStaff).Id);
    }

    [Fact]
    public async Task Conversations_need_a_signed_in_user()
    {
        using var anonymous = factory.CreateCookieClient();
        var id = Guid.NewGuid();

        using var list = await anonymous.GetAsync(ApiRoutes.Conversations.Prefix, CancellationToken);
        using var conversation = await anonymous.GetAsync(ApiRoutes.Conversations.ById(id), CancellationToken);
        using var messages = await anonymous.GetAsync(ApiRoutes.Conversations.Messages(id), CancellationToken);
        using var send = await PostMessageAsync(anonymous, id, "Hello");
        using var delete = await DeleteMessageAsync(anonymous, id, Guid.NewGuid());
        using var read = await anonymous.PostAsync(ApiRoutes.Conversations.Read(id), null, CancellationToken);
        using var typing = await PostTypingAsync(anonymous, id);
        using var start = await PostStartDirectAsync(anonymous, Guid.NewGuid());

        Assert.Equal(HttpStatusCode.Unauthorized, list.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, conversation.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, messages.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, send.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, delete.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, read.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, typing.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, start.StatusCode);
    }

    [Fact]
    public async Task A_message_is_unread_for_everyone_but_its_sender_until_they_read_it()
    {
        var other = await OtherProperty.CreateAsync(factory);
        var oscar = await AddPersonAsync(other, "Oscar");
        var channelId = await AddAllStaffChannelAsync(other, messageCount: 0);
        using var olivia = await factory.CreateSignedInClientAsync(other.UserName);
        using var oscarsClient = await factory.CreateSignedInClientAsync(oscar.UserName);

        var sent = await SendOkAsync(olivia, channelId, "  Pool opens at 9 today  ");
        Assert.Equal(("Olivia", "Pool opens at 9 today"), (sent.Sender.DisplayName, sent.Text));

        // Not unread for Olivia: sending marked the channel read for her, up to her message.
        var oliviaSees = await GetConversationAsync(olivia, channelId);
        Assert.Equal((0, sent.CreatedAt), (oliviaSees.UnreadCount, oliviaSees.LastReadAt));

        // Unread for Oscar, and it's the channel's latest message.
        var oscarSees = await GetConversationAsync(oscarsClient, channelId);
        Assert.Equal((1, sent.Id), (oscarSees.UnreadCount, oscarSees.LastMessage?.Id));

        // Reading it clears the count, until the next message.
        Assert.Equal(0, (await MarkReadOkAsync(oscarsClient, channelId)).UnreadCount);
        await SendOkAsync(olivia, channelId, "Towels are by the door");
        Assert.Equal(1, (await GetConversationAsync(oscarsClient, channelId)).UnreadCount);
    }

    [Fact]
    public async Task Starting_a_direct_message_opens_the_same_one_from_either_side()
    {
        var other = await OtherProperty.CreateAsync(factory);
        var oscar = await AddPersonAsync(other, "Oscar");
        using var olivia = await factory.CreateSignedInClientAsync(other.UserName);
        using var oscarsClient = await factory.CreateSignedInClientAsync(oscar.UserName);

        var started = await StartDirectOkAsync(olivia, oscar.Id);
        var fromOscar = await StartDirectOkAsync(oscarsClient, await GetMyIdAsync(olivia));

        Assert.Equal((ConversationKind.Direct, "Oscar"), (started.Kind, started.Name));
        Assert.Equal((started.Id, "Olivia"), (fromOscar.Id, fromOscar.Name));

        // With no messages, it isn't in either list yet.
        Assert.DoesNotContain(await GetConversationsAsync(olivia), c => c.Id == started.Id);
        Assert.DoesNotContain(await GetConversationsAsync(oscarsClient), c => c.Id == started.Id);

        await SendOkAsync(olivia, started.Id, "Can you cover the desk at 3?");

        Assert.Contains(await GetConversationsAsync(olivia), c => c.Id == started.Id && c.UnreadCount == 0);
        Assert.Contains(await GetConversationsAsync(oscarsClient), c => c.Id == started.Id && c.UnreadCount == 1);
    }

    [Fact]
    public async Task You_cant_start_a_direct_message_with_yourself_or_someone_at_another_hotel()
    {
        var other = await OtherProperty.CreateAsync(factory);
        using var olivia = await factory.CreateSignedInClientAsync(other.UserName);
        using var alex = await factory.CreateSignedInClientAsync("alex");

        await (await PostStartDirectAsync(olivia, await GetMyIdAsync(olivia)))
            .AssertProblemAsync(HttpStatusCode.BadRequest, "yourself");
        await (await PostStartDirectAsync(olivia, await GetMyIdAsync(alex)))
            .AssertProblemAsync(HttpStatusCode.BadRequest, "Choose someone from the list");
    }

    [Fact]
    public async Task Only_its_two_people_can_post_in_or_read_a_direct_message()
    {
        var other = await OtherProperty.CreateAsync(factory);
        var oscar = await AddPersonAsync(other, "Oscar");
        var pat = await AddPersonAsync(other, "Pat");
        using var olivia = await factory.CreateSignedInClientAsync(other.UserName);
        using var patsClient = await factory.CreateSignedInClientAsync(pat.UserName);
        var direct = await StartDirectOkAsync(olivia, oscar.Id);

        await (await PostMessageAsync(patsClient, direct.Id, "Hi both"))
            .AssertProblemAsync(HttpStatusCode.NotFound, "doesn't exist");
        await (await patsClient.PostAsync(ApiRoutes.Conversations.Read(direct.Id), null, CancellationToken))
            .AssertProblemAsync(HttpStatusCode.NotFound, "doesn't exist");

        Assert.Empty((await GetMessagesAsync(olivia, direct.Id)).Messages);
    }

    [Fact]
    public async Task A_message_needs_text_that_fits()
    {
        var other = await OtherProperty.CreateAsync(factory);
        var channelId = await AddAllStaffChannelAsync(other, messageCount: 0);
        using var olivia = await factory.CreateSignedInClientAsync(other.UserName);

        using var blank = await PostMessageAsync(olivia, channelId, "   ");
        using var tooLong = await PostMessageAsync(olivia, channelId, new string('x', MessageLimits.TextMaxLength + 1));

        Assert.Equal(HttpStatusCode.BadRequest, blank.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
        Assert.Empty((await GetMessagesAsync(olivia, channelId)).Messages);
    }

    [Fact]
    public async Task A_direct_message_reaches_its_two_people_live_and_nobody_else()
    {
        var other = await OtherProperty.CreateAsync(factory);
        var oscar = await AddPersonAsync(other, "Oscar");
        var pat = await AddPersonAsync(other, "Pat");
        var channelId = await AddAllStaffChannelAsync(other, messageCount: 0);
        await using var oliviaLive = await factory.ListenForMessageEventsAsync(other.UserName);
        await using var oscarLive = await factory.ListenForMessageEventsAsync(oscar.UserName);
        await using var patLive = await factory.ListenForMessageEventsAsync(pat.UserName);
        using var olivia = await factory.CreateSignedInClientAsync(other.UserName);
        var direct = await StartDirectOkAsync(olivia, oscar.Id);

        var sent = await SendOkAsync(olivia, direct.Id, "Meet at the loading dock?");

        // Both people get it, the sender too, for her other devices.
        Assert.Equal(sent, (await oscarLive.WaitForAsync(e => e.Message.Id == sent.Id)).Message);
        await oliviaLive.WaitForAsync(e => e.Message.Id == sent.Id);

        // A channel message reaches everyone, Pat included. Events arrive in the order they're sent,
        // so if the direct message had gone to Pat, it would show up before this one.
        var announcement = await SendOkAsync(olivia, channelId, "Fire drill at noon");
        var patSawDirect = false;
        await patLive.WaitForAsync(e =>
        {
            patSawDirect |= e.Message.Id == sent.Id;
            return e.Message.Id == announcement.Id;
        });
        Assert.False(patSawDirect);
    }

    [Fact]
    public async Task Typing_shows_live_to_whoever_can_see_the_conversation_and_nobody_else()
    {
        var other = await OtherProperty.CreateAsync(factory);
        var oscar = await AddPersonAsync(other, "Oscar");
        var pat = await AddPersonAsync(other, "Pat");
        var channelId = await AddAllStaffChannelAsync(other, messageCount: 0);
        await using var oscarLive = await factory.ListenForTypingEventsAsync(oscar.UserName);
        await using var patLive = await factory.ListenForTypingEventsAsync(pat.UserName);
        using var olivia = await factory.CreateSignedInClientAsync(other.UserName);
        using var patsClient = await factory.CreateSignedInClientAsync(pat.UserName);
        var direct = await StartDirectOkAsync(olivia, oscar.Id);

        using var inDirect = await PostTypingAsync(olivia, direct.Id);
        Assert.Equal(HttpStatusCode.NoContent, inDirect.StatusCode);
        Assert.Equal(
            new UserTypingEvent(direct.Id, await GetMyIdAsync(olivia), "Olivia"),
            await oscarLive.WaitForAsync(e => e.ConversationId == direct.Id));

        // Pat sees typing in the channel. Events arrive in the order they're sent, so if the direct
        // message's had gone to Pat, it would show up before this one.
        using var inChannel = await PostTypingAsync(olivia, channelId);
        var patSawDirect = false;
        await patLive.WaitForAsync(e =>
        {
            patSawDirect |= e.ConversationId == direct.Id;
            return e.ConversationId == channelId;
        });
        Assert.False(patSawDirect);

        // Nor can Pat show up as typing in someone else's direct message.
        await (await PostTypingAsync(patsClient, direct.Id)).AssertProblemAsync(HttpStatusCode.NotFound, "doesn't exist");
    }

    [Fact]
    public async Task A_deleted_message_keeps_its_place_but_its_text_is_only_in_the_database()
    {
        var other = await OtherProperty.CreateAsync(factory);
        var oscar = await AddPersonAsync(other, "Oscar");
        var channelId = await AddAllStaffChannelAsync(other, messageCount: 0);
        using var olivia = await factory.CreateSignedInClientAsync(other.UserName);
        using var oscarsClient = await factory.CreateSignedInClientAsync(oscar.UserName);
        var kept = await SendOkAsync(olivia, channelId, "Pool opens at 9");
        var sent = await SendOkAsync(olivia, channelId, "Wrong channel, sorry");
        Assert.Equal(2, (await GetConversationAsync(oscarsClient, channelId)).UnreadCount);

        await DeleteMessageOkAsync(olivia, channelId, sent.Id);

        // Everyone sees that it was deleted, its sender too. Nobody gets the text.
        var deleted = sent with { Text = "", IsDeleted = true };
        Assert.Equal([kept, deleted], (await GetMessagesAsync(olivia, channelId)).Messages);
        Assert.Equal([kept, deleted], (await GetMessagesAsync(oscarsClient, channelId)).Messages);

        // It's still the latest message, but it isn't unread anymore.
        var oscarSees = await GetConversationAsync(oscarsClient, channelId);
        Assert.Equal((deleted, 1), (oscarSees.LastMessage, oscarSees.UnreadCount));

        var stored = await GetStoredMessageAsync(other, sent.Id);
        Assert.Equal("Wrong channel, sorry", stored.Text);
        Assert.NotNull(stored.DeletedAt);

        // Deleting it again is fine, and keeps the first time.
        await DeleteMessageOkAsync(olivia, channelId, sent.Id);
        Assert.Equal(stored.DeletedAt, (await GetStoredMessageAsync(other, sent.Id)).DeletedAt);
    }

    [Fact]
    public async Task Only_its_sender_can_delete_a_message()
    {
        var other = await OtherProperty.CreateAsync(factory);
        var oscar = await AddPersonAsync(other, "Oscar");
        var pat = await AddPersonAsync(other, "Pat");
        var channelId = await AddAllStaffChannelAsync(other, messageCount: 0);
        using var olivia = await factory.CreateSignedInClientAsync(other.UserName);
        using var oscarsClient = await factory.CreateSignedInClientAsync(oscar.UserName);
        using var patsClient = await factory.CreateSignedInClientAsync(pat.UserName);
        var direct = await StartDirectOkAsync(olivia, oscar.Id);
        var sent = await SendOkAsync(olivia, direct.Id, "Can you cover the desk at 3?");

        await (await DeleteMessageAsync(oscarsClient, direct.Id, sent.Id))
            .AssertProblemAsync(HttpStatusCode.Forbidden, "your own messages");

        // For Pat, the direct message doesn't exist, and going through a channel Pat can see doesn't help.
        await (await DeleteMessageAsync(patsClient, direct.Id, sent.Id))
            .AssertProblemAsync(HttpStatusCode.NotFound, "conversation doesn't exist");
        await (await DeleteMessageAsync(patsClient, channelId, sent.Id))
            .AssertProblemAsync(HttpStatusCode.NotFound, "message doesn't exist");

        Assert.Equal(sent, Assert.Single((await GetMessagesAsync(olivia, direct.Id)).Messages));
    }

    [Fact]
    public async Task Deleting_a_message_shows_live_to_whoever_can_see_the_conversation_and_nobody_else()
    {
        var other = await OtherProperty.CreateAsync(factory);
        var oscar = await AddPersonAsync(other, "Oscar");
        var pat = await AddPersonAsync(other, "Pat");
        var channelId = await AddAllStaffChannelAsync(other, messageCount: 0);
        await using var oliviaLive = await factory.ListenForDeletedMessagesAsync(other.UserName);
        await using var oscarLive = await factory.ListenForDeletedMessagesAsync(oscar.UserName);
        await using var patLive = await factory.ListenForDeletedMessagesAsync(pat.UserName);
        using var olivia = await factory.CreateSignedInClientAsync(other.UserName);
        var direct = await StartDirectOkAsync(olivia, oscar.Id);
        var inDirect = await SendOkAsync(olivia, direct.Id, "Meet at the loading dock?");
        var inChannel = await SendOkAsync(olivia, channelId, "Fire drill at noon");

        await DeleteMessageOkAsync(olivia, direct.Id, inDirect.Id);
        var expected = new MessageDeletedEvent(direct.Id, inDirect.Id);
        await oscarLive.WaitForAsync(e => e == expected);
        await oliviaLive.WaitForAsync(e => e == expected);

        // Pat sees the channel's. Events arrive in the order they're sent, so if the direct
        // message's had gone to Pat, it would show up before this one.
        await DeleteMessageOkAsync(olivia, channelId, inChannel.Id);
        var patSawDirect = false;
        await patLive.WaitForAsync(e =>
        {
            patSawDirect |= e == expected;
            return e.MessageId == inChannel.Id;
        });
        Assert.False(patSawDirect);
    }

    private static Task<HttpResponseMessage> DeleteMessageAsync(HttpClient client, Guid conversationId, Guid messageId) =>
        client.DeleteAsync(ApiRoutes.Conversations.Message(conversationId, messageId), CancellationToken);

    private static async Task DeleteMessageOkAsync(HttpClient client, Guid conversationId, Guid messageId)
    {
        using var response = await DeleteMessageAsync(client, conversationId, messageId);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    /// <summary>The message's row, as someone auditing the database would find it.</summary>
    private async Task<Message> GetStoredMessageAsync(OtherProperty other, Guid messageId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        using var tenant = scope.ServiceProvider.GetRequiredService<TenantContext>().BeginScope(other.PropertyId);
        var db = scope.ServiceProvider.GetRequiredService<InnSideDbContext>();
        return await db.Messages.AsNoTracking().SingleAsync(m => m.Id == messageId, CancellationToken);
    }

    private static Task<HttpResponseMessage> PostTypingAsync(HttpClient client, Guid conversationId) =>
        client.PostAsync(ApiRoutes.Conversations.Typing(conversationId), null, CancellationToken);

    private static async Task<List<ConversationSummaryDto>> GetConversationsAsync(HttpClient client) =>
        await client.GetFromJsonAsync<List<ConversationSummaryDto>>(ApiRoutes.Conversations.Prefix, CancellationToken) ?? [];

    private static async Task<ConversationSummaryDto> GetConversationAsync(HttpClient client, Guid id) =>
        await client.GetFromJsonAsync<ConversationSummaryDto>(ApiRoutes.Conversations.ById(id), CancellationToken)
            ?? throw new InvalidOperationException("The response had no conversation.");

    private static async Task<MessagePageDto> GetMessagesAsync(HttpClient client, Guid id, DateTimeOffset? before = null)
    {
        var uri = before is { } value
            ? $"{ApiRoutes.Conversations.Messages(id)}?before={Uri.EscapeDataString(value.ToString("O"))}"
            : ApiRoutes.Conversations.Messages(id);

        return await client.GetFromJsonAsync<MessagePageDto>(uri, CancellationToken)
            ?? throw new InvalidOperationException("The response had no page.");
    }

    private static Task<HttpResponseMessage> PostMessageAsync(HttpClient client, Guid conversationId, string text) =>
        client.PostAsJsonAsync(ApiRoutes.Conversations.Messages(conversationId), new SendMessageDto { Text = text }, CancellationToken);

    private static async Task<MessageDto> SendOkAsync(HttpClient client, Guid conversationId, string text) =>
        await (await PostMessageAsync(client, conversationId, text)).ReadOkAsync<MessageDto>();

    private static async Task<ConversationSummaryDto> MarkReadOkAsync(HttpClient client, Guid conversationId) =>
        await (await client.PostAsync(ApiRoutes.Conversations.Read(conversationId), null, CancellationToken))
            .ReadOkAsync<ConversationSummaryDto>();

    private static Task<HttpResponseMessage> PostStartDirectAsync(HttpClient client, Guid userId) =>
        client.PostAsJsonAsync(ApiRoutes.Conversations.Direct, new StartDirectMessageDto { UserId = userId }, CancellationToken);

    private static async Task<ConversationSummaryDto> StartDirectOkAsync(HttpClient client, Guid userId) =>
        await (await PostStartDirectAsync(client, userId)).ReadOkAsync<ConversationSummaryDto>();

    private static async Task<Guid> GetMyIdAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<CurrentUserDto>(ApiRoutes.Auth.Me, CancellationToken))!.Id;

    private static async Task AssertNotFoundAsync(HttpClient client, Guid conversationId)
    {
        using var conversation = await client.GetAsync(ApiRoutes.Conversations.ById(conversationId), CancellationToken);
        using var messages = await client.GetAsync(ApiRoutes.Conversations.Messages(conversationId), CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, conversation.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, messages.StatusCode);
    }

    /// <summary>Gives the other hotel an All staff channel with "Message 1", "Message 2"... from its user, a minute apart.</summary>
    private async Task<Guid> AddAllStaffChannelAsync(OtherProperty other, int messageCount)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<InnSideDbContext>();
        var user = await db.Users
            .Where(u => u.UserName == other.UserName)
            .Select(u => new { u.Id, u.OrganizationId })
            .SingleAsync(CancellationToken);

        var channel = new Conversation
        {
            OrganizationId = user.OrganizationId,
            PropertyId = other.PropertyId,
            Kind = ConversationKind.AllStaff,
            Key = ConversationKeys.AllStaff,
        };

        var start = DateTimeOffset.UtcNow.AddHours(-1);
        for (var i = 1; i <= messageCount; i++)
        {
            channel.Messages.Add(new Message
            {
                OrganizationId = user.OrganizationId,
                PropertyId = other.PropertyId,
                SenderId = user.Id,
                Text = $"Message {i}",
                CreatedAt = start.AddMinutes(i),
            });
        }

        db.Conversations.Add(channel);
        await db.SaveChangesAsync(CancellationToken);
        return channel.Id;
    }

    /// <summary>Adds someone else to the other hotel's department, with the demo password.</summary>
    private async Task<(Guid Id, string UserName)> AddPersonAsync(OtherProperty other, string name)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<InnSideDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var organizationId = await db.Properties
            .Where(p => p.Id == other.PropertyId)
            .Select(p => p.OrganizationId)
            .SingleAsync(CancellationToken);

        var user = new AppUser
        {
            UserName = $"{name.ToLowerInvariant()}-{Guid.NewGuid().ToString("N")[..8]}",
            DisplayName = name,
            OrganizationId = organizationId,
            PropertyId = other.PropertyId,
            DepartmentId = other.DepartmentId,
        };
        var result = await userManager.CreateAsync(user, DemoData.Password);
        Assert.True(result.Succeeded, string.Join(" ", result.Errors.Select(e => e.Description)));

        return (user.Id, user.UserName);
    }
}
