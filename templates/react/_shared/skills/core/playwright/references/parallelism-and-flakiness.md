# Parallelism and Flakiness

A suite whose answer changes between runs is one nobody reads. But serializing the whole thing to
tame a handful of specs is the wrong trade — it is the cost of every run, forever, paid for a few
offenders.

## Measure the worker count, never pick it

Run the suite three times per setting and read the result. From one real suite of 180 specs:

| Workers | Wall clock | Outcome |
|---|---|---|
| 1 | 12 m 18 s | green |
| 2 | 447 s / 447 s / 443 s | green, variance under 1% |
| 4 | 4.9 m / 5.0 m | **RED on the third** |

Two was right there in the project's own config as the CI setting; the gate was overriding it with
something stricter. Check what the config already declares before adding a flag.

## Isolate the offenders, do not serialize the pool

Playwright models this directly: a project with `fullyParallel: false` and `workers: 1`, chained
after the pool with `dependencies`. Tag the specs that assert on shop-wide or account-wide state
and route them there. A tag that only decorates a spec still running in the pool does nothing —
make it a project.

Order the dependent projects so a red pool does not silently skip them: `perf` chained behind
`exclusive` behind `chromium` means a failure never hides eleven specs that never ran.

## Every wait needs a failure path

This shape hangs to the full test timeout instead of reporting what happened:

```typescript
await page.getByRole("button", { name: /^guardar$/i }).click();
await page.waitForURL(/\/discounts$/);   // a REJECTED save never navigates
```

A spec that normally takes 2 s burned 360 s this way, and the report said only "timeout". Give the
wait a short explicit budget and assert the failure surface too, so a rejection reads as a
rejection.

## A spec asserts on its own data

`expect(total).toBe(1)` against a shop-wide search passes only while nothing else is in the shop.
Assert on the row the spec created — by id, or by a token only it generates — and when a count is
genuinely the subject, list what was found so the next failure explains itself instead of saying
"expected 1, received 2".

Check-then-create on a fixed shared key (`const CODE = "E2EDESCUENTO"`) is the same defect from the
other side: two workers both see "absent" and both create.

### Counting the results of a FUZZY search is never the subject

A trigram search matches neighbours by design. Two per-run markers that differ in three characters
score far above the threshold:

    word_similarity('nandumtaqm43j', 'nandumtaqm40y') = 0.786    threshold = 0.3

So `expect(total).toBe(1)` against such a route asserts that nothing similar exists in the whole
shop — which is true only until a previous run leaves one behind. It fails for the shop's contents,
never for the behaviour under test, and it reads as a product bug when it is not one.

Assert that the seeded row IS among the results, by id. Where the count genuinely matters, say what
was found: «encontró: nada» is a diagnosis, «expected 1, received 2» is a puzzle.
