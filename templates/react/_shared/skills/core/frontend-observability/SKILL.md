---
name: frontend-observability
description: "Trigger: error boundary, error reporting, Sentry, Web Vitals, LCP, INP, CLS, RUM, tracing, traceparent, onUncaughtError. See and report production errors and Web Vitals in React SPA and Next.js."
license: MIT
metadata:
  author: gentleman-programming
  version: "1.0"
---

## Activation Contract

- Adding an error boundary, an error page, or error reporting.
- Measuring or fixing LCP, INP or CLS in production.
- Linking a browser failure to a backend trace.

Unit and e2e testing are `vitest` and `playwright`; backend logs and traces are `dotnet-logging`.

## Hard Rules

- Every route has an error boundary showing a fallback (SPA `errorElement`/`RouteError`; Next `error.tsx` and `global-error.tsx`). Never a blank screen.
- Report each caught error once, at the boundary or in a root handler, not in every `catch`.
- React 19 SPA: pass handlers to `createRoot` (`onUncaughtError`, `onCaughtError`, `onRecoverableError`) so errors reach the reporter.
- Errors in event handlers and async code skip boundaries: catch them and report or set state.
- Never send PII, tokens, passwords, full URLs with query strings or request bodies. Scrub in the reporter (`beforeSend`) and send ids only.
- The user sees a generic message; details go only to the reporter.
- Initialize reporting from env config; no DSN or key in source. Disable it in dev and tests.
- Judge performance by field data at p75 (LCP < 2.5 s, INP < 200 ms, CLS < 0.1); lab runs only diagnose.
- Send vitals with `navigator.sendBeacon`; never block rendering or unload.
- The vendor is a choice, not a rule: wrap it in one `shared/lib/` module so code calls `reportError(error)`.

## Decision Gates

| Need | Action |
|---|---|
| Vendor already chosen in the project | Use it behind the wrapper |
| No vendor yet | Ask once; Sentry is one option, any OTLP/HTTP sink another |
| SPA fallback | Reuse `RouteError`; add report in its effect |
| Next fallback | `error.tsx` effect reports; `global-error.tsx` too; server errors: `instrumentation.ts` `onRequestError` |
| Vitals | `web-vitals` `onLCP`, `onINP`, `onCLS` once at startup |
| Trace a request to .NET | Send `traceparent` on API calls (see references); experimental in the browser |

## Execution Steps

1. Create `shared/lib/report-error.ts` (types explicit, no PII) and tests for the scrubbing.
2. Wire it: `createRoot` handlers (SPA) or `error.tsx` effects (Next); event-handler catches call it directly.
3. Add vitals reporting with `sendBeacon` to the chosen endpoint; allow the endpoint in CSP `connect-src` (`frontend-security`).
4. Verify: force an error in a test, assert the fallback renders and the reporter is called with a scrubbed payload.

## Output Contract

- The wrapper, the wiring points, the CSP change, and the tests.
- The vendor decision stated, and what data is and is not sent.

## References

- `references/errors-and-vitals.md`: Sentry and generic wiring, vitals code, traceparent, Next specifics.
