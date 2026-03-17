namespace CodexNotified.Models;

public sealed record WebhookSettings(IReadOnlyList<WebhookTarget> Targets);
