using CodexNotified.Middleware;
using CodexNotified.Models;
using CodexNotified.Pipeline;

namespace CodexNotified.Tests;

public sealed class PipelineRunnerTests
{
    [Fact]
    public void Run_MakesParsedNotificationAvailableToDownstreamMiddleware()
    {
        NotifyPipelineContext context = NotifyPipelineContext.Create(
            [
                """
                {"type":"agent-turn-complete","thread-id":"thread-2","turn-id":"turn-2","cwd":"/workspace","client":"Codex Desktop","input-messages":["hello"],"last-assistant-message":"done"}
                """
            ],
            [new EnvironmentVariableEntry("HOME", "/Users/tester")]);

        CapturingMiddleware capture = new();

        PipelineRunner.Run(context, [new ParsingMiddleware(), new SummaryMiddleware(), capture]);

        Assert.Equal("agent-turn-complete", capture.SeenType);
        Assert.Equal(1, capture.SeenInputMessageCount);
        Assert.Equal("done", capture.SeenHeadline);
    }

    [Fact]
    public void Run_RecordsFailureAndContinuesWhenParsingFails()
    {
        NotifyPipelineContext context = NotifyPipelineContext.Create(["not-json"], []);
        CapturingMiddleware capture = new();

        PipelineRunner.Run(context, [new ParsingMiddleware(), new SummaryMiddleware(), capture]);

        Assert.Single(context.Failures);
        Assert.Equal("ParsingMiddleware", context.Failures[0].MiddlewareName);
        Assert.Null(capture.SeenType);
        Assert.Equal("notify-event", capture.SeenHeadline);
        Assert.NotNull(context.Notification);
    }

    private sealed class CapturingMiddleware : INotifyMiddleware
    {
        public string? SeenType { get; private set; }

        public int SeenInputMessageCount { get; private set; }

        public string? SeenHeadline { get; private set; }

        public void Invoke(NotifyPipelineContext context, NextMiddleware next)
        {
            SeenType = context.Notification.Payload?.Type;
            SeenInputMessageCount = context.Notification.Payload?.InputMessages.Length ?? 0;
            SeenHeadline = context.Summary?.Headline;
            next();
        }
    }
}
