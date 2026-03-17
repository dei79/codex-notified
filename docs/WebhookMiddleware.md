# Webhook Middleware

## Purpose

`WebhookMiddleware` sends compact outbound notifications to external systems when a matching Codex event is received.

It is designed for integrations such as:

- Webhook.site
- Pushcut
- Make
- Zapier
- internal automation endpoints

## Responsibilities

- load webhook targets from Codex config
- filter targets by notification type
- build a compact JSON payload
- send an HTTP `POST` request
- attach configured headers
- record dispatch results and failures without breaking the pipeline

## Delivery Model

Webhook delivery is best-effort:

- short timeout
- no retries
- no local queue
- failures are recorded, not fatal

This keeps the notify hook fast and reliable.

## Configuration

Webhook targets are defined in a custom Codex config section.

Supported config locations:

- `~/.codex/config.toml`
- `.codex/config.toml` in the current project directory

Example:

```toml
[[codex_notified.webhooks]]
name = "webhook-site"
enabled = true
url = "https://webhook.site/YOUR_TOKEN"
notification_types = ["agent-turn-complete"]
timeout_ms = 1500

[codex_notified.webhooks.headers]
X-Test = "yes"
```

Example with an authorization header:

```toml
[[codex_notified.webhooks]]
name = "pushcut"
enabled = true
url = "https://api.pushcut.io/YOUR_ENDPOINT"
notification_types = ["agent-turn-complete"]
timeout_ms = 1500

[codex_notified.webhooks.headers]
Authorization = "Bearer YOUR_TOKEN"
```

## How To Use It

### 1. Enable `codex-notified` as the Codex notify command

Development setup:

```toml
notify = [
  "dotnet",
  "run",
  "--project",
  "./src/codex-notified/codex-notified.csproj",
  "--"
]
```

Published setup:

```toml
notify = ["dotnet", "/absolute/path/to/codex-notified/src/codex-notified/publish/codex-notified.dll"]
```

### 2. Add one or more webhook targets

Put one or more `[[codex_notified.webhooks]]` entries into your Codex config.

### 3. Finish a Codex turn

When Codex emits a matching event, `WebhookMiddleware` will:

- read the summary from `context.Summary`
- build a compact payload
- send a `POST` to the configured endpoint

### 4. Check the local log

`LoggingMiddleware` records webhook dispatch results, so each local log entry tells you whether a target was dispatched or failed.

## Payload Shape

The webhook payload is intentionally compact:

```json
{
  "notificationType": "agent-turn-complete",
  "subject": "Implemented the summary middleware.",
  "summary": "Implemented the summary middleware.",
  "threadId": "verify-thread",
  "turnId": "verify-turn",
  "timestampUtc": "2026-03-17T22:48:16.44212+00:00",
  "cwd": "/tmp/demo",
  "client": "Codex Desktop",
  "headline": "Implemented the summary middleware."
}
```

### Field Meaning

- `notificationType`
  - the Codex event type, such as `agent-turn-complete`
- `subject`
  - short human-readable title, usually from the derived headline
- `summary`
  - short human-readable summary
- `threadId`
  - Codex thread identifier
- `turnId`
  - Codex turn identifier
- `timestampUtc`
  - runtime timestamp from the notify invocation
- `cwd`
  - working directory reported by Codex
- `client`
  - client name, for example `Codex Desktop`
- `headline`
  - repeated headline field for integrations that want it explicitly

## Filtering

The `notification_types` list controls when a webhook is sent.

Example:

```toml
notification_types = ["agent-turn-complete"]
```

If the incoming event type does not match the configured list, the webhook is skipped.

## Failure Handling

Failures are handled as middleware failures:

- they do not stop logging
- they do not stop later middleware
- they appear in diagnostics and log output

This makes webhook delivery safe to enable even during development.

## Notes For Open Source Users

- the webhook config section is tool-owned, not an officially documented Codex config key
- local verification showed unknown custom tables are tolerated by the installed Codex CLI
- if a future Codex version changes config parsing behavior, the webhook config strategy may need to move to a separate file
