using CodexNotified.Models;

namespace CodexNotified.Logging;

public interface ILogWriter
{
    void Write(RuntimeContext runtimeContext, string content);
}
