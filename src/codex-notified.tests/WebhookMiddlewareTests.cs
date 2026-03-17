using System.Net;
using System.Net.Http;
using System.Text;
using CodexNotified.Config;
using CodexNotified.Middleware;
using CodexNotified.Models;
using CodexNotified.Pipeline;

namespace CodexNotified.Tests;

public sealed class WebhookMiddlewareTests
{
    [Fact]
    public void LoadWebhookSettings_ParsesTargetsAndHeaders()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), "codex-notified-tests", Guid.NewGuid().ToString("N"));
        string projectDirectory = Path.Combine(tempRoot, "project");
        Directory.CreateDirectory(Path.Combine(projectDirectory, ".codex"));

        try
        {
            File.WriteAllText(
                Path.Combine(projectDirectory, ".codex", "config.toml"),
                """
                [[codex_notified.webhooks]]
                name = "pushcut"
                enabled = true
                url = "https://example.com/hook"
                notification_types = ["agent-turn-complete"]
                timeout_ms = 1200

                [codex_notified.webhooks.headers]
                Authorization = "Bearer token"
                """);

            WebhookSettings settings = CodexConfigLoader.LoadWebhookSettingsFromPaths(
            [
                Path.Combine(projectDirectory, ".codex", "config.toml")
            ]);

            Assert.Single(settings.Targets);
            Assert.Equal("pushcut", settings.Targets[0].Name);
            Assert.Equal("Bearer token", settings.Targets[0].Headers["Authorization"]);
            Assert.Equal(1200, settings.Targets[0].TimeoutMs);
        }
        finally
        {
            if (Directory.Exists(tempRoot))
            {
                Directory.Delete(tempRoot, recursive: true);
            }
        }
    }

    [Fact]
    public void Invoke_SendsWebhookForMatchingNotificationType()
    {
        NotifyPipelineContext context = CreateContext("""
            {"type":"agent-turn-complete","thread-id":"thread-1","turn-id":"turn-1","cwd":"/tmp/project","client":"Codex Desktop","input-messages":["one"],"last-assistant-message":"Implemented the summary middleware."}
            """);

        RecordingHandler handler = new();
        WebhookSettings settings = new(
        [
            new WebhookTarget(
                "pushcut",
                true,
                new Uri("https://example.com/hook"),
                ["agent-turn-complete"],
                new Dictionary<string, string> { ["Authorization"] = "Bearer token" },
                1500)
        ]);

        PipelineRunner.Run(context,
        [
            new ParsingMiddleware(),
            new SummaryMiddleware(),
            new WebhookMiddleware(settings, () => new HttpClient(handler)),
            new LoggingMiddleware(new TestLogWriter())
        ]);

        Assert.NotNull(handler.LastRequest);
        Assert.Equal(HttpMethod.Post, handler.LastRequest!.Method);
        Assert.Equal("Bearer token", handler.LastRequest.Headers.Authorization?.ToString());
        Assert.Contains("agent-turn-complete", handler.LastBody);
        Assert.Contains("Implemented the summary middleware.", handler.LastBody);
    }

    [Fact]
    public void Invoke_SkipsWebhookWhenNotificationTypeDoesNotMatch()
    {
        NotifyPipelineContext context = CreateContext("""
            {"type":"agent-turn-complete","thread-id":"thread-1","turn-id":"turn-1","cwd":"/tmp/project","client":"Codex Desktop","input-messages":["one"],"last-assistant-message":"Implemented the summary middleware."}
            """);

        RecordingHandler handler = new();
        WebhookSettings settings = new(
        [
            new WebhookTarget(
                "pushcut",
                true,
                new Uri("https://example.com/hook"),
                ["other-event"],
                new Dictionary<string, string>(),
                1500)
        ]);

        PipelineRunner.Run(context,
        [
            new ParsingMiddleware(),
            new SummaryMiddleware(),
            new WebhookMiddleware(settings, () => new HttpClient(handler))
        ]);

        Assert.Null(handler.LastRequest);
    }

    [Fact]
    public void Invoke_RecordsFailureWithoutThrowing()
    {
        NotifyPipelineContext context = CreateContext("""
            {"type":"agent-turn-complete","thread-id":"thread-1","turn-id":"turn-1","cwd":"/tmp/project","client":"Codex Desktop","input-messages":["one"],"last-assistant-message":"Implemented the summary middleware."}
            """);

        WebhookSettings settings = new(
        [
            new WebhookTarget(
                "broken",
                true,
                new Uri("https://example.com/hook"),
                ["agent-turn-complete"],
                new Dictionary<string, string>(),
                1500)
        ]);

        PipelineRunner.Run(context,
        [
            new ParsingMiddleware(),
            new SummaryMiddleware(),
            new WebhookMiddleware(settings, () => throw new InvalidOperationException("network failed")),
            new LoggingMiddleware(new TestLogWriter())
        ]);

        Assert.Contains(context.Failures, failure => failure.MiddlewareName == "WebhookMiddleware");
    }

    private static NotifyPipelineContext CreateContext(string rawInput)
    {
        return NotifyPipelineContext.Create([rawInput], [new EnvironmentVariableEntry("HOME", "/Users/tester")]);
    }

    private sealed class RecordingHandler : HttpMessageHandler
    {
        public HttpRequestMessage? LastRequest { get; private set; }

        public string LastBody { get; private set; } = string.Empty;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastRequest = request;
            LastBody = request.Content is null
                ? string.Empty
                : await request.Content.ReadAsStringAsync(cancellationToken);

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(string.Empty, Encoding.UTF8, "application/json")
            };
        }
    }

    private sealed class TestLogWriter : Logging.ILogWriter
    {
        public void Write(RuntimeContext runtimeContext, string content)
        {
        }
    }
}
