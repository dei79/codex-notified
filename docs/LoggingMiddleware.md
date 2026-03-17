# Logging Middleware

## Purpose

`LoggingMiddleware` is the final middleware in the pipeline.

It writes a compact append-only local record of each notify invocation after parsing, summary generation, and webhook dispatch have already happened.

## Responsibilities

- format a compact log entry from structured metadata
- include summary data when available
- include webhook dispatch results
- include middleware failure information
- append to the daily log file
- fall back to a temp directory if the primary location cannot be written

## Log Philosophy

The logger is designed for:

- forensic debugging
- local history
- safe long-term growth

It intentionally avoids dumping large raw fields such as:

- full raw JSON payload
- full `input-messages`
- full assistant content

## Log Storage

Primary directory:

- macOS/Linux: `~/.codex-notify-logs`
- Windows: `%USERPROFILE%\.codex-notify-logs`

Fallback directory:

- `Path.GetTempPath()/codex-notify-logs`

File naming:

- `log-YYYY-MM-DD.log`

## Included Data

The log entry includes compact structured fields such as:

- event type
- thread id
- turn id
- cwd
- client
- input message count
- assistant message length
- headline
- summary
- summary source
- timestamp
- process id
- webhook dispatch results
- middleware failures

## Why It Runs Last

Placing logging last means the log entry can capture:

- summary output
- webhook results
- middleware failures from earlier steps

That makes it the final local record of what happened during the notify invocation.
