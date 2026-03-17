using System.Text;
using System.Text.RegularExpressions;
using CodexNotified.Models;
using CodexNotified.Pipeline;

namespace CodexNotified.Middleware;

public sealed partial class SummaryMiddleware : INotifyMiddleware
{
    private const int HeadlineMaxLength = 80;
    private const int SummaryMaxLength = 220;

    public void Invoke(NotifyPipelineContext context, NextMiddleware next)
    {
        context.Summary = BuildSummary(context.Notification);
        context.Diagnostics.Add($"Notification summary generated from {context.Summary.Source}.");
        next();
    }

    private static NotificationSummary BuildSummary(CodexNotifyEnvelope notification)
    {
        CodexTurnPayload? payload = notification.Payload;
        string? assistantMessage = payload?.LastAssistantMessage;

        if (!string.IsNullOrWhiteSpace(assistantMessage))
        {
            return BuildFromAssistantMessage(assistantMessage);
        }

        return BuildFallbackSummary(payload);
    }

    private static NotificationSummary BuildFromAssistantMessage(string assistantMessage)
    {
        string normalized = NormalizeWhitespace(assistantMessage);
        string[] paragraphs = SplitParagraphs(assistantMessage);
        string[] bullets = ExtractMeaningfulBullets(assistantMessage);

        string headlineCandidate = ExtractHeadline(assistantMessage);
        string summaryCandidate = ExtractSummary(paragraphs, bullets);

        bool headlineTruncated;
        bool summaryTruncated;
        string headline = Truncate(headlineCandidate, HeadlineMaxLength, out headlineTruncated);
        string summary = Truncate(summaryCandidate, SummaryMaxLength, out summaryTruncated);

        return new NotificationSummary
        {
            Headline = string.IsNullOrWhiteSpace(headline) ? "Update completed" : headline,
            Summary = string.IsNullOrWhiteSpace(summary) ? normalized : summary,
            Source = "assistant-message",
            UsedAssistantMessage = true,
            WasTruncated = headlineTruncated || summaryTruncated
        };
    }

    private static NotificationSummary BuildFallbackSummary(CodexTurnPayload? payload)
    {
        string headline = payload?.Type ?? "notify-event";
        string projectName = GetProjectName(payload?.Cwd);
        string client = string.IsNullOrWhiteSpace(payload?.Client) ? "unknown client" : payload!.Client!;
        int inputMessageCount = payload?.InputMessages.Length ?? 0;

        return new NotificationSummary
        {
            Headline = headline,
            Summary = $"Processed notify event for {projectName} in {client} with {inputMessageCount} input message(s).",
            Source = "metadata-fallback",
            UsedAssistantMessage = false,
            WasTruncated = false,
            FallbackReason = "last-assistant-message-missing"
        };
    }

    private static string ExtractHeadline(string assistantMessage)
    {
        foreach (string line in assistantMessage.Split('\n'))
        {
            string cleaned = CleanLine(line);
            if (!string.IsNullOrWhiteSpace(cleaned))
            {
                return FirstSentence(cleaned);
            }
        }

        return "Update completed";
    }

    private static string ExtractSummary(string[] paragraphs, string[] bullets)
    {
        string sectionParagraph = FindPreferredParagraph(paragraphs);
        if (!string.IsNullOrWhiteSpace(sectionParagraph))
        {
            return sectionParagraph;
        }

        if (bullets.Length > 0)
        {
            return string.Join(" ", bullets.Take(2));
        }

        return paragraphs.FirstOrDefault(static paragraph => !string.IsNullOrWhiteSpace(paragraph)) ?? "Processed notify event.";
    }

    private static string FindPreferredParagraph(IEnumerable<string> paragraphs)
    {
        foreach (string paragraph in paragraphs)
        {
            string cleaned = CleanLine(paragraph);
            if (string.IsNullOrWhiteSpace(cleaned))
            {
                continue;
            }

            if (IsLowValueSection(cleaned))
            {
                continue;
            }

            return cleaned;
        }

        return string.Empty;
    }

    private static string[] SplitParagraphs(string assistantMessage)
    {
        return assistantMessage
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Split("\n\n", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(CleanLine)
            .Where(static paragraph => !string.IsNullOrWhiteSpace(paragraph))
            .ToArray();
    }

    private static string[] ExtractMeaningfulBullets(string assistantMessage)
    {
        List<string> bullets = [];

        foreach (string line in assistantMessage.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n'))
        {
            string trimmed = line.Trim();
            if (!trimmed.StartsWith("- ", StringComparison.Ordinal) &&
                !trimmed.StartsWith("* ", StringComparison.Ordinal))
            {
                continue;
            }

            string cleaned = CleanLine(trimmed);
            if (string.IsNullOrWhiteSpace(cleaned) || IsLowValueSection(cleaned))
            {
                continue;
            }

            bullets.Add(cleaned);
        }

        return bullets.ToArray();
    }

    private static string CleanLine(string value)
    {
        string cleaned = value.Trim();
        cleaned = MarkdownPrefixRegex().Replace(cleaned, string.Empty);
        cleaned = cleaned.Replace("`", string.Empty, StringComparison.Ordinal);
        cleaned = NormalizeWhitespace(cleaned);
        return cleaned.Trim(' ', '-', '*', ':');
    }

    private static string NormalizeWhitespace(string value)
    {
        return WhitespaceRegex().Replace(value, " ").Trim();
    }

    private static string FirstSentence(string value)
    {
        int index = value.IndexOfAny(['.', '!', '?']);
        if (index >= 0)
        {
            return value[..(index + 1)].Trim();
        }

        return value;
    }

    private static bool IsLowValueSection(string value)
    {
        return value.StartsWith("Verification", StringComparison.OrdinalIgnoreCase) ||
               value.StartsWith("Tests", StringComparison.OrdinalIgnoreCase) ||
               value.StartsWith("MiddlewareFailures", StringComparison.OrdinalIgnoreCase);
    }

    private static string GetProjectName(string? cwd)
    {
        if (string.IsNullOrWhiteSpace(cwd))
        {
            return "unknown project";
        }

        string trimmed = cwd.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string name = Path.GetFileName(trimmed);
        return string.IsNullOrWhiteSpace(name) ? cwd : name;
    }

    private static string Truncate(string value, int maxLength, out bool wasTruncated)
    {
        if (value.Length <= maxLength)
        {
            wasTruncated = false;
            return value;
        }

        wasTruncated = true;
        if (maxLength <= 3)
        {
            return value[..maxLength];
        }

        return value[..(maxLength - 3)].TrimEnd() + "...";
    }

    [GeneratedRegex(@"^(?:[-*]\s+|#+\s+)")]
    private static partial Regex MarkdownPrefixRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();
}
