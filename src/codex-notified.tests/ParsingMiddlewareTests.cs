using CodexNotified.Middleware;
using CodexNotified.Models;
using CodexNotified.Pipeline;

namespace CodexNotified.Tests;

public sealed class ParsingMiddlewareTests
{
    [Fact]
    public void Invoke_ParsesValidPayloadIntoStructuredNotification()
    {
        NotifyPipelineContext context = CreateContext("""
            {"type":"agent-turn-complete","thread-id":"thread-1","turn-id":"turn-1","cwd":"/tmp/project","client":"Codex Desktop","input-messages":["one","two"],"last-assistant-message":"done"}
            """);

        bool nextCalled = false;

        new ParsingMiddleware().Invoke(context, () => nextCalled = true);

        Assert.True(nextCalled);
        Assert.NotNull(context.Notification.Payload);
        Assert.Equal("agent-turn-complete", context.Notification.Payload!.Type);
        Assert.Equal("thread-1", context.Notification.Payload.ThreadId);
        Assert.Equal(["one", "two"], context.Notification.Payload.InputMessages);
        Assert.Equal("done", context.Notification.Payload.LastAssistantMessage);
    }

    [Fact]
    public void Invoke_ThrowsWhenRawInputIsMissing()
    {
        NotifyPipelineContext context = NotifyPipelineContext.Create([], []);

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => new ParsingMiddleware().Invoke(context, static () => { }));

        Assert.Equal("Codex notify hook did not provide JSON in args[0].", exception.Message);
    }

    private static NotifyPipelineContext CreateContext(string rawInput)
    {
        return NotifyPipelineContext.Create([rawInput], [new EnvironmentVariableEntry("HOME", "/Users/tester")]);
    }
}
