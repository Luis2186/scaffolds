---
name: pnpm-security
description: "Trigger: pnpm, npm security, supply chain, dependency security, postinstall, ignore-scripts, lockfile, provenance, OIDC publish, minimumReleaseAge, 2FA. pnpm-based npm supply-chain 3-layer defense."
license: MIT
metadata:
  author: community-adapted
  version: "1.0"
---

## Activation Contract

Apply this skill when:
- Setting up or auditing a JS/TS project's dependency security posture
- Configuring pnpm for a new project or CI pipeline
- Preparing to publish an npm package
- Responding to a supply-chain incident or CVE in dependencies
- Any mention of `ignore-scripts`, `frozen-lockfile`, `minimumReleaseAge`, `trustPolicy`, provenance, or OIDC publishing

## Hard Rules

1. pnpm is the package manager — never switch to npm/yarn mid-defense
2. `ignore-scripts=true` in `.npmrc` is NON-NEGOTIABLE for every consumer project
3. Cooldown MUST be >= 3 days: `minimumReleaseAge: 4320` in `pnpm-workspace.yaml` (unit: minutes; 4320 = 3 days). Do NOT use `min-release-age` in `.npmrc` — that abbreviated key does not exist; the full `minimum-release-age` existed in pnpm 10 `.npmrc` but pnpm v11 moved it to `pnpm-workspace.yaml`.
4. Exact pinning + committed `pnpm-lock.yaml` + `--frozen-lockfile` in CI — all three required
5. `allowBuilds` map in `pnpm-workspace.yaml` (pnpm 11) must be explicit; unlisted packages cannot run install scripts. Do NOT put this in `package.json` — pnpm v11 ignores the `pnpm` field there.
6. `trustPolicy: no-downgrade` in `pnpm-workspace.yaml` — not in `.npmrc`
7. Publishers: OIDC trusted publishing (provenance is automatic — no `--provenance` flag needed) + FIDO-2FA — both required; TOTP is deprecated. OIDC requires `id-token: write` and NO `NODE_AUTH_TOKEN` set (the token overrides OIDC if present).

## Decision Gates

| Context | Action |
|---|---|
| Consumer project (not publishing) | Apply Layers 1 + 2 only |
| Publishing to npm | Apply all 3 layers |
| Package needs build scripts (e.g. esbuild, canvas) | Add to `allowBuilds` map with `true`; document why |
| pnpm version < 11 | Use `onlyBuiltDependencies` allowlist instead of `allowBuilds` |
| Transitive dep with known vuln | `pnpm audit` + add `overrides` in `package.json` |

## Execution Steps

### Layer 1 — Consumer baseline (every project)
See `references/layer1-baseline.md` for full config snippets.

1. Create/update `.npmrc` with `ignore-scripts=true` and `save-exact=true` (auth/registry settings also go here)
2. Commit `pnpm-lock.yaml` to version control
3. CI install command: `pnpm install --frozen-lockfile`
4. Convert all deps to exact versions (no `^`/`~`)

### Layer 2 — pnpm hardening
See `references/layer2-pnpm-hardening.md` for full config snippets.

1. Set `minimumReleaseAge: 4320` in `pnpm-workspace.yaml` (minutes; 4320 = 3 days). This is a pnpm v11 setting — `.npmrc` does not support it.
2. Define `allowBuilds` map in `pnpm-workspace.yaml` — list only packages that genuinely need build scripts. Use `minimumReleaseAgeExclude` for trusted internal packages that should bypass the cooldown.
3. Set `trustPolicy: no-downgrade` in `pnpm-workspace.yaml`
4. Run `pnpm audit` and add `overrides` for any flagged transitive deps

### Layer 3 — Publishing hardening (publisher projects only)
See `references/layer3-publishing.md` for the GitHub Actions OIDC workflow.

1. Configure npm OIDC trusted publishing for the GitHub Actions workflow
2. Provenance is generated automatically under OIDC trusted publishing — no `--provenance` flag needed
3. Enable FIDO hardware key / passkey 2FA on the npm account (replace TOTP)

## Output Contract

- `.npmrc` updated with Layer 1 auth/script settings: `ignore-scripts=true`, `save-exact=true`, registry/auth
- `pnpm-workspace.yaml` updated with Layer 2 pnpm settings: `minimumReleaseAge: 4320`, `allowBuilds`, `trustPolicy: no-downgrade`
- `pnpm-lock.yaml` committed and CI uses `--frozen-lockfile`
- `allowBuilds` map present and documented in `pnpm-workspace.yaml`
- For publishers: OIDC workflow added (SHA-pinned actions, no `NODE_AUTH_TOKEN`), provenance automatic via OIDC (no `--provenance` flag), FIDO 2FA confirmed

## References

- `references/layer1-baseline.md` — `.npmrc` config, pinning, lockfile, CI command
- `references/layer2-pnpm-hardening.md` — `minimumReleaseAge`, `allowBuilds`, `trustPolicy`, audit + overrides
- `references/layer3-publishing.md` — OIDC trusted publishing workflow, provenance, FIDO 2FA
- Cross-ref: `github-actions` skill (OIDC publish workflow, CI install gate)
- Cross-ref: `docker` skill (avoid running untrusted install scripts in build images)
- Cross-ref: `dotnet-security` skill (NuGet supply-chain counterpart)
