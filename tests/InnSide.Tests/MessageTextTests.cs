using InnSide.Contracts.Messaging;
using InnSide.Contracts.Properties;
using InnSide.UI.Services;

namespace InnSide.Tests;

public sealed class MessageTextTests
{
    [Fact]
    public void The_typing_line_names_up_to_two_people()
    {
        Assert.Equal("", MessageText.Typing([]));
        Assert.Equal("Maria is typing…", MessageText.Typing(["Maria"]));
        Assert.Equal("Maria and Alex are typing…", MessageText.Typing(["Maria", "Alex"]));
        Assert.Equal("Several people are typing…", MessageText.Typing(["Maria", "Alex", "Dave"]));
    }

    [Fact]
    public void A_deleted_messages_preview_says_so_instead_of_naming_its_sender()
    {
        var alex = new UserSummaryDto(Guid.NewGuid(), "Alex", new DepartmentDto(Guid.NewGuid(), "Front desk", DepartmentKind.FrontDesk));
        var message = new MessageDto(Guid.NewGuid(), Guid.NewGuid(), alex, "305 is next.", DateTimeOffset.UtcNow);
        var channel = new ConversationSummaryDto(
            message.ConversationId, ConversationKind.AllStaff, null, null, message, UnreadCount: 0, LastReadAt: null);

        Assert.Equal("Alex: 305 is next.", MessageText.Preview(channel, viewerId: Guid.NewGuid()));

        var deleted = channel with { LastMessage = message with { Text = "", IsDeleted = true } };
        Assert.Equal("Message deleted", MessageText.Preview(deleted, viewerId: Guid.NewGuid()));
        Assert.Equal("Message deleted", MessageText.Preview(deleted, viewerId: alex.Id));
    }
}
