---
name: github-actions
description: "Trigger: GitHub Actions, CI/CD, workflow, pipeline, .github/workflows, reusable workflow, composite action, deploy, secrets. CI/CD automation with GitHub Actions."
license: MIT
metadata:
  author: community-adapted
  version: "1.0"
---

## Activation Contract

Activate when the task involves: writing or reviewing `.github/workflows/` files, designing CI/CD pipelines, setting up reusable workflows, composite actions, deployment pipelines, secrets management, OIDC auth, branch protection, caching strategy, or any GitHub Actions automation.

Do not activate for project-specific test conventions (see `dotnet-testing`) or Docker image internals (see `docker`). Cross-reference those skills; never duplicate their content here.

## Hard Rules

1. **Many small focused workflows** — `ci.yml` (lint + test), `deploy.yml`, `release.yml`. NEVER one monolithic YAML that does everything.
2. **Reusable workflows for shared pipelines** — `on: workflow_call` for logic shared across repos. Composite actions for repeated step sequences within a repo.
3. **PIN third-party actions to a full commit SHA** — never `@latest`, never floating tags (`@v3`). Use `actions/checkout@11bd71901bbe5b1630ceea73d27597364c9af683` style.
4. **Secrets via GitHub Secrets or OIDC** — NEVER hardcode credentials. Use `${{ secrets.X }}` or OIDC federated identity for cloud auth.
5. **`permissions:` block per job** — always declare least-privilege. Default to `contents: read`. Add only what the job actually needs.
6. **`concurrency:` on every PR workflow** — cancel superseded runs (`cancel-in-progress: true`) to save minutes and avoid race conditions.
7. **Cache dependencies** — use `actions/cache` or the built-in caching in `setup-dotnet`, `setup-node`, etc. Always key on the lockfile hash.
8. **Tests + lint + build are a REQUIRED gate on PRs** — branch protection enforces required status checks. The pipeline fails if any step fails, including architecture tests (cross-ref `dotnet-testing`).
9. **Dependency/security scanning in CI** — run `dotnet list package --vulnerable` and/or Dependabot on schedule (cross-ref `dotnet-security`).
10. **Matrix for multi-version builds** — use `strategy.matrix` when supporting multiple runtimes or OSes; keep matrix small to limit spend.
11. **OIDC over long-lived credentials for cloud deploys** — configure `id-token: write` + cloud OIDC trust; eliminates rotating static keys.

## Decision Gates

| Need | Action |
|------|--------|
| Logic shared across multiple repos | Reusable workflow (`on: workflow_call`) |
| Steps repeated in multiple jobs in one repo | Composite action (`action.yml`) |
| Deploy to cloud (Azure, AWS, GCP) | OIDC federated identity — no static secrets |
| Third-party action | Pin to full SHA; review before adding |
| Multi-runtime or OS matrix | `strategy.matrix` — keep combinations ≤6 |
| Workflow examples, full YAML | See [references/workflows.md](references/workflows.md) |
| SHA pinning, permissions, caching detail | See [references/security-and-perf.md](references/security-and-perf.md) |

## Execution Steps

1. Identify the scope: is this a new pipeline, a fix, or a refactor?
2. Split by concern — one workflow file per lifecycle event (PR checks, deploy, release, nightly scan).
3. Start with `permissions: contents: read` at the top; add scopes per job only as needed.
4. Add `concurrency` group keyed on `github.workflow + github.ref`.
5. Pin every third-party action to a full commit SHA (check current SHA on GitHub).
6. Wire caching via `setup-*` built-in or `actions/cache` keyed on lockfile hash.
7. For test jobs: ensure arch-tests and unit/integration tests all run and are required checks.
8. For deploy jobs: use `environment:` + OIDC; never pass secrets as plain env vars to untrusted actions.
9. Validate with `actionlint` locally before pushing.

## Output Contract

- Each workflow file is focused, named by concern (`ci.yml`, `deploy.yml`, `release.yml`).
- All third-party actions pinned to full SHA with a comment showing the tag it corresponds to.
- `permissions:` declared at job level; no wildcard `write-all`.
- `concurrency:` present on every PR-triggered workflow.
- Caching configured with a lockfile-based key.
- Required status checks documented or noted for branch protection setup.

## References

- [references/workflows.md](references/workflows.md) — complete CI workflow for .NET + Next.js monorepo; reusable workflow; composite action; deploy with OIDC
- [references/security-and-perf.md](references/security-and-perf.md) — SHA pinning, permissions model, secrets/OIDC, caching strategy, concurrency, path filters, branch protection
