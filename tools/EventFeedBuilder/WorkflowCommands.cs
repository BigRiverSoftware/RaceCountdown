namespace EventFeedBuilder;

/// <summary>Formats GitHub Actions workflow commands written to the build log.</summary>
public static class WorkflowCommands
{
    /// <summary>
    /// A <c>::notice::</c> command. The text can contain scraped strings, so it is escaped the way workflow
    /// commands require ('%' first); a line break in it can then not start another command.
    /// </summary>
    public static string Notice(string text) =>
        "::notice::" + text.Replace("%", "%25").Replace("\r", "%0D").Replace("\n", "%0A");
}
