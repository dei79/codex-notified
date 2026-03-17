using CodexNotified.Logging;
using CodexNotified.Pipeline;

namespace CodexNotified.Middleware;

public sealed class LoggingMiddleware : INotifyMiddleware
{
    private readonly ILogWriter _logWriter;

    public LoggingMiddleware(ILogWriter logWriter)
    {
        _logWriter = logWriter;
    }

    public void Invoke(NotifyPipelineContext context, NextMiddleware next)
    {
        try
        {
            next();
        }
        finally
        {
            string logEntry = LogEntryFormatter.Format(context);
            _logWriter.Write(context.Notification.RuntimeContext, logEntry);
        }
    }
}
