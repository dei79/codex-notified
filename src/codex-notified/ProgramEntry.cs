using System.Collections;
using CodexNotified.Config;
using CodexNotified.Logging;
using CodexNotified.Middleware;
using CodexNotified.Models;
using CodexNotified.Pipeline;

namespace CodexNotified;

public static class ProgramEntry
{
    public static int Run(string[] args)
    {
        try
        {
            NotifyPipelineContext context = NotifyPipelineContext.Create(args, GetEnvironmentVariables());
            WebhookSettings webhookSettings = CodexConfigLoader.LoadWebhookSettings(context.Notification.RuntimeContext.CurrentDirectory);

            INotifyMiddleware[] middlewares =
            [
                new ParsingMiddleware(),
                new SummaryMiddleware(),
                new WebhookMiddleware(webhookSettings),
                new LoggingMiddleware(new FileLogWriter())
            ];

            PipelineRunner.Run(context, middlewares);
            return 0;
        }
        catch
        {
            return 0;
        }
    }

    private static IReadOnlyList<EnvironmentVariableEntry> GetEnvironmentVariables()
    {
        try
        {
            List<EnvironmentVariableEntry> entries = [];
            IDictionary variables = Environment.GetEnvironmentVariables();

            foreach (DictionaryEntry entry in variables)
            {
                entries.Add(new EnvironmentVariableEntry(
                    entry.Key?.ToString() ?? string.Empty,
                    entry.Value?.ToString()));
            }

            entries.Sort(static (left, right) => StringComparer.OrdinalIgnoreCase.Compare(left.Key, right.Key));
            return entries;
        }
        catch (Exception ex)
        {
            return
            [
                new EnvironmentVariableEntry("__environment-read-failed__", ex.ToString())
            ];
        }
    }
}
