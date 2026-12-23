# Errors and vitals

## Reporter wrapper

```ts
// shared/lib/report-error.ts
export function reportError(error: unknown, context?: Record<string, string>): void {
  // vendor call here; never pass tokens, emails or form values in context
}
```

## SPA root handlers (React 19)

With Sentry (`@sentry/react`, documented for React 19+):

```tsx
createRoot(root, {
  onUncaughtError: Sentry.reactErrorHandler(),
  onCaughtError: Sentry.reactErrorHandler(),
  onRecoverableError: Sentry.reactErrorHandler(),
}).render(<App />);
```

Vendor-neutral: pass `(error) => { reportError(error); }` to each option. `onCaughtError` fires for errors an error boundary caught, so do not also report in `RouteError`, or you report twice: choose one place. Initialize the SDK in a module imported first in `main.tsx`.

## Next.js

`error.tsx` and `global-error.tsx` are client error boundaries; report in their effect. They do not catch event-handler errors. Server-side errors: export `onRequestError` from `instrumentation.ts`. Use `retry` for the button: since Next 16.3 it re-fetches and re-renders the segment; `reset` only clears the error state.

## Web Vitals

```ts
import { onCLS, onINP, onLCP, type Metric } from "web-vitals";
function send(metric: Metric): void {
  const body = JSON.stringify({ name: metric.name, value: metric.value, rating: metric.rating, id: metric.id });
  navigator.sendBeacon("/api/vitals", body);
}
onCLS(send); onINP(send); onLCP(send);
```

`web-vitals/attribution` adds `metric.attribution` to find the culprit element. Do not use `reportAllChanges` in production. Targets at p75: LCP <= 2.5 s, INP <= 200 ms, CLS <= 0.1. Next.js also offers `useReportWebVitals` (`next/web-vitals`). Aggregate at the endpoint or vendor, per route.

## Tracing

OpenTelemetry for browsers is documented as experimental and mostly unspecified: use it only when the team accepts that. The cheap link to the .NET traces (OpenTelemetry in the backend) is the W3C `traceparent` header: add it on API calls (SDK fetch instrumentation does it) and allow it in the API's CORS `Access-Control-Allow-Headers`. Cross-origin calls need the header allowed or the preflight fails.
