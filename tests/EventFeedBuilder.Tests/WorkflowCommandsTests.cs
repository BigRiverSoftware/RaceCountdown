namespace EventFeedBuilder.Tests;

public class WorkflowCommandsTests
{
    [Fact]
    public void Notice_keeps_plain_text_after_the_prefix()
    {
        Assert.Equal("::notice::Track 'a' (B, C): kept.", WorkflowCommands.Notice("Track 'a' (B, C): kept."));
    }

    [Fact]
    public void Notice_escapes_percent_and_line_breaks()
    {
        Assert.Equal("::notice::100%25 a%0D%0Ab%0Ac", WorkflowCommands.Notice("100% a\r\nb\nc"));
    }

    [Fact]
    public void Notice_cannot_start_a_second_command()
    {
        var line = WorkflowCommands.Notice("x\n::error::y");

        Assert.DoesNotContain('\n', line);
        Assert.Equal("::notice::x%0A::error::y", line);
    }
}
