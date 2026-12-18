# Layer 2 — pnpm Hardening

pnpm-specific controls that go beyond what `.npmrc` alone can express.

## minimumReleaseAge

pnpm 11 enforces a minimum package age at resolution time. The default in pnpm 11 is 1440 minutes (1 day). Raise it to 3 days.

**This setting belongs in `pnpm-workspace.yaml`** — pnpm v11 reads most settings from there, not `.npmrc`. Unit is **minutes**. 4320 minutes = 3 days.

```yaml
# pnpm-workspace.yaml
packages:
  - "packages/*"

pnpm:
  minimumReleaseAge: 4320   # 3 days in minutes (pnpm v11+)
  # minimumReleaseAgeExclude:  # optional — internal/trusted packages to skip the cooldown
  #   - "@my-org/internal-pkg"
```

> **Do NOT use** `min-release-age=3` in `.npmrc`. The abbreviated key `min-release-age` does not exist in pnpm and is silently ignored. (The full kebab form `minimum-release-age` exists in pnpm 10.x `.npmrc`, but pnpm v11 moved this setting to `pnpm-workspace.yaml` as `minimumReleaseAge` — use the form above.) Also, `3` in minutes would be 3 minutes, not 3 days.

pnpm blocks resolution of any version published less than `minimumReleaseAge` minutes ago. A version that slips past npm's scanner gets a 3-day window before any project using this setting can install it.

## allowBuilds (pnpm 11)

pnpm 11 replaced the older `onlyBuiltDependencies` / `neverBuiltDependencies` / `allowedBuiltDependencies` API with a single unified `allowBuilds` map. Packages NOT listed in the map cannot execute install scripts at all — even if `ignore-scripts` is not set.

**This setting belongs in `pnpm-workspace.yaml`** — pnpm v11 ignores the `pnpm` field in `package.json`.

```yaml
# pnpm-workspace.yaml
pnpm:
  allowBuilds:
    esbuild: true
    "@img/sharp-linux-x64": true
    canvas: true
    some-untrusted-pkg: false   # explicitly blocked; documents the decision
```

- `true` — package may run its build/install scripts
- `false` — explicitly blocked (useful to document the decision)
- absent — blocked by default

This is defense-in-depth: even if a maintainer account is compromised and a new version injects a malicious `postinstall`, only packages in the allowlist can run code during install.

### pnpm < 11 fallback

Use `onlyBuiltDependencies` (allowlist; all others are blocked):

```json
{
  "pnpm": {
    "onlyBuiltDependencies": ["esbuild", "@img/sharp-linux-x64", "canvas"]
  }
}
```

## trustPolicy: no-downgrade

**This setting belongs in `pnpm-workspace.yaml`** — not `.npmrc`.

```yaml
# pnpm-workspace.yaml
pnpm:
  trustPolicy: no-downgrade
```

pnpm blocks installation when a new version of a package was published with WEAKER authentication than previous versions. This is the strongest signal of a compromised maintainer account or an account-takeover attack (attacker publishes via a stolen token; the real maintainer used FIDO/OIDC). It is the only consumer-side trust-downgrade control available in the ecosystem.

## pnpm audit + overrides

```bash
# Audit the full dependency graph
pnpm audit

# Audit only production deps
pnpm audit --prod

# Audit with JSON output for CI parsing
pnpm audit --json
```

When a transitive dependency has a known vulnerability and the direct dependency has not yet released a fix, pin the vulnerable transitive dep via `overrides`:

```json
// package.json
{
  "pnpm": {
    "overrides": {
      "vulnerable-transitive-pkg": ">=2.1.4"
    }
  }
}
```

Re-run `pnpm install --frozen-lockfile` after adding overrides; commit the updated lockfile.
