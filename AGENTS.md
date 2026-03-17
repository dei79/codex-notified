# AGENTS.md

## Purpose

This repository contains `codex-notified`, a small .NET 8 console application that acts as a Codex `notify` hook.

The app is intentionally fail-open:

- it should do useful work when possible
- it should not break the upstream Codex notify flow
- unexpected errors should be recorded in pipeline state and then execution should continue where feasible
- the top-level process should still return `0` even when middleware fails

Future coding agents should preserve that operating model unless the user explicitly asks to change it.

## Repository Layout

- `README.md`
  - human-facing overview and setup notes
- `src/codex-notified.sln`
  - solution with app and test projects
- `src/codex-notified/`
  - production code
- `src/codex-notified.tests/`
  - xUnit test suite
- `src/codex-notified/publish/`
  - published build artifacts checked into the repo; treat as generated output unless the user explicitly asks to refresh them

## Tech Stack

- .NET 8
- C# with nullable reference types enabled
- xUnit for tests
- no DI container
- no background workers
- no external runtime packages beyond the base class library

## Entry Point And Runtime Flow

Execution starts in `src/codex-notified/Program.cs`, which forwards directly to `ProgramEntry.Run`.

`ProgramEntry.Run` does four things:

1. Creates a `NotifyPipelineContext` from CLI args and current environment variables.
2. Loads webhook settings from candidate `.codex/config.toml` files.
3. Builds the middleware pipeline in a fixed order.
4. Runs the pipeline and always returns `0`, even if an exception escapes.

Current middleware order:

1. `ParsingMiddleware`
2. `SummaryMiddleware`
3. `WebhookMiddleware`
4. `LoggingMiddleware`

That ordering matters:

- parsing must happen before any typed payload access
- summary generation should happen before webhook/logging consumers
- logging currently runs last and uses `finally` so it still writes when downstream logic throws

If you add middleware, be explicit about whether it depends on parsed payload, summary data, webhook results, or recorded failures.

## Core Architecture

### NotifyPipelineContext

`NotifyPipelineContext` is the shared state object passed to every middleware.

Important fields:

- `Args`
  - raw CLI arguments
- `RawInput`
  - expected to be `args[0]`, the JSON string from the Codex notify hook
- `Notification`
  - `CodexNotifyEnvelope` holding parsed payload plus runtime metadata
- `Summary`
  - optional derived summary created by `SummaryMiddleware`
- `WebhookDispatchResults`
  - append-only results from webhook attempts
- `Diagnostics`
  - human-readable internal notes
- `Failures`
  - alias for `Notification.MiddlewareFailures`
- `Items`
  - extension bag for future middleware coordination

The intended pattern is: parse once, then operate from typed context. Avoid reparsing `RawInput` downstream.

### PipelineRunner

`PipelineRunner.Run` executes middleware recursively. Each middleware gets the context and a `next` delegate.

Key behavior:

- if a middleware throws, `PipelineRunner` records the exception through `context.AddFailure(...)`
- execution then continues with the next middleware
- middleware failures are non-fatal by design

This is a central invariant. Do not turn middleware exceptions into process-fatal behavior unless the user explicitly requests a stricter mode.

## Data Model

### Parsed Payload

`CodexTurnPayload` maps the incoming notify JSON with these fields:

- `type`
- `thread-id`
- `turn-id`
- `cwd`
- `client`
- `input-messages`
- `last-assistant-message`

The JSON serializer is configured with case-insensitive property matching.

Important payload assumption:

- `InputMessages` is normalized to an empty array when omitted or null

### Envelope

`CodexNotifyEnvelope` keeps three concerns separate:

- parsed Codex payload
- runtime context for this process invocation
- captured middleware failures

Keep derived values like summaries or transport-specific payloads out of the base parsed payload model.

### RuntimeContext

`RuntimeContext` captures local process metadata:

- UTC timestamp
- full command line
- current directory
- process id
- argument count

This is used for observability and log output.

## Middleware Responsibilities

### ParsingMiddleware

Responsibilities:

- validate that `RawInput` exists
- deserialize the JSON payload
- normalize `InputMessages`
- store the parsed payload on `context.Notification.Payload`

Behavioral expectations:

- throws on missing or malformed input
- relies on `PipelineRunner` to record failure and continue

### SummaryMiddleware

Responsibilities:

- derive a deterministic `NotificationSummary`
- prefer `last-assistant-message`
- fall back to structured metadata when assistant text is missing

Important summary rules encoded in tests:

- headline comes from the first meaningful line or sentence
- markdown prefixes and backticks are stripped
- verification/test-heavy sections should be deprioritized
- bullet-heavy messages can become the summary
- headline max length is `80`
- summary max length is `220`
- fallback source is `metadata-fallback`

This project intentionally does not use AI for summarization. Preserve deterministic, local behavior.

### WebhookMiddleware

Responsibilities:

- read enabled webhook targets from `WebhookSettings`
- filter by notification type when configured
- skip dispatch if summary data is unavailable
- POST a compact JSON payload to each matching target
- record success/failure in `WebhookDispatchResults`
- record exceptions in middleware failures without aborting the pipeline

Operational notes:

- `HttpClient` is created per send via an injectable factory
- dispatch is synchronous via `.GetAwaiter().GetResult()`
- timeout defaults to `1500ms` when not configured

If you change webhook behavior, keep best-effort semantics unless the user asks otherwise.

### LoggingMiddleware

Responsibilities:

- always invoke `next()`
- always attempt to write a log entry in `finally`

This makes logging resilient even when downstream middleware throws.

## Logging Design

The logger is intentionally metadata-only.

`LogEntryFormatter` writes:

- a JSON block with compact metadata
- a `WebhookDispatchResults:` section
- a `MiddlewareFailures:` section

It intentionally does not write:

- the raw notify JSON
- full input messages
- full assistant message text
- full environment variable dumps

When editing logging behavior, preserve privacy and bounded log size.

`FileLogWriter` writes to the first usable directory from:

1. `~/.codex-notify-logs`
2. `Path.GetTempPath()/codex-notify-logs`

It creates the directory if needed and silently falls back to the next candidate on failure.

## Configuration Loading

Webhook configuration is loaded by `CodexConfigLoader`.

Candidate files:

1. `~/.codex/config.toml`
2. `<current working directory>/.codex/config.toml`

Both may contribute targets. Duplicate candidate paths are deduplicated case-insensitively.

Supported config shape:

```toml
[[codex_notified.webhooks]]
name = "pushcut"
enabled = true
url = "https://example.com/hook"
notification_types = ["agent-turn-complete"]
timeout_ms = 1200

[codex_notified.webhooks.headers]
Authorization = "Bearer token"
```

Parser characteristics:

- this is a small custom parser, not a full TOML implementation
- malformed files are ignored rather than failing startup
- `events` is accepted as an alias for `notification_types`
- array parsing for event lists uses JSON array syntax
- headers are stored verbatim by key

Be careful when extending config parsing. If you need richer TOML support, call that out explicitly because it changes the project’s dependency and complexity profile.

## Testing Strategy

The tests are small and behavior-focused. They validate the intended contract of the app more than specific implementation details.

Coverage currently includes:

- parsing valid payloads
- missing input handling
- pipeline continuation after failure
- summary extraction and truncation rules
- metadata fallback summaries
- webhook config parsing
- webhook dispatch, filtering, and failure recording
- log redaction and log directory fallback

When you change behavior, update or add focused tests in `src/codex-notified.tests/`.

## Commands

Run these from the repository root unless there is a reason not to:

```bash
dotnet test src/codex-notified.sln
dotnet build src/codex-notified.sln
dotnet run --project src/codex-notified -- '{"type":"agent-turn-complete","thread-id":"thread-1","turn-id":"turn-1","cwd":"/tmp/project","client":"Codex Desktop","input-messages":["hello"],"last-assistant-message":"Implemented the change."}'
```

## Safe Change Guidelines

### When Adding Middleware

- decide exactly where it belongs in the order
- document what upstream state it requires
- make it tolerant of missing optional context when possible
- let failures be recorded and continue unless strict behavior is explicitly requested
- add tests that exercise both success and failure paths

### When Changing Models

- preserve JSON property names expected by Codex
- keep the parsed payload model separate from derived/internal data
- prefer additive changes over shape-breaking renames
- update tests that depend on serialized/parsed behavior

### When Changing Summary Logic

- keep it deterministic
- keep output compact
- avoid leaking full assistant content into logs unless explicitly requested
- verify truncation and markdown stripping behavior with tests

### When Changing Logging

- default to metadata, not raw content
- preserve append-only behavior
- preserve directory fallback behavior
- verify that sensitive or verbose fields are still excluded

### When Changing Webhooks

- keep webhook delivery best-effort
- preserve per-target filtering and result recording
- use the injected client factory in tests
- avoid introducing long blocking operations or retries without clear user intent

### When Touching Config

- remember the parser is intentionally minimal
- malformed config should not crash the app
- project config and user config are both supported
- add tests for every new accepted config variant

## Project Conventions

- prefer small, explicit classes over framework-heavy abstractions
- prefer deterministic behavior over cleverness
- preserve fail-open semantics
- keep runtime dependencies minimal
- treat `publish/` as generated output, not hand-edited source
- use tests to lock in user-visible behavior before refactoring

## Known Constraints And Risks

- `ProgramEntry.Run` swallows all top-level exceptions and returns `0`, which can hide catastrophic failures from callers by design
- `WebhookMiddleware` is synchronous and creates a new `HttpClient` per send
- the config parser only supports the subset of TOML-like syntax currently implemented
- committed publish artifacts can drift from source if they are not intentionally refreshed

If you change any of those constraints, call it out clearly in both code review notes and user-facing summaries.

## Recommended Workflow For Future Agents

1. Read `README.md` and this file first.
2. Inspect the middleware and tests before changing behavior.
3. Make the smallest change that preserves fail-open semantics.
4. Add or update tests alongside behavior changes.
5. Run `dotnet test src/codex-notified.sln`.
6. Only refresh `publish/` artifacts if the user explicitly asks for that output to change.

## High-Value Files

- `src/codex-notified/ProgramEntry.cs`
- `src/codex-notified/Pipeline/NotifyPipelineContext.cs`
- `src/codex-notified/Pipeline/PipelineRunner.cs`
- `src/codex-notified/Middleware/ParsingMiddleware.cs`
- `src/codex-notified/Middleware/SummaryMiddleware.cs`
- `src/codex-notified/Middleware/WebhookMiddleware.cs`
- `src/codex-notified/Middleware/LoggingMiddleware.cs`
- `src/codex-notified/Config/CodexConfigLoader.cs`
- `src/codex-notified/Logging/LogEntryFormatter.cs`
- `src/codex-notified/Logging/FileLogWriter.cs`
- `src/codex-notified.tests/`

## What Not To Accidentally Break

- returning exit code `0`
- pipeline continuation after middleware exceptions
- summary fallback when parsing or assistant text is missing
- webhook failures being recorded but non-fatal
- metadata-only logging
- config loading from both user and project `.codex/config.toml`
