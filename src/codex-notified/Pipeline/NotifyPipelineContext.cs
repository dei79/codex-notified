using CodexNotified.Models;

namespace CodexNotified.Pipeline;

public sealed class NotifyPipelineContext
{
    private NotifyPipelineContext(
        IReadOnlyList<string> args,
        string? rawInput,
        CodexNotifyEnvelope notification)
    {
        Args = args;
        RawInput = rawInput;
        Notification = notification;
    }

    public IReadOnlyList<string> Args { get; }

    public string? RawInput { get; }

    public CodexNotifyEnvelope Notification { get; }

    public NotificationSummary? Summary { get; set; }

    public IList<WebhookDispatchResult> WebhookDispatchResults { get; } = new List<WebhookDispatchResult>();

    public IList<string> Diagnostics { get; } = new List<string>();

    public IList<MiddlewareFailure> Failures => Notification.MiddlewareFailures;

    public IDictionary<string, object?> Items { get; } = new Dictionary<string, object?>(StringComparer.Ordinal);

    public static NotifyPipelineContext Create(
        string[] args,
        IReadOnlyList<EnvironmentVariableEntry> environmentVariables)
    {
        RuntimeContext runtimeContext = new()
        {
            TimestampUtc = DateTimeOffset.UtcNow,
            CommandLine = Environment.CommandLine,
            CurrentDirectory = Environment.CurrentDirectory,
            ProcessId = Environment.ProcessId,
            ArgumentCount = args.Length
        };

        CodexNotifyEnvelope notification = new()
        {
            RuntimeContext = runtimeContext,
            EnvironmentVariables = environmentVariables.ToList(),
            MiddlewareFailures = []
        };

        return new NotifyPipelineContext(args, args.Length > 0 ? args[0] : null, notification);
    }

    public void AddFailure(string middlewareName, Exception exception)
    {
        Failures.Add(new MiddlewareFailure(
            middlewareName,
            exception.GetType().Name,
            exception.Message,
            DateTimeOffset.UtcNow));
    }
}
