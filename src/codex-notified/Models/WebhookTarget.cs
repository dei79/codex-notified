namespace CodexNotified.Models;

public sealed record WebhookTarget(
    string Name,
    bool Enabled,
    Uri Url,
    IReadOnlyList<string> NotificationTypes,
    IReadOnlyDictionary<string, string> Headers,
    int TimeoutMs);
