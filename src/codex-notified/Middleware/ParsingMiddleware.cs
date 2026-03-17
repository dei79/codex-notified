using System.Text.Json;
using CodexNotified.Models;
using CodexNotified.Pipeline;

namespace CodexNotified.Middleware;

public sealed class ParsingMiddleware : INotifyMiddleware
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public void Invoke(NotifyPipelineContext context, NextMiddleware next)
    {
        if (string.IsNullOrWhiteSpace(context.RawInput))
        {
            throw new InvalidOperationException("Codex notify hook did not provide JSON in args[0].");
        }

        CodexTurnPayload? payload = JsonSerializer.Deserialize<CodexTurnPayload>(context.RawInput, SerializerOptions);
        if (payload is null)
        {
            throw new InvalidOperationException("Codex notify payload could not be parsed.");
        }

        payload.InputMessages ??= [];
        context.Notification.Payload = payload;
        context.Diagnostics.Add("Notify payload parsed successfully.");

        next();
    }
}
