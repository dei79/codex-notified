using CodexNotified.Middleware;
using CodexNotified.Models;
using CodexNotified.Pipeline;

namespace CodexNotified.Tests;

public sealed class SummaryMiddlewareTests
{
    [Fact]
    public void Invoke_BuildsSummaryFromSingleLineAssistantMessage()
    {
        NotifyPipelineContext context = CreateContext("""
            {"type":"agent-turn-complete","thread-id":"thread-1","turn-id":"turn-1","cwd":"/tmp/project","client":"Codex Desktop","input-messages":["one"],"last-assistant-message":"Committed the changes successfully."}
            """);

        PipelineRunner.Run(context, [new ParsingMiddleware(), new SummaryMiddleware()]);

        Assert.NotNull(context.Summary);
        Assert.Equal("Committed the changes successfully.", context.Summary!.Headline);
        Assert.Equal("Committed the changes successfully.", context.Summary.Summary);
        Assert.Equal("assistant-message", context.Summary.Source);
    }

    [Fact]
    public void Invoke_PrefersMeaningfulParagraphOverVerificationSection()
    {
        NotifyPipelineContext context = CreateContext("""
            {"type":"agent-turn-complete","thread-id":"thread-1","turn-id":"turn-1","cwd":"/tmp/project","client":"Codex Desktop","input-messages":["one"],"last-assistant-message":"Implemented the structural rename.\n\nVerification:\n- dotnet test passed"}
            """);

        PipelineRunner.Run(context, [new ParsingMiddleware(), new SummaryMiddleware()]);

        Assert.Equal("Implemented the structural rename.", context.Summary!.Headline);
        Assert.Equal("Implemented the structural rename.", context.Summary.Summary);
    }

    [Fact]
    public void Invoke_UsesBulletSummaryWhenMessageIsBulletHeavy()
    {
        NotifyPipelineContext context = CreateContext("""
            {"type":"agent-turn-complete","thread-id":"thread-1","turn-id":"turn-1","cwd":"/tmp/project","client":"Codex Desktop","input-messages":["one"],"last-assistant-message":"What changed:\n- Moved persistence adapters into Repositories.\n- Renamed *Store types to *Repository.\n- dotnet test passed."}
            """);

        PipelineRunner.Run(context, [new ParsingMiddleware(), new SummaryMiddleware()]);

        Assert.Equal("What changed", context.Summary!.Headline);
        Assert.Contains("Moved persistence adapters into Repositories.", context.Summary.Summary);
        Assert.Contains("Renamed *Store types to *Repository.", context.Summary.Summary);
    }

    [Fact]
    public void Invoke_StripsMarkdownAndTruncatesLongContent()
    {
        string longMessage = "## `Implemented` the summary middleware and updated the logging output so the notifier stays concise while exposing more context. " +
                             new string('X', 400);

        NotifyPipelineContext context = CreateContext($$"""
            {"type":"agent-turn-complete","thread-id":"thread-1","turn-id":"turn-1","cwd":"/tmp/project","client":"Codex Desktop","input-messages":["one"],"last-assistant-message":"{{longMessage}}"}
            """);

        PipelineRunner.Run(context, [new ParsingMiddleware(), new SummaryMiddleware()]);

        Assert.NotNull(context.Summary);
        Assert.DoesNotContain("`", context.Summary!.Headline);
        Assert.True(context.Summary.WasTruncated);
        Assert.True(context.Summary.Headline!.Length <= 80);
        Assert.True(context.Summary.Summary!.Length <= 220);
    }

    [Fact]
    public void Invoke_FallsBackToMetadataWhenAssistantMessageIsMissing()
    {
        NotifyPipelineContext context = CreateContext("""
            {"type":"agent-turn-complete","thread-id":"thread-1","turn-id":"turn-1","cwd":"/Users/tester/work/project-x","client":"Codex Desktop","input-messages":["one"],"last-assistant-message":null}
            """);

        PipelineRunner.Run(context, [new ParsingMiddleware(), new SummaryMiddleware()]);

        Assert.NotNull(context.Summary);
        Assert.Equal("agent-turn-complete", context.Summary!.Headline);
        Assert.Contains("project-x", context.Summary.Summary);
        Assert.Equal("metadata-fallback", context.Summary.Source);
        Assert.Equal("last-assistant-message-missing", context.Summary.FallbackReason);
    }

    private static NotifyPipelineContext CreateContext(string rawInput)
    {
        return NotifyPipelineContext.Create([rawInput], [new EnvironmentVariableEntry("HOME", "/Users/tester")]);
    }
}
