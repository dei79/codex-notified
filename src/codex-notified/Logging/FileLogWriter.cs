using System.Text;
using CodexNotified.Models;

namespace CodexNotified.Logging;

public sealed class FileLogWriter : ILogWriter
{
    private readonly IReadOnlyList<string>? _candidateDirectories;

    public FileLogWriter(IReadOnlyList<string>? candidateDirectories = null)
    {
        _candidateDirectories = candidateDirectories;
    }

    public void Write(RuntimeContext runtimeContext, string content)
    {
        string fileName = $"log-{runtimeContext.TimestampUtc.UtcDateTime:yyyy-MM-dd}.log";

        foreach (string directory in GetCandidateDirectories())
        {
            try
            {
                Directory.CreateDirectory(directory);
                string logPath = Path.Combine(directory, fileName);
                File.AppendAllText(logPath, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
                return;
            }
            catch
            {
                // Ignore and try the next location.
            }
        }
    }

    private IReadOnlyList<string> GetCandidateDirectories()
    {
        if (_candidateDirectories is not null)
        {
            return _candidateDirectories;
        }

        List<string> directories = [];

        try
        {
            string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrWhiteSpace(userProfile))
            {
                directories.Add(Path.Combine(userProfile, ".codex-notify-logs"));
            }
        }
        catch
        {
            // Ignore and fall back to temp.
        }

        try
        {
            string tempPath = Path.GetTempPath();
            if (!string.IsNullOrWhiteSpace(tempPath))
            {
                string fallbackDirectory = Path.Combine(tempPath, "codex-notify-logs");
                if (!directories.Contains(fallbackDirectory, StringComparer.OrdinalIgnoreCase))
                {
                    directories.Add(fallbackDirectory);
                }
            }
        }
        catch
        {
            // Ignore missing temp path.
        }

        return directories;
    }
}
