# Parsing Middleware

## Purpose

`ParsingMiddleware` is the first middleware in the pipeline.

Its only job is to parse the raw Codex notify payload from `args[0]` into the shared typed notification model. It is the single source of truth for payload parsing.

## Responsibilities

- read the raw JSON input from the pipeline context
- deserialize it into the structured payload model
- populate `context.Notification.Payload`
- normalize required collection fields such as `InputMessages`
- fail clearly if parsing is not possible

## What It Produces

After this middleware runs successfully, downstream middleware can use:

- `context.Notification.Payload.Type`
- `context.Notification.Payload.ThreadId`
- `context.Notification.Payload.TurnId`
- `context.Notification.Payload.Cwd`
- `context.Notification.Payload.Client`
- `context.Notification.Payload.InputMessages`
- `context.Notification.Payload.LastAssistantMessage`

## Failure Behavior

If the raw input is missing or invalid:

- the middleware throws
- the pipeline runner captures the failure
- downstream middleware still run when possible
- later middleware must be prepared for missing payload data

## Design Notes

- parsing should happen exactly once
- downstream middleware should not parse JSON again
- parsed source data should remain separate from derived data such as summaries
