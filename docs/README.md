# Middleware Documentation

This folder contains focused documentation for the middleware pipeline used by `codex-notified`.

Current middleware:

- [ParsingMiddleware.md](/Users/dei79/Documents/Projects/personal/codex-notifier/docs/ParsingMiddleware.md)
- [SummaryMiddleware.md](/Users/dei79/Documents/Projects/personal/codex-notifier/docs/SummaryMiddleware.md)
- [WebhookMiddleware.md](/Users/dei79/Documents/Projects/personal/codex-notifier/docs/WebhookMiddleware.md)
- [LoggingMiddleware.md](/Users/dei79/Documents/Projects/personal/codex-notifier/docs/LoggingMiddleware.md)

Current execution order:

1. Parsing middleware
2. Summary middleware
3. Webhook middleware
4. Logging middleware

The intended flow is:

1. Parse the raw Codex notify JSON once.
2. Derive a deterministic headline and summary.
3. Optionally notify external systems via webhook.
4. Persist a compact local log entry.

Use these docs when:

- adding new middleware
- changing pipeline order
- integrating a webhook service
- debugging notify behavior
