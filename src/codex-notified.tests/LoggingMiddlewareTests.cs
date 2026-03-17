using CodexNotified.Logging;
using CodexNotified.Middleware;
using CodexNotified.Models;
using CodexNotified.Pipeline;
using System.Text.Json;

namespace CodexNotified.Tests;

public sealed class LoggingMiddlewareTests
{
    [Fact]
    public void Invoke_WritesMetadataOnlyLogEntry()
    {
        string assistantMessage = "Implemented the summary middleware.\n\nWhat changed:\n- Added deterministic headline extraction.\n- Added compact summary logging.\nVerification:\n- dotnet test passed.";
        string rawInput = JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["type"] = "agent-turn-complete",
            ["thread-id"] = "thread-9",
            ["turn-id"] = "turn-9",
            ["cwd"] = "/workspace",
            ["client"] = "Codex Desktop",
            ["input-messages"] = new[] { "alpha", "beta" },
            ["last-assistant-message"] = assistantMessage
        });

        NotifyPipelineContext context = NotifyPipelineContext.Create([rawInput], []);
        TestLogWriter writer = new();

        PipelineRunner.Run(context, [new ParsingMiddleware(), new SummaryMiddleware(), new LoggingMiddleware(writer)]);

        Assert.NotNull(writer.LastContent);
        Assert.Contains(@"""type"": ""agent-turn-complete""", writer.LastContent);
        Assert.Contains(@"""inputMessageCount"": 2", writer.LastContent);
        Assert.Contains($@"""assistantMessageLength"": {assistantMessage.Length}", writer.LastContent);
        Assert.Contains(@"""headline"": ", writer.LastContent);
        Assert.Contains(@"""summary"": ", writer.LastContent);
        Assert.Contains(@"""summarySource"": ""assistant-message""", writer.LastContent);
        Assert.DoesNotContain("RawJsonPayload", writer.LastContent);
        Assert.DoesNotContain("alpha", writer.LastContent);
        Assert.DoesNotContain(@"""last-assistant-message""", writer.LastContent);
        Assert.DoesNotContain("- Added deterministic headline extraction.", writer.LastContent);
        Assert.DoesNotContain("dotnet test passed.", writer.LastContent);
    }

    [Fact]
    public void FileLogWriter_FallsBackToSecondDirectory()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), "codex-notified-tests", Guid.NewGuid().ToString("N"));
        string invalidDirectory = Path.Combine(tempRoot, "occupied");
        string fallbackDirectory = Path.Combine(tempRoot, "fallback");
        string occupiedFile = invalidDirectory;

        Directory.CreateDirectory(tempRoot);
        File.WriteAllText(occupiedFile, "occupied");

        try
        {
            FileLogWriter writer = new([invalidDirectory, fallbackDirectory]);
            RuntimeContext runtimeContext = new()
            {
                TimestampUtc = new DateTimeOffset(2026, 03, 17, 22, 00, 00, TimeSpan.Zero),
                ProcessId = 123
            };

            writer.Write(runtimeContext, "test-entry");

            string logPath = Path.Combine(fallbackDirectory, "log-2026-03-17.log");
            Assert.True(File.Exists(logPath));
            Assert.Equal("test-entry", File.ReadAllText(logPath));
        }
        finally
        {
            if (Directory.Exists(tempRoot))
            {
                Directory.Delete(tempRoot, recursive: true);
            }
        }
    }

    private sealed class TestLogWriter : ILogWriter
    {
        public string? LastContent { get; private set; }

        public void Write(RuntimeContext runtimeContext, string content)
        {
            LastContent = content;
        }
    }
}
