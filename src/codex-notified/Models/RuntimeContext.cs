namespace CodexNotified.Models;

public sealed class RuntimeContext
{
    public DateTimeOffset TimestampUtc { get; init; }

    public string CommandLine { get; init; } = string.Empty;

    public string CurrentDirectory { get; init; } = string.Empty;

    public int ProcessId { get; init; }

    public int ArgumentCount { get; init; }
}
