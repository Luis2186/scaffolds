# GitHub Actions — Security & Performance Reference

## SHA Pinning

Pin every third-party action to a full commit SHA. Floating tags (`@v3`, `@latest`) can be silently mutated to inject malicious code.

```yaml
# BAD — tag can be moved
- uses: actions/checkout@v4

# GOOD — immutable SHA with tag comment for human readability
- uses: actions/checkout@11bd71901bbe5b1630ceea73d27597364c9af683 # v4.2.2
```

**Finding the SHA:**
1. Go to the action's GitHub releases page.
2. Click the tag → copy the full commit SHA from the URL or `git log`.
3. Tools like [pin-github-action](https://github.com/mheap/pin-github-action) or `actionlint` can automate this.

---

## `permissions:` Model — Least Privilege

Declare permissions at the **job level**, not at the workflow level, so each job gets only what it needs.

```yaml
# Workflow-level default (restrictive baseline)
permissions:
  contents: read

jobs:
  test:
    permissions:
      contents: read          # enough for checkout
    # ...

  release:
    permissions:
      contents: write         # needs to push tags
      packages: write         # needs to push to GHCR
    # ...

  deploy:
    permissions:
      contents: read
      id-token: write         # OIDC — short-lived cloud token
    # ...
```

**Common permission scopes:**

| Scope | When needed |
|-------|-------------|
| `contents: read` | Checkout (default baseline) |
| `contents: write` | Push tags, create releases |
| `packages: write` | Push to GitHub Container Registry (GHCR) |
| `id-token: write` | OIDC federated identity for cloud |
| `pull-requests: write` | Post PR comments, labels |
| `checks: write` | Report check results |
| `statuses: write` | Set commit statuses |

---

## Secrets & OIDC

### GitHub Secrets (static)

```yaml
# Store in repo Settings → Secrets and variables → Actions
# Reference as:
env:
  MY_KEY: ${{ secrets.MY_KEY }}
```

Never pass secrets as positional arguments to `run:` steps — they appear in shell history. Use environment variables instead.

### OIDC Federated Identity (preferred for cloud deploys)

OIDC eliminates long-lived static credentials. The job receives a short-lived, scoped JWT from GitHub that the cloud provider exchanges for a temporary access token.

**Setup steps (Azure example):**
1. Create a federated credential on the Azure App Registration:
   - Issuer: `https://token.actions.githubusercontent.com`
   - Subject: `repo:my-org/my-repo:environment:production` (or branch/tag)
2. Grant the App Registration the minimum IAM role on the target resource.
3. In the workflow: `permissions: id-token: write` + `azure/login` action with `client-id`, `tenant-id`, `subscription-id` (no `client_secret`).

**AWS OIDC pattern:**
```yaml
- uses: aws-actions/configure-aws-credentials@e3dd6a429d7300a6a4c196c26e071d42e0343502 # v4.0.2
  with:
    role-to-assume: arn:aws:iam::123456789012:role/GitHubActionsRole
    aws-region: us-east-1
```

---

## Caching Strategy

### `setup-*` built-in cache (preferred)

Most official setup actions expose a `cache:` input — use it:

```yaml
- uses: actions/setup-dotnet@3e891b0cb619bf60e2c25674b222b8940e2c1c25 # v4.1.0
  with:
    dotnet-version: "9.x"
    cache: true              # caches ~/.nuget/packages keyed on global.json + lock files

- uses: actions/setup-node@cdca7365b2dadb8aad0a33bc7601856ffabcc48e # v4.3.0
  with:
    node-version: "22"
    cache: "pnpm"            # caches pnpm store keyed on pnpm-lock.yaml
```

### Manual `actions/cache` (when setup-* lacks caching)

```yaml
- name: Cache NuGet
  uses: actions/cache@5a3ec84eff668545956fd18022155c47e93e2684 # v4.2.3
  with:
    path: ~/.nuget/packages
    key: nuget-${{ runner.os }}-${{ hashFiles('**/packages.lock.json') }}
    restore-keys: |
      nuget-${{ runner.os }}-
```

**Key design rules:**
- Always include `runner.os` to avoid cross-OS cache pollution.
- Key on the lockfile hash (`hashFiles`), not a version string.
- Use `restore-keys:` as a fallback to get a warm (partial) cache when the lockfile changes.

---

## Concurrency — Cancel Superseded Runs

```yaml
concurrency:
  group: ${{ github.workflow }}-${{ github.ref }}
  cancel-in-progress: true    # cancels the older run when a new one starts for the same ref
```

**Do NOT cancel in-progress deploys:**
```yaml
# deploy.yml
concurrency:
  group: deploy-${{ github.ref }}
  cancel-in-progress: false   # finish the deploy; don't leave infra in a half-applied state
```

---

## Path Filters — Skip Unnecessary Jobs

Use `paths:` and `paths-ignore:` to avoid running expensive jobs when unrelated files change:

```yaml
on:
  pull_request:
    paths:
      - "api/**"
      - ".github/workflows/ci.yml"
```

```yaml
on:
  push:
    paths-ignore:
      - "docs/**"
      - "*.md"
```

**Caution:** when using path filters, required status checks must still be satisfied. Use a "skip" job pattern to satisfy the required check even when the workflow doesn't run:

```yaml
jobs:
  changes:
    runs-on: ubuntu-latest
    outputs:
      api: ${{ steps.filter.outputs.api }}
    steps:
      - uses: dorny/paths-filter@de90cc6fb38fc0963ad72b210f1f284cd68cea36 # v3.0.2
        id: filter
        with:
          filters: |
            api:
              - 'api/**'

  test:
    needs: changes
    if: needs.changes.outputs.api == 'true'
    # ...
```

---

## Branch Protection + Required Status Checks

Configure in repo **Settings → Branches → Add rule**:

- **Require status checks to pass before merging** — add the job names from `ci.yml` (e.g., `.NET build + test`, `Next.js lint + build`, `Architecture tests`).
- **Require branches to be up to date** — ensures the CI ran against the merge commit.
- **Restrict pushes to main** — force all changes through PRs.
- **Require pull request reviews** — at least one approver.

Architecture tests from `dotnet-testing` MUST be a required check — they enforce layering rules and are as critical as unit tests.

---

## `actionlint` — Workflow Linting

Install and run locally before pushing:

```bash
# macOS / Linux
brew install actionlint

# Windows (via scoop or go install)
go install github.com/rhysd/actionlint/cmd/actionlint@latest

# Run in repo root
actionlint
```

`actionlint` catches: incorrect expression syntax, invalid event names, undefined secrets/inputs, missing `shell:` in composite actions, and more.
