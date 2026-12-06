using System.Net;
using System.Net.Http.Json;
using InnSide.Contracts;
using InnSide.Contracts.Auth;
using InnSide.Contracts.Messaging;
using InnSide.Tests.Infrastructure;

namespace InnSide.Tests;

/// <summary>
/// Messaging (Phase 5). Tests share the demo hotel, so each one keeps to its own conversations:
/// the seeded direct messages are only read here, each test that needs a direct message uses its
/// own pair of demo users, only one test posts in a demo channel (Maintenance), and tests that
/// count unread channel messages use a hotel of their own (<see cref="OtherProperty"/>).
/// </summary>
public sealed class MessagingTests(InnSideAppFactory factory)
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Every_property_has_an_all_staff_channel_and_one_per_department()
    {
        var other = await OtherProperty.CreateAsync(factory);
        using var olivia = await factory.CreateSignedInClientAsync(other.UserName);
        using var alex = await factory.CreateSignedInClientAsync("alex");

        var hers = await GetConversationsAsync(olivia);
        var his = await GetConversationsAsync(alex);

        Assert.Equal([("All staff", ConversationKind.AllStaff), ("Front desk", ConversationKind.Department)],
            hers.Select(c => (c.Name, c.Kind)));
        Assert.Equal(["All staff", "Front desk", "Housekeeping", "Maintenance", "Management"],
            his.Where(c => c.Kind != ConversationKind.Direct).Select(c => c.Name));
    }

    [Fact]
    public async Task The_seeded_messages_are_there_and_only_alexs_question_is_unread_for_maria()
    {
        using var maria = await factory.CreateSignedInClientAsync("maria");

        var conversations = await GetConversationsAsync(maria);

        var alex = Assert.Single(conversations, c => c.Kind == ConversationKind.Direct && c.Name == "Alex");
        Assert.Equal(("Is 210 likely ready by noon?", 1), (alex.LastMessage?.Text, alex.UnreadCount));
        Assert.Equal("Front desk", alex.OtherPerson?.Department.Name);
        Assert.Contains(conversations, c => c.Name == "Dave" && c.LastMessage?.Text == "Thanks, towels are down in 211" && c.UnreadCount == 0);
        Assert.Contains(conversations, c => c.Name == "Jordan" && c.LastMessage?.Text == "Great work on the inspection.");

        // Direct messages come after the channels, most recent first.
        Assert.Equal(["Alex", "Dave", "Jordan"], conversations.Where(c => c.Kind == ConversationKind.Direct).Select(c => c.Name).Take(3));

        var housekeeping = conversations.Single(c => c.Name == "Housekeeping");
        Assert.Equal(0, housekeeping.UnreadCount);
        var page = await GetMessagesAsync(maria, housekeeping.Id);
        Assert.Equal(
            ["Inspection walk at 10, floors 2 and 3.", "Maria, can you start with 3?", "On it. Starting on 3 now."],
            page.Messages.Select(m => m.Text).Take(3));
        Assert.Equal(["Jordan", "Jordan", "Maria"], page.Messages.Select(m => m.Sender.DisplayName).Take(3));
    }

    [Fact]
    public async Task Direct_messages_are_private_to_their_two_people()
    {
        using var maria = await factory.CreateSignedInClientAsync("maria");
        using var dave = await factory.CreateSignedInClientAsync("dave");
        var withAlex = (await GetConversationsAsync(maria)).Single(c => c.Kind == ConversationKind.Direct && c.Name == "Alex");

        Assert.DoesNotContain(await GetConversationsAsync(dave), c => c.Id == withAlex.Id);
        await AssertStatusAsync(dave.GetAsync(ApiRoutes.Conversations.ById(withAlex.Id), CancellationToken), HttpStatusCode.NotFound);
        await AssertStatusAsync(dave.GetAsync(ApiRoutes.Conversations.Messages(withAlex.Id), CancellationToken), HttpStatusCode.NotFound);
        await AssertStatusAsync(dave.PostAsync(ApiRoutes.Conversations.Read(withAlex.Id), null, CancellationToken), HttpStatusCode.NotFound);
        await AssertStatusAsync(
            dave.PostAsJsonAsync(ApiRoutes.Conversations.Messages(withAlex.Id), new SendMessageDto { Text = "Hi" }, CancellationToken),
            HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task A_direct_message_arrives_live_for_both_people_and_unread_counts_follow()
    {
        await using var samLive = await factory.ListenForMessagesAsync("sam");
        await using var samReads = await factory.ListenForConversationReadsAsync("sam");
        await using var alexLive = await factory.ListenForMessagesAsync("alex");
        await using var mariaLive = await factory.ListenForMessagesAsync("maria");
        using var alex = await factory.CreateSignedInClientAsync("alex");
        using var sam = await factory.CreateSignedInClientAsync("sam");
        var samId = (await MeAsync(sam)).Id;

        var conversation = await StartDirectAsync(alex, samId);
        var text = $"Can you cover the desk at 6? {Guid.NewGuid():N}";
        var sent = await SendAsync(alex, conversation.Id, text);

        var received = await samLive.WaitForAsync(e => e.Message.Id == sent.Id);
        Assert.Equal((conversation.Id, ConversationKind.Direct, "Alex"), (received.ConversationId, received.Kind, received.Message.Sender.DisplayName));
        await alexLive.WaitForAsync(e => e.Message.Id == sent.Id);

        var forSam = (await GetConversationsAsync(sam)).Single(c => c.Id == conversation.Id);
        var forAlex = (await GetConversationsAsync(alex)).Single(c => c.Id == conversation.Id);
        Assert.Equal(("Alex", 1, text), (forSam.Name, forSam.UnreadCount, forSam.LastMessage?.Text));
        Assert.Equal(("Sam", 0), (forAlex.Name, forAlex.UnreadCount)); // their own message

        using var read = await sam.PostAsync(ApiRoutes.Conversations.Read(conversation.Id), null, CancellationToken);
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        var readEvent = await samReads.WaitForAsync(e => e.ConversationId == conversation.Id);
        Assert.Equal(sent.CreatedAt, readEvent.LastReadAt);
        Assert.Equal(0, (await GetConversationsAsync(sam)).Single(c => c.Id == conversation.Id).UnreadCount);

        // Sam answers: now Alex has one unread, and nobody else heard about any of it.
        var reply = await SendAsync(sam, conversation.Id, "Sure, see you then.");
        await alexLive.WaitForAsync(e => e.Message.Id == reply.Id);
        Assert.Equal(1, (await GetConversationsAsync(alex)).Single(c => c.Id == conversation.Id).UnreadCount);
        Assert.False(mariaLive.HasReceived(e => e.ConversationId == conversation.Id));
    }

    [Fact]
    public async Task A_channel_message_reaches_everyone_and_counts_as_unread_until_they_read_it()
    {
        await using var mariaLive = await factory.ListenForMessagesAsync("maria");
        using var maria = await factory.CreateSignedInClientAsync("maria");
        using var dave = await factory.CreateSignedInClientAsync("dave");
        var maintenance = (await GetConversationsAsync(maria)).Single(c => c.Name == "Maintenance");
        await PostOkAsync(maria, ApiRoutes.Conversations.Read(maintenance.Id));

        var sent = await SendAsync(dave, maintenance.Id, $"Pool pump is back on {Guid.NewGuid():N}");

        var received = await mariaLive.WaitForAsync(e => e.Message.Id == sent.Id);
        Assert.Equal(ConversationKind.Department, received.Kind);
        var unread = (await GetConversationsAsync(maria)).Single(c => c.Id == maintenance.Id);
        Assert.Equal((1, sent.Id), (unread.UnreadCount, unread.LastMessage?.Id));

        await PostOkAsync(maria, ApiRoutes.Conversations.Read(maintenance.Id));
        Assert.Equal(0, (await GetConversationsAsync(maria)).Single(c => c.Id == maintenance.Id).UnreadCount);
    }

    [Fact]
    public async Task Unread_counts_stay_right_when_switching_between_conversations()
    {
        var other = await OtherProperty.CreateAsync(factory);
        using var olivia = await factory.CreateSignedInClientAsync(other.UserName);
        using var oscar = await factory.CreateSignedInClientAsync(other.SecondUserName);
        var channels = await GetConversationsAsync(olivia);
        var allStaff = channels.Single(c => c.Kind == ConversationKind.AllStaff);
        var frontDesk = channels.Single(c => c.Kind == ConversationKind.Department);

        await SendAsync(olivia, allStaff.Id, "Morning, everyone.");
        await SendAsync(olivia, allStaff.Id, "Coffee is in the back office.");
        await SendAsync(olivia, frontDesk.Id, "The printer is jammed again.");
        var direct = await StartDirectAsync(olivia, (await MeAsync(oscar)).Id);
        await SendAsync(olivia, direct.Id, "Got a minute?");

        Assert.Equal([2, 1, 1], Unread(await GetConversationsAsync(oscar)));

        // Oscar opens All staff, then the direct message: each clears only itself.
        await PostOkAsync(oscar, ApiRoutes.Conversations.Read(allStaff.Id));
        Assert.Equal([0, 1, 1], Unread(await GetConversationsAsync(oscar)));
        await PostOkAsync(oscar, ApiRoutes.Conversations.Read(direct.Id));
        Assert.Equal([0, 1, 0], Unread(await GetConversationsAsync(oscar)));

        // A new message in a conversation he already read counts again.
        await SendAsync(olivia, allStaff.Id, "Never mind, it's gone.");
        Assert.Equal([1, 1, 0], Unread(await GetConversationsAsync(oscar)));

        // The sender has nothing unread anywhere.
        Assert.All(await GetConversationsAsync(olivia), c => Assert.Equal(0, c.UnreadCount));

        static List<int> Unread(List<ConversationDto> conversations) => conversations.ConvertAll(c => c.UnreadCount);
    }

    [Fact]
    public async Task Paging_walks_back_through_the_history()
    {
        var other = await OtherProperty.CreateAsync(factory);
        using var olivia = await factory.CreateSignedInClientAsync(other.UserName);
        var allStaff = (await GetConversationsAsync(olivia)).Single(c => c.Kind == ConversationKind.AllStaff);
        const int count = MessageLimits.PageSize + 5;
        for (var i = 1; i <= count; i++)
        {
            await SendAsync(olivia, allStaff.Id, $"Message {i}");
        }

        var newest = await GetMessagesAsync(olivia, allStaff.Id);
        var earlier = await GetMessagesAsync(olivia, allStaff.Id, before: newest.Messages[0].Id);

        Assert.True(newest.HasMore);
        Assert.Equal(Enumerable.Range(6, MessageLimits.PageSize).Select(i => $"Message {i}"), newest.Messages.Select(m => m.Text));
        Assert.False(earlier.HasMore);
        Assert.Equal(Enumerable.Range(1, 5).Select(i => $"Message {i}"), earlier.Messages.Select(m => m.Text));
    }

    [Fact]
    public async Task Starting_a_direct_message_again_opens_the_same_one()
    {
        using var dave = await factory.CreateSignedInClientAsync("dave");
        using var jordan = await factory.CreateSignedInClientAsync("jordan");
        var daveId = (await MeAsync(dave)).Id;
        var jordanId = (await MeAsync(jordan)).Id;

        var first = await StartDirectAsync(dave, jordanId);
        var again = await StartDirectAsync(dave, jordanId);
        var fromJordan = await StartDirectAsync(jordan, daveId);

        Assert.Equal(first.Id, again.Id);
        Assert.Equal(first.Id, fromJordan.Id);
        Assert.Equal(("Jordan", "General manager"), (first.Name, first.OtherPerson?.JobTitle));
        Assert.Equal("Dave", fromJordan.Name);
    }

    [Fact]
    public async Task An_empty_direct_message_stays_out_of_the_list()
    {
        var other = await OtherProperty.CreateAsync(factory);
        using var olivia = await factory.CreateSignedInClientAsync(other.UserName);
        using var oscar = await factory.CreateSignedInClientAsync(other.SecondUserName);

        var direct = await StartDirectAsync(olivia, (await MeAsync(oscar)).Id);

        Assert.DoesNotContain(await GetConversationsAsync(olivia), c => c.Id == direct.Id);
        Assert.DoesNotContain(await GetConversationsAsync(oscar), c => c.Id == direct.Id);
    }

    [Fact]
    public async Task You_cant_message_yourself_or_someone_at_another_property()
    {
        var other = await OtherProperty.CreateAsync(factory);
        using var olivia = await factory.CreateSignedInClientAsync(other.UserName);
        using var alex = await factory.CreateSignedInClientAsync("alex");
        var alexId = (await MeAsync(alex)).Id;
        var oliviaId = (await MeAsync(olivia)).Id;

        await AssertStatusAsync(alex.PostAsJsonAsync(ApiRoutes.Conversations.Direct, new StartDirectMessageDto { UserId = alexId }, CancellationToken), HttpStatusCode.BadRequest);
        await AssertStatusAsync(alex.PostAsJsonAsync(ApiRoutes.Conversations.Direct, new StartDirectMessageDto { UserId = oliviaId }, CancellationToken), HttpStatusCode.BadRequest);

        // Nor read another property's channels.
        var allStaff = (await GetConversationsAsync(alex)).Single(c => c.Kind == ConversationKind.AllStaff);
        await AssertStatusAsync(olivia.GetAsync(ApiRoutes.Conversations.Messages(allStaff.Id), CancellationToken), HttpStatusCode.NotFound);
        Assert.DoesNotContain(await GetPeopleAsync(alex), p => p.Id == oliviaId);
    }

    [Fact]
    public async Task Messages_need_text()
    {
        var other = await OtherProperty.CreateAsync(factory);
        using var olivia = await factory.CreateSignedInClientAsync(other.UserName);
        var allStaff = (await GetConversationsAsync(olivia)).Single(c => c.Kind == ConversationKind.AllStaff);

        await AssertStatusAsync(olivia.PostAsJsonAsync(ApiRoutes.Conversations.Messages(allStaff.Id), new SendMessageDto { Text = "   " }, CancellationToken), HttpStatusCode.BadRequest);
        await AssertStatusAsync(
            olivia.PostAsJsonAsync(ApiRoutes.Conversations.Messages(allStaff.Id), new SendMessageDto { Text = new string('a', MessageLimits.TextMaxLength + 1) }, CancellationToken),
            HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task People_lists_everyone_at_the_property_by_department()
    {
        using var maria = await factory.CreateSignedInClientAsync("maria");

        var people = await GetPeopleAsync(maria);

        var demo = people.Where(p => p.DisplayName is "Alex" or "Sam" or "Maria" or "Dave" or "Jordan").Select(p => p.DisplayName);
        Assert.Equal(["Alex", "Sam", "Maria", "Dave", "Jordan"], demo);
        Assert.Equal("General manager", people.Single(p => p.DisplayName == "Jordan").JobTitle);
    }

    private static async Task<List<ConversationDto>> GetConversationsAsync(HttpClient client) =>
        await client.GetFromJsonAsync<List<ConversationDto>>(ApiRoutes.Conversations.Prefix, CancellationToken)
            ?? throw new InvalidOperationException("No conversations.");

    private static async Task<MessagePageDto> GetMessagesAsync(HttpClient client, Guid conversationId, Guid? before = null) =>
        await client.GetFromJsonAsync<MessagePageDto>(ApiRoutes.Conversations.Messages(conversationId, before), CancellationToken)
            ?? throw new InvalidOperationException("No page.");

    private static async Task<List<PersonDto>> GetPeopleAsync(HttpClient client) =>
        await client.GetFromJsonAsync<List<PersonDto>>(ApiRoutes.People, CancellationToken)
            ?? throw new InvalidOperationException("No people.");

    private static async Task<CurrentUserDto> MeAsync(HttpClient client) =>
        await client.GetFromJsonAsync<CurrentUserDto>(ApiRoutes.Auth.Me, CancellationToken)
            ?? throw new InvalidOperationException("Not signed in.");

    private static async Task<ConversationDto> StartDirectAsync(HttpClient client, Guid userId)
    {
        using var response = await client.PostAsJsonAsync(ApiRoutes.Conversations.Direct, new StartDirectMessageDto { UserId = userId }, CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<ConversationDto>(CancellationToken) ?? throw new InvalidOperationException("No body.");
    }

    private static async Task<MessageDto> SendAsync(HttpClient client, Guid conversationId, string text)
    {
        using var response = await client.PostAsJsonAsync(ApiRoutes.Conversations.Messages(conversationId), new SendMessageDto { Text = text }, CancellationToken);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<MessageDto>(CancellationToken) ?? throw new InvalidOperationException("No body.");
    }

    private static async Task PostOkAsync(HttpClient client, string uri)
    {
        using var response = await client.PostAsync(uri, content: null, CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task AssertStatusAsync(Task<HttpResponseMessage> request, HttpStatusCode expected)
    {
        using var response = await request;
        Assert.Equal(expected, response.StatusCode);
    }
}
