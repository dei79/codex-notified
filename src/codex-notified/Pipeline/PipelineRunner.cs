namespace CodexNotified.Pipeline;

public static class PipelineRunner
{
    public static void Run(
        NotifyPipelineContext context,
        IReadOnlyList<INotifyMiddleware> middlewares)
    {
        void InvokeAt(int index)
        {
            if (index >= middlewares.Count)
            {
                return;
            }

            INotifyMiddleware middleware = middlewares[index];

            try
            {
                middleware.Invoke(context, () => InvokeAt(index + 1));
            }
            catch (Exception ex)
            {
                context.AddFailure(middleware.GetType().Name, ex);
                InvokeAt(index + 1);
            }
        }

        InvokeAt(0);
    }
}
