# Summary Middleware

## Purpose

`SummaryMiddleware` creates a short deterministic human-readable `headline` and `summary` from the parsed notification.

It exists so the rest of the system can use compact, readable text without depending on the full assistant message body.

## Responsibilities

- read the parsed payload from `context.Notification`
- derive a `NotificationSummary`
- store the result in `context.Summary`
- prefer `LastAssistantMessage` when available
- fall back to metadata when assistant text is missing

## Summary Strategy

The summarizer is intentionally local and deterministic.

It does not use:

- AI services
- local LLMs
- system summarization APIs

It uses simple heuristics:

- first meaningful sentence becomes the headline
- first meaningful paragraph becomes the summary
- markdown clutter is removed
- low-value sections like verification are ignored when possible
- long text is truncated to stable bounds

## Output

`context.Summary` contains:

- `Headline`
- `Summary`
- `Source`
- `UsedAssistantMessage`
- `WasTruncated`
- `FallbackReason`

## Why It Matters

This middleware enables:

- readable logs
- compact webhook notifications
- future desktop/mobile notification middleware
- stable automation text without full prompt leakage
