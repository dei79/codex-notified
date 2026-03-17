namespace CodexNotified.Models;

public sealed class NotificationSummary
{
    public string? Headline { get; init; }

    public string? Summary { get; init; }

    public string Source { get; init; } = "unknown";

    public bool UsedAssistantMessage { get; init; }

    public bool WasTruncated { get; init; }

    public string? FallbackReason { get; init; }
}
