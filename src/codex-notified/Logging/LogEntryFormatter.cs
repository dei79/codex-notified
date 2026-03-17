using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using CodexNotified.Models;
using CodexNotified.Pipeline;

namespace CodexNotified.Logging;

public static class LogEntryFormatter
{
    private const string Separator = "================================================================";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = true
    };

    public static string Format(NotifyPipelineContext context)
    {
        LogMetadata metadata = CreateMetadata(context.Notification, context.Summary);
        StringBuilder builder = new(capacity: 1024);

        builder.AppendLine(Separator);
        builder.AppendLine(JsonSerializer.Serialize(metadata, JsonOptions));
        builder.AppendLine("WebhookDispatchResults:");

        if (context.WebhookDispatchResults.Count == 0)
        {
            builder.AppendLine("(none)");
        }
        else
        {
            foreach (WebhookDispatchResult result in context.WebhookDispatchResults)
            {
                builder.AppendLine($"- {result.TargetName} [{(result.Succeeded ? "ok" : "failed")}]: {Truncate(result.Message ?? result.Url.ToString(), 200)}");
            }
        }

        builder.AppendLine("MiddlewareFailures:");

        if (context.Failures.Count == 0)
        {
            builder.AppendLine("(none)");
        }
        else
        {
            foreach (MiddlewareFailure failure in context.Failures)
            {
                builder.AppendLine($"- {failure.TimestampUtc:O} {failure.MiddlewareName} {failure.ExceptionType}: {Truncate(failure.Message, 200)}");
            }
        }

        builder.AppendLine(Separator);
        builder.AppendLine();
        return builder.ToString();
    }

    private static LogMetadata CreateMetadata(CodexNotifyEnvelope notification, NotificationSummary? summary)
    {
        CodexTurnPayload? payload = notification.Payload;
        RuntimeContext runtimeContext = notification.RuntimeContext;

        return new LogMetadata
        {
            Type = payload?.Type,
            ThreadId = payload?.ThreadId,
            TurnId = payload?.TurnId,
            Cwd = payload?.Cwd,
            Client = payload?.Client,
            InputMessageCount = payload?.InputMessages.Length ?? 0,
            AssistantMessageLength = payload?.LastAssistantMessage?.Length ?? 0,
            Headline = summary?.Headline,
            Summary = summary?.Summary,
            SummarySource = summary?.Source,
            TimestampUtc = runtimeContext.TimestampUtc,
            ProcessId = runtimeContext.ProcessId
        };
    }

    private static string Truncate(string value, int maxLength)
    {
        if (string.IsNullOrEmpty(value) || value.Length <= maxLength)
        {
            return value;
        }

        return value[..maxLength] + "...";
    }

    private sealed class LogMetadata
    {
        [JsonPropertyName("type")]
        public string? Type { get; init; }

        [JsonPropertyName("threadId")]
        public string? ThreadId { get; init; }

        [JsonPropertyName("turnId")]
        public string? TurnId { get; init; }

        [JsonPropertyName("cwd")]
        public string? Cwd { get; init; }

        [JsonPropertyName("client")]
        public string? Client { get; init; }

        [JsonPropertyName("inputMessageCount")]
        public int InputMessageCount { get; init; }

        [JsonPropertyName("assistantMessageLength")]
        public int AssistantMessageLength { get; init; }

        [JsonPropertyName("headline")]
        public string? Headline { get; init; }

        [JsonPropertyName("summary")]
        public string? Summary { get; init; }

        [JsonPropertyName("summarySource")]
        public string? SummarySource { get; init; }

        [JsonPropertyName("timestampUtc")]
        public DateTimeOffset TimestampUtc { get; init; }

        [JsonPropertyName("processId")]
        public int ProcessId { get; init; }
    }
}
