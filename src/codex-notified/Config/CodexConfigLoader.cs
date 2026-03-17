using System.Text.Json;
using CodexNotified.Models;

namespace CodexNotified.Config;

public static class CodexConfigLoader
{
    public static WebhookSettings LoadWebhookSettings(string? currentDirectory = null)
    {
        return LoadWebhookSettingsFromPaths(GetCandidatePaths(currentDirectory));
    }

    public static WebhookSettings LoadWebhookSettingsFromPaths(IEnumerable<string> paths)
    {
        List<WebhookTarget> targets = [];

        foreach (string path in paths)
        {
            if (!File.Exists(path))
            {
                continue;
            }

            try
            {
                ParseWebhookTargets(File.ReadAllLines(path), targets);
            }
            catch
            {
                // Ignore malformed config files and continue.
            }
        }

        return new WebhookSettings(targets);
    }

    public static IReadOnlyList<string> GetCandidatePaths(string? currentDirectory = null)
    {
        string? userConfig = null;

        try
        {
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrWhiteSpace(home))
            {
                userConfig = Path.Combine(home, ".codex", "config.toml");
            }
        }
        catch
        {
            // Ignore user config resolution failure.
        }

        string? projectConfig = null;
        string baseDirectory = string.IsNullOrWhiteSpace(currentDirectory) ? Environment.CurrentDirectory : currentDirectory;
        if (!string.IsNullOrWhiteSpace(baseDirectory))
        {
            projectConfig = Path.Combine(baseDirectory, ".codex", "config.toml");
        }

        return new[] { userConfig, projectConfig }
            .Where(static path => !string.IsNullOrWhiteSpace(path))
            .Cast<string>()
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static void ParseWebhookTargets(IEnumerable<string> lines, List<WebhookTarget> targets)
    {
        Dictionary<string, string?>? currentValues = null;
        Dictionary<string, string?>? currentHeaders = null;
        bool inHeaders = false;

        foreach (string rawLine in lines)
        {
            string line = rawLine.Trim();
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith('#'))
            {
                continue;
            }

            if (line.Equals("[[codex_notified.webhooks]]", StringComparison.Ordinal))
            {
                CommitCurrentTarget(currentValues, currentHeaders, targets);
                currentValues = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
                currentHeaders = new Dictionary<string, string?>(StringComparer.Ordinal);
                inHeaders = false;
                continue;
            }

            if (line.Equals("[codex_notified.webhooks.headers]", StringComparison.Ordinal))
            {
                if (currentValues is not null)
                {
                    inHeaders = true;
                }

                continue;
            }

            if (currentValues is null)
            {
                continue;
            }

            int separatorIndex = line.IndexOf('=');
            if (separatorIndex <= 0)
            {
                continue;
            }

            string key = line[..separatorIndex].Trim();
            string value = line[(separatorIndex + 1)..].Trim();

            if (inHeaders)
            {
                currentHeaders![key] = Unquote(value);
            }
            else
            {
                currentValues[key] = value;
            }
        }

        CommitCurrentTarget(currentValues, currentHeaders, targets);
    }

    private static void CommitCurrentTarget(
        Dictionary<string, string?>? values,
        Dictionary<string, string?>? headers,
        List<WebhookTarget> targets)
    {
        if (values is null)
        {
            return;
        }

        string? url = values.TryGetValue("url", out string? rawUrl) ? Unquote(rawUrl) : null;
        if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url, UriKind.Absolute, out Uri? uri))
        {
            return;
        }

        bool enabled = !values.TryGetValue("enabled", out string? rawEnabled) || ParseBoolean(rawEnabled, defaultValue: true);
        string name = values.TryGetValue("name", out string? rawName) ? Unquote(rawName) ?? "webhook" : "webhook";
        int timeoutMs = values.TryGetValue("timeout_ms", out string? rawTimeout) && int.TryParse(Unquote(rawTimeout), out int parsedTimeout)
            ? parsedTimeout
            : 1500;

        IReadOnlyList<string> notificationTypes = values.TryGetValue("notification_types", out string? rawTypes)
            ? ParseStringArray(rawTypes)
            : values.TryGetValue("events", out string? rawEvents)
                ? ParseStringArray(rawEvents)
                : Array.Empty<string>();

        Dictionary<string, string> parsedHeaders = headers?
            .Where(static pair => !string.IsNullOrWhiteSpace(pair.Key) && pair.Value is not null)
            .ToDictionary(static pair => pair.Key, static pair => pair.Value!, StringComparer.Ordinal)
            ?? new Dictionary<string, string>(StringComparer.Ordinal);

        targets.Add(new WebhookTarget(
            name,
            enabled,
            uri,
            notificationTypes,
            parsedHeaders,
            timeoutMs));
    }

    private static bool ParseBoolean(string? rawValue, bool defaultValue)
    {
        string? value = Unquote(rawValue);
        return bool.TryParse(value, out bool parsed) ? parsed : defaultValue;
    }

    private static IReadOnlyList<string> ParseStringArray(string? rawValue)
    {
        string? value = rawValue?.Trim();
        if (string.IsNullOrWhiteSpace(value))
        {
            return Array.Empty<string>();
        }

        try
        {
            using JsonDocument document = JsonDocument.Parse(value);
            if (document.RootElement.ValueKind != JsonValueKind.Array)
            {
                return Array.Empty<string>();
            }

            return document.RootElement
                .EnumerateArray()
                .Where(static element => element.ValueKind == JsonValueKind.String)
                .Select(static element => element.GetString())
                .Where(static item => !string.IsNullOrWhiteSpace(item))
                .Cast<string>()
                .ToArray();
        }
        catch
        {
            return Array.Empty<string>();
        }
    }

    private static string? Unquote(string? rawValue)
    {
        if (rawValue is null)
        {
            return null;
        }

        string value = rawValue.Trim();
        if (value.Length >= 2 && value.StartsWith('"') && value.EndsWith('"'))
        {
            return JsonSerializer.Deserialize<string>(value);
        }

        return value;
    }
}
