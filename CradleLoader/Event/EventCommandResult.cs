namespace CradleLoader.Events
{
    /// <summary>Return value of an event command handler; decides how the script continues.</summary>
    public enum EventCommandResult
    {
        /// <summary>The command was handled; the script moves to the next line.</summary>
        Done,

        /// <summary>The command is not recognized and goes back to vanilla (if vanilla does not recognize it either, it is reported as an unknown command).</summary>
        NotHandled,

        /// <summary>The script stays on this line and the handler is called again repeatedly (about once per frame; the first retry may be in the same frame as the first run) until it returns something other than Wait; to wait for a time, track the time or frame count yourself. While waiting, results only end the wait: Error is still logged, NotHandled no longer goes back to vanilla.</summary>
        Wait,

        /// <summary>Handling failed: logs an error with the command name and arguments, and the script moves to the next line.</summary>
        Error,
    }
}
