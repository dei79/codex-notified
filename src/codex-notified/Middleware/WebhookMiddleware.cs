using System.Net.Http.Json;
using CodexNotified.Models;
using CodexNotified.Pipeline;

namespace CodexNotified.Middleware;

public sealed class WebhookMiddleware : INotifyMiddleware
{
    private readonly WebhookSettings _settings;
    private readonly Func<HttpClient> _httpClientFactory;

    public WebhookMiddleware(WebhookSettings settings, Func<HttpClient>? httpClientFactory = null)
    {
        _settings = settings;
        _httpClientFactory = httpClientFactory ?? (() => new HttpClient());
    }

    public void Invoke(NotifyPipelineContext context, NextMiddleware next)
    {
        DispatchWebhooks(context);
        next();
    }

    private void DispatchWebhooks(NotifyPipelineContext context)
    {
        string notificationType = context.Notification.Payload?.Type ?? "notify-event";
        NotificationSummary? summary = context.Summary;

        foreach (WebhookTarget target in _settings.Targets)
        {
            if (!target.Enabled)
            {
                context.Diagnostics.Add($"Webhook '{target.Name}' skipped because it is disabled.");
                continue;
            }

            if (target.NotificationTypes.Count > 0 &&
                !target.NotificationTypes.Contains(notificationType, StringComparer.OrdinalIgnoreCase))
            {
                context.Diagnostics.Add($"Webhook '{target.Name}' skipped because notification type '{notificationType}' is not enabled.");
                continue;
            }

            if (summary is null || string.IsNullOrWhiteSpace(summary.Headline) || string.IsNullOrWhiteSpace(summary.Summary))
            {
                context.Diagnostics.Add($"Webhook '{target.Name}' skipped because summary data is unavailable.");
                continue;
            }

            WebhookNotificationPayload payload = new(
                notificationType,
                summary.Headline!,
                summary.Summary!,
                context.Notification.Payload?.ThreadId,
                context.Notification.Payload?.TurnId,
                context.Notification.RuntimeContext.TimestampUtc,
                context.Notification.Payload?.Cwd,
                context.Notification.Payload?.Client,
                summary.Headline);

            try
            {
                Send(target, payload);
                context.Diagnostics.Add($"Webhook '{target.Name}' dispatched.");
                context.WebhookDispatchResults.Add(new WebhookDispatchResult(
                    target.Name,
                    target.Url,
                    true,
                    "dispatched"));
            }
            catch (Exception ex)
            {
                context.AddFailure(nameof(WebhookMiddleware), ex);
                context.Diagnostics.Add($"Webhook '{target.Name}' failed: {ex.Message}");
                context.WebhookDispatchResults.Add(new WebhookDispatchResult(
                    target.Name,
                    target.Url,
                    false,
                    ex.Message));
            }
        }
    }

    private void Send(WebhookTarget target, WebhookNotificationPayload payload)
    {
        using HttpClient client = _httpClientFactory();
        client.Timeout = TimeSpan.FromMilliseconds(target.TimeoutMs);

        using HttpRequestMessage request = new(HttpMethod.Post, target.Url)
        {
            Content = JsonContent.Create(payload)
        };

        foreach (KeyValuePair<string, string> header in target.Headers)
        {
            request.Headers.TryAddWithoutValidation(header.Key, header.Value);
        }

        using HttpResponseMessage response = client.SendAsync(request).GetAwaiter().GetResult();
        response.EnsureSuccessStatusCode();
    }
}
