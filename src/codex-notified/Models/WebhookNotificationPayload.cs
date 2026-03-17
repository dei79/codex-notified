namespace CodexNotified.Models;

public sealed record WebhookNotificationPayload(
    string NotificationType,
    string Subject,
    string Summary,
    string? ThreadId,
    string? TurnId,
    DateTimeOffset TimestampUtc,
    string? Cwd,
    string? Client,
    string? Headline);
