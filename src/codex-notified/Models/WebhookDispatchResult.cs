namespace CodexNotified.Models;

public sealed record WebhookDispatchResult(
    string TargetName,
    Uri Url,
    bool Succeeded,
    string? Message);
