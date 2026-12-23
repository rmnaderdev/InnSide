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
}
