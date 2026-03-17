namespace CodexNotified.Models;

public sealed record MiddlewareFailure(
    string MiddlewareName,
    string ExceptionType,
    string Message,
    DateTimeOffset TimestampUtc);
