namespace CodexNotified.Models;

public sealed class CodexNotifyEnvelope
{
    public CodexTurnPayload? Payload { get; set; }

    public RuntimeContext RuntimeContext { get; init; } = new();

    public List<EnvironmentVariableEntry> EnvironmentVariables { get; init; } = [];

    public List<MiddlewareFailure> MiddlewareFailures { get; init; } = [];
}
