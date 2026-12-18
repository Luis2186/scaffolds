# Layer 1 — Consumer Baseline

Every JS/TS project consuming npm packages. No exceptions.

## Threat context

`postinstall` is the #1 malware delivery vector in the npm ecosystem. The `axios`/`plain-crypto-js` RAT (2025) executed entirely via postinstall. New malicious versions are often caught and pulled within hours — a 3-day cooldown gives the community time to respond before your CI resolves and installs them.

## .npmrc

```ini
# Disable all lifecycle scripts — postinstall is the #1 malware vector
ignore-scripts=true

# Always pin exact versions; no ^ or ~ drift
save-exact=true

# Auth and registry settings also belong here (e.g. //registry.npmjs.org/:_authToken)
```

Place `.npmrc` at project root and commit it.

> **pnpm v11 note:** `minimumReleaseAge`, `allowBuilds`, and `trustPolicy` are pnpm settings — they live in `pnpm-workspace.yaml`, not `.npmrc`. See Layer 2 for the correct config.

## Exact pinning

All entries in `package.json` must use exact versions:

```json
{
  "dependencies": {
    "express": "4.21.2",
    "zod": "3.24.1"
  },
  "devDependencies": {
    "typescript": "5.8.3",
    "vitest": "3.2.3"
  }
}
```

No `^` or `~` prefixes. Run `pnpm install --save-exact` or set `save-exact=true` in `.npmrc` to enforce this automatically on every `pnpm add`.

## Lockfile

```bash
# Commit the lockfile — never .gitignore it
git add pnpm-lock.yaml
```

The lockfile pins the full transitive graph. Without it, exact semver in `package.json` still allows transitive drift.

## CI install command

```yaml
# In every CI job that installs dependencies
- name: Install dependencies
  run: pnpm install --frozen-lockfile
```

`--frozen-lockfile` causes pnpm to fail if `pnpm-lock.yaml` is out of sync with `package.json`. This gates merges on lockfile integrity — no silent drift.
