namespace CodexNotified.Pipeline;

public interface INotifyMiddleware
{
    void Invoke(NotifyPipelineContext context, NextMiddleware next);
}
