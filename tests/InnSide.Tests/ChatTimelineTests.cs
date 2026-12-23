using InnSide.Contracts.Messaging;
using InnSide.Contracts.Properties;
using InnSide.UI.Services;

namespace InnSide.Tests;

/// <summary>How the conversation screen lays out messages: day dividers, the "New" divider and groups.</summary>
public sealed class ChatTimelineTests
{
    private static readonly UserSummaryDto Maria = Person("Maria", DepartmentKind.Housekeeping);
    private static readonly UserSummaryDto Jordan = Person("Jordan", DepartmentKind.Management);
    private static readonly UserSummaryDto Alex = Person("Alex", DepartmentKind.FrontDesk);

    private static readonly DateTimeOffset Morning = new(2026, 12, 5, 6, 55, 0, TimeSpan.Zero);

    [Fact]
    public void Consecutive_messages_from_one_person_are_grouped()
    {
        var items = Build(
        [
            Message(Jordan, Morning, "Inspection walk at 10, floors 2 and 3."),
            Message(Jordan, Morning.AddSeconds(40), "Maria, can you start with 3?"),
            Message(Maria, Morning.AddMinutes(7), "On it. Starting on 3 now."),
        ]);

        Assert.Equal(["Day", "Jordan: 2", "Maria (me): 1"], Describe(items));
    }

    [Fact]
    public void A_long_pause_starts_a_new_group()
    {
        var items = Build(
        [
            Message(Alex, Morning, "Heads up: urgent request for 305."),
            Message(Alex, Morning + ChatTimeline.GroupGap, "Within ten minutes, so the same group."),
            Message(Alex, Morning + ChatTimeline.GroupGap * 2 + TimeSpan.FromSeconds(1), "Past it, so a new one."),
        ]);

        Assert.Equal(["Day", "Alex: 2", "Alex: 1"], Describe(items));
    }

    [Fact]
    public void Each_day_starts_with_a_divider()
    {
        var items = Build(
        [
            Message(Jordan, Morning.AddDays(-1), "Great work on the inspection."),
            Message(Jordan, Morning, "Inspection walk at 10."),
        ]);

        Assert.Equal(["Day", "Jordan: 1", "Day", "Jordan: 1"], Describe(items));
        Assert.Equal(
            [new DateOnly(2026, 12, 4), new DateOnly(2026, 12, 5)],
            items.OfType<DayDivider>().Select(d => d.Date));
    }

    [Fact]
    public void The_new_divider_goes_before_the_first_message_from_someone_else_after_the_read_position()
    {
        var items = Build(
        [
            Message(Jordan, Morning, "Read already."),
            Message(Maria, Morning.AddMinutes(2), "My own messages are never new."),
            Message(Alex, Morning.AddMinutes(3), "Thanks Maria!"),
            Message(Alex, Morning.AddMinutes(4), "Also new, but the divider is only once."),
        ], lastReadAt: Morning.AddMinutes(1));

        Assert.Equal(["Day", "Jordan: 1", "Maria (me): 1", "New", "Alex: 2"], Describe(items));
    }

    [Fact]
    public void The_new_divider_splits_a_group()
    {
        var items = Build(
        [
            Message(Alex, Morning, "Read."),
            Message(Alex, Morning.AddMinutes(2), "Not read yet."),
        ], lastReadAt: Morning.AddMinutes(1));

        Assert.Equal(["Day", "Alex: 1", "New", "Alex: 1"], Describe(items));
    }

    [Fact]
    public void A_conversation_never_read_is_new_from_the_first_message_by_someone_else()
    {
        var items = Build([Message(Alex, Morning, "Is 210 likely ready by noon?")], lastReadAt: null);

        Assert.Equal(["Day", "New", "Alex: 1"], Describe(items));
    }

    [Fact]
    public void The_new_divider_skips_deleted_messages()
    {
        var items = Build(
        [
            Message(Alex, Morning, "") with { IsDeleted = true },
            Message(Alex, Morning.AddMinutes(1), "Not read yet."),
        ], lastReadAt: null);

        Assert.Equal(["Day", "Alex: 1", "New", "Alex: 1"], Describe(items));
    }

    [Fact]
    public void Nothing_unread_means_no_new_divider()
    {
        var items = Build([Message(Alex, Morning, "Read.")], lastReadAt: Morning);

        Assert.DoesNotContain(items, item => item is NewDivider);
    }

    /// <summary>Maria's view, with everything already read.</summary>
    private static List<ChatItem> Build(MessageDto[] messages) => Build(messages, lastReadAt: DateTimeOffset.MaxValue);

    /// <summary>Maria's view, read up to <paramref name="lastReadAt"/> (null: never read). Dates are taken in UTC.</summary>
    private static List<ChatItem> Build(MessageDto[] messages, DateTimeOffset? lastReadAt) =>
        ChatTimeline.Build(messages, Maria.Id, lastReadAt, at => DateOnly.FromDateTime(at.UtcDateTime));

    /// <summary>"Day", "New", or "Name: number of messages", with "(me)" for the viewer's own.</summary>
    private static List<string> Describe(IEnumerable<ChatItem> items) =>
        items.Select(item => item switch
        {
            DayDivider => "Day",
            NewDivider => "New",
            MessageGroup group => $"{group.Sender.DisplayName}{(group.IsMine ? " (me)" : "")}: {group.Messages.Count}",
            _ => "?",
        }).ToList();

    private static MessageDto Message(UserSummaryDto sender, DateTimeOffset at, string text) =>
        new(Guid.NewGuid(), Guid.Empty, sender, text, at);

    private static UserSummaryDto Person(string name, DepartmentKind department) =>
        new(Guid.NewGuid(), name, new DepartmentDto(Guid.NewGuid(), department.ToString(), department));
}
