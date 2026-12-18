---
name: temporal
description: "Trigger: Temporal, Temporal.PlainDate, Temporal.Instant, ZonedDateTime, PlainDateTime, Duration, timezone, date handling, date math, day boundary, toZonedDateTime, temporal-polyfill, replacing Date. Modern JavaScript date/time with Temporal — which type to reach for, where Date is still allowed, and the silent defect each anti-pattern produces."
license: Apache-2.0
metadata:
  version: "1.0"
---

# Temporal

`Date` is one type pretending to be four things, and it picks one silently. Temporal makes the
distinction a TYPE, so choosing wrong stops compiling instead of shipping a day-shifted number.

The failures below are real, from production code. Every one of them displayed correctly and was
wrong only in what it meant — which is why none of them were caught by looking.

## Pick the type first — everything else follows

**Ask what the value IS, not what it is called.**

| The value is | Type | What it refuses to answer without you |
|---|---|---|
| A calendar day — «Desde 20/9», a birthday, an invoice date | `Temporal.PlainDate` | "at what instant?" |
| A moment on the wire — `placedAt`, `occurredAt` | `Temporal.Instant` | "on whose clock?" |
| A day-and-time in a place — a shop's opening, a deadline | `Temporal.ZonedDateTime` | nothing: it carries its zone |
| A wall clock with no place — "the form says 14:30" | `Temporal.PlainDateTime` | "where?" |
| A length — 30 days, 2 hours | `Temporal.Duration` | "how many milliseconds?" (it is not) |
| A month, a year-month, a time of day | `PlainMonthDay`, `PlainYearMonth`, `PlainTime` | |

A field named `*At` is almost always an `Instant`. A `from`/`to` on a date picker, or a field named
`*On` / `*Day`, is almost always a `PlainDate`. **Check the contract, not the name** — in OpenAPI,
`format: date` is a `PlainDate` and `format: date-time` is an `Instant`.

## The one conversion that matters

A day becomes an instant ONLY by naming a zone. That is the whole point:

```ts
const day = Temporal.PlainDate.from("2026-09-20");
const startOfThatDay = day.toZonedDateTime({ timeZone: "America/Montevideo" });
const wire = startOfThatDay.toInstant().toString(); // 2026-09-20T03:00:00Z
```

With `Date` that conversion had four spellings and two of them were wrong. Here it has one, and the
zone cannot be forgotten, because the call does not typecheck without it.

An exclusive end-of-day — the shape most backends compare with `< to` — is the NEXT day's start, not
`23:59:59.999`:

```ts
const endExclusive = day.add({ days: 1 }).toZonedDateTime({ timeZone }).toInstant();
```

Use `23:59:59.999` only when the backend compares with `<=`, and say which in a comment.

## Boundaries — where `Date` and strings are still correct

Temporal is how the app THINKS. It is not how the wire speaks.

| Boundary | Do this |
|---|---|
| **JSON in** | `Temporal.Instant.from(iso)` for a timestamp, `Temporal.PlainDate.from(iso)` for a day |
| **JSON out** | `instant.toString()`. From a `ZonedDateTime`, `zdt.toInstant().toString()` — see below |
| **Matching an existing wire format** | `instant.toString({ smallestUnit: "millisecond" })` — the default trims trailing zeroes, so `.000Z` becomes `Z` |
| **`<input type="date">`** | the value is `yyyy-MM-dd`: `PlainDate.from(value)` in, `plainDate.toString()` out |
| **Formatting** | `instant.toLocaleString(locale, { timeZone })`, or `plainDate.toLocaleString(locale)` |
| **A library that demands `Date`** | `new Date(instant.epochMilliseconds)`, at the call site, never stored |

## Anti-patterns

### The bracketed string sent over the wire

```ts
// WRONG: "2026-09-20T00:00:00-03:00[America/Montevideo]" — valid RFC 9557, rejected by most parsers
body.validFrom = zdt.toString();

// RIGHT
body.validFrom = zdt.toInstant().toString();
```

`ZonedDateTime.toString()` appends the zone in brackets. It is correct, and it is not what a
`DateTimeOffset`, a `timestamptz` or a Go `time.Time` will accept.

### `Temporal.Now.*` without a zone

```ts
// WRONG: the MACHINE's zone — a UTC server and a Montevideo laptop disagree by a day
const today = Temporal.Now.plainDateISO();

// RIGHT: the zone the business counts days in
const today = Temporal.Now.plainDateISO(SHOP_TIME_ZONE);
```

Every `Temporal.Now` accessor except `instant()` takes a zone. **Always pass it.** This is the same
defect as `new Date().toISOString().slice(0, 10)`, which reads UTC's day rather than anyone's.

### `===` and `<` on Temporal objects

```ts
// WRONG: always false — they are objects
if (a === b) { }

// RIGHT
if (a.equals(b)) { }
if (Temporal.PlainDate.compare(a, b) < 0) { }
```

There is no `valueOf()`: relational operators throw rather than coerce. That is deliberate.

### Treating a duration as a number

```ts
// WRONG: this is the milliseconds FIELD (usually 0), not the total
const ms = duration.milliseconds;

// RIGHT: name the unit, and give a reference point when the units are calendar ones
duration.total({ unit: "hour" });
duration.total({ unit: "day", relativeTo: someZonedDateTime });
```

Adding `{ months: 1 }` to a `ZonedDateTime` is calendar arithmetic and lands on a different number of
days each time. That is correct, and it is exactly what millisecond arithmetic on `Date` got wrong.

### `from()` clamping an impossible date instead of refusing it

```ts
// WRONG: the default overflow is "constrain" — "2026-13-45" becomes 31 December, silently
Temporal.PlainDate.from(fromTheUser);

// RIGHT: at a boundary, a value that is not a date has to be refused
Temporal.PlainDate.from(fromTheUser, { overflow: "reject" });
```

Inside the app, where the value is already a `PlainDate`, the default is fine. At the edge — a query
string, a pasted value, an import — `constrain` turns a typo into a real date nobody chose.

### A day rendered "in a timezone"

```ts
// WRONG: a PlainDate has no instant, so a zone cannot apply to it — a category error
plainDate.toLocaleString(locale, { timeZone: "America/Montevideo" });

// RIGHT
plainDate.toLocaleString(locale);
```

If a zone feels necessary to print a day, the value is an `Instant`, not a `PlainDate`. Decide which.

### Storing a `ZonedDateTime` when the zone is not part of the meaning

An order's `placedAt` is an instant: it happened once, everywhere. Keep it an `Instant` and apply a
zone only to DISPLAY it. Storing the zone invites two screens rendering one moment differently.

### Reintroducing a helper Temporal made unnecessary

Helpers like `parseDateOnly` or `zonedDayStartToUtcISO` exist to stop `Date` from lying. A
`PlainDate` cannot lie — so a fresh wrapper around Temporal usually means the wrong type was chosen
upstream. Fix the type, delete the wrapper.

## Testing

- **Pin the suite's timezone.** A test asserting a concrete instant passes in one zone and fails in
  another. In Vitest: `test: { env: { TZ: "..." } }`. Pick a negative-offset zone — that is where
  day-before bugs live.
- **Do not compute the expectation the way the code does.** `expect(f(d)).toBe(sameCallAgain())`
  proves nothing. Assert an instant a human can check: `"2026-09-01T03:00:00.000Z"`.
- **Assert the meaning, not the wire format.** `from: "2026-09-01T00:00:00.000Z"` pins an encoding;
  "a list «Desde 1/9» is in force at 1/9 09:00 in the shop" pins the promise. The first kind of test
  turns green on a defect and red on the fix.
- **Inject the clock.** `Temporal.Now` inside a unit under test is the same defect as
  `DateTime.UtcNow` inside a handler: take the instant as a parameter.

## Availability — verify before relying on this

Temporal is **Stage 4 and part of ES2026**. Chrome/Edge 144+, Firefox 139+. **Safari does not ship
it, desktop or iOS**, which is what blocks Baseline. Re-check before quoting these.

A browser target that includes Safari therefore needs a polyfill:

| | min | gzip |
|---|---:|---:|
| `temporal-polyfill` | 57 kB | **20 kB** |
| `@js-temporal/polyfill` | 160 kB | 45 kB |

Prefer `temporal-polyfill`. **Decide per surface, not per repo**: a back-office SPA behind a login
swallows 20 kB without noticing; a storefront on the conversion path may not. Count the files that
actually do date arithmetic before paying for it anywhere — a surface with none needs neither the
polyfill nor the dependency.

Feature-detect with `typeof Temporal`, never a browser or Node version check.

## Adopting it in an existing codebase

1. **Types first, at the boundary.** Parse into Temporal as JSON arrives; render from Temporal at the
   edge. The middle stops needing helpers on its own.
2. **One surface at a time**, behind the tests that already pin what a day MEANS. If those tests need
   editing to pass, the migration changed behaviour — stop and find out why before editing them.
3. **Delete the old helpers last.** They are the scaffolding; removing one is how you know that
   surface is finished.
