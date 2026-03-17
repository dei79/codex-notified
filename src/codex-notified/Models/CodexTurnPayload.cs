using System.Text.Json.Serialization;

namespace CodexNotified.Models;

public sealed class CodexTurnPayload
{
    [JsonPropertyName("type")]
    public string? Type { get; set; }

    [JsonPropertyName("thread-id")]
    public string? ThreadId { get; set; }

    [JsonPropertyName("turn-id")]
    public string? TurnId { get; set; }

    [JsonPropertyName("cwd")]
    public string? Cwd { get; set; }

    [JsonPropertyName("client")]
    public string? Client { get; set; }

    [JsonPropertyName("input-messages")]
    public string[] InputMessages { get; set; } = [];

    [JsonPropertyName("last-assistant-message")]
    public string? LastAssistantMessage { get; set; }
}
