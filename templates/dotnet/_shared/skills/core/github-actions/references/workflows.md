# GitHub Actions — Workflow Examples

## 1. `ci.yml` — PR gate for a .NET + Next.js monorepo

```yaml
# .github/workflows/ci.yml
name: CI

on:
  pull_request:
    branches: [main]
  push:
    branches: [main]

concurrency:
  group: ${{ github.workflow }}-${{ github.ref }}
  cancel-in-progress: true

permissions:
  contents: read

jobs:
  # ── .NET API ──────────────────────────────────────────────
  dotnet:
    name: .NET build + test
    runs-on: ubuntu-latest
    permissions:
      contents: read

    steps:
      - name: Checkout
        uses: actions/checkout@11bd71901bbe5b1630ceea73d27597364c9af683 # v4.2.2

      - name: Setup .NET
        uses: actions/setup-dotnet@3e891b0cb619bf60e2c25674b222b8940e2c1c25 # v4.1.0
        with:
          dotnet-version: "9.x"
          cache: true                      # built-in NuGet cache keyed on global.json + lock files

      - name: Restore
        run: dotnet restore --locked-mode

      - name: Build
        run: dotnet build --no-restore --configuration Release

      - name: Unit + integration tests
        run: dotnet test --no-build --configuration Release --logger "github;annotations=true"

      - name: Architecture tests
        # Enforces layer dependency rules via NetArchTest — required CI gate (see dotnet-testing)
        run: dotnet test tests/ArchitectureTests --no-build --configuration Release

      - name: Dependency vulnerability scan
        # Fails the job if any package has a known vulnerability (see dotnet-security)
        run: dotnet list package --vulnerable --include-transitive

  # ── Next.js frontend ──────────────────────────────────────
  nextjs:
    name: Next.js lint + build
    runs-on: ubuntu-latest
    permissions:
      contents: read

    steps:
      - name: Checkout
        uses: actions/checkout@11bd71901bbe5b1630ceea73d27597364c9af683 # v4.2.2

      # pnpm/action-setup MUST run before setup-node so the pnpm cache can resolve
      - name: Install pnpm
        uses: pnpm/action-setup@a7487c7e89a18df4991f7f222e4898a00d66ddda # v4.1.0
        with:
          version: "11"

      - name: Setup Node
        uses: actions/setup-node@cdca7365b2dadb8aad0a33bc7601856ffabcc48e # v4.3.0
        with:
          node-version: "22"
          cache: "pnpm"

      - name: Install dependencies
        run: pnpm install --frozen-lockfile

      - name: Lint
        run: pnpm lint

      - name: Type check
        run: pnpm tsc --noEmit

      - name: Build
        run: pnpm build
```

---

## 2. Reusable workflow — `workflow_call`

```yaml
# .github/workflows/_dotnet-build.yml
name: Reusable — .NET build

on:
  workflow_call:
    inputs:
      dotnet-version:
        type: string
        default: "9.x"
      configuration:
        type: string
        default: Release
    secrets:
      NUGET_TOKEN:
        required: false

permissions:
  contents: read

jobs:
  build:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@11bd71901bbe5b1630ceea73d27597364c9af683 # v4.2.2

      - uses: actions/setup-dotnet@3e891b0cb619bf60e2c25674b222b8940e2c1c25 # v4.1.0
        with:
          dotnet-version: ${{ inputs.dotnet-version }}
          cache: true

      - run: dotnet restore --locked-mode
      - run: dotnet build --no-restore --configuration ${{ inputs.configuration }}
      - run: dotnet test --no-build --configuration ${{ inputs.configuration }}
```

**Calling the reusable workflow:**

```yaml
jobs:
  build:
    uses: my-org/shared-workflows/.github/workflows/_dotnet-build.yml@abc123def456 # pin the caller too
    with:
      dotnet-version: "9.x"
    secrets:
      NUGET_TOKEN: ${{ secrets.NUGET_TOKEN }}
```

---

## 3. Composite action — repeated step sequence

```yaml
# .github/actions/setup-dotnet-cached/action.yml
name: Setup .NET with cache
description: Checkout + setup .NET + restore NuGet cache

inputs:
  dotnet-version:
    description: .NET SDK version
    default: "9.x"

runs:
  using: composite
  steps:
    - name: Checkout
      uses: actions/checkout@11bd71901bbe5b1630ceea73d27597364c9af683 # v4.2.2

    - name: Setup .NET
      uses: actions/setup-dotnet@3e891b0cb619bf60e2c25674b222b8940e2c1c25 # v4.1.0
      with:
        dotnet-version: ${{ inputs.dotnet-version }}
        cache: true

    - name: Restore
      run: dotnet restore --locked-mode
      shell: bash
```

**Using the composite action from any workflow in the same repo:**

```yaml
steps:
  - uses: ./.github/actions/setup-dotnet-cached
    with:
      dotnet-version: "9.x"
```

---

## 4. `deploy.yml` — deploy with environments + OIDC (Azure example)

```yaml
# .github/workflows/deploy.yml
name: Deploy

on:
  push:
    branches: [main]

concurrency:
  group: deploy-${{ github.ref }}
  cancel-in-progress: false   # never cancel an in-flight deploy

permissions:
  contents: read
  id-token: write   # required for OIDC — grants the job a short-lived token

jobs:
  deploy-staging:
    name: Deploy → Staging
    runs-on: ubuntu-latest
    environment: staging        # maps to a GitHub Environment with protection rules

    steps:
      - uses: actions/checkout@11bd71901bbe5b1630ceea73d27597364c9af683 # v4.2.2

      - name: Login to Azure via OIDC
        uses: azure/login@a65d910e8af852a8061c627c456678983e180302 # v2.2.0
        with:
          client-id: ${{ vars.AZURE_CLIENT_ID }}        # non-secret — stored as env variable
          tenant-id: ${{ vars.AZURE_TENANT_ID }}
          subscription-id: ${{ vars.AZURE_SUBSCRIPTION_ID }}
          # No client_secret — OIDC issues a short-lived federated token instead

      - name: Build & push Docker image
        # See `docker` skill for image build conventions
        run: |
          az acr build \
            --registry ${{ vars.ACR_NAME }} \
            --image api:${{ github.sha }} \
            .

      - name: Deploy to Azure Container Apps
        run: |
          az containerapp update \
            --name my-api \
            --resource-group ${{ vars.RG_NAME }} \
            --image ${{ vars.ACR_NAME }}.azurecr.io/api:${{ github.sha }}

  deploy-production:
    name: Deploy → Production
    needs: deploy-staging
    runs-on: ubuntu-latest
    environment: production     # requires manual approval via GitHub Environment protection rule

    steps:
      - uses: actions/checkout@11bd71901bbe5b1630ceea73d27597364c9af683 # v4.2.2

      - name: Login to Azure via OIDC
        uses: azure/login@a65d910e8af852a8061c627c456678983e180302 # v2.2.0
        with:
          client-id: ${{ vars.AZURE_CLIENT_ID }}
          tenant-id: ${{ vars.AZURE_TENANT_ID }}
          subscription-id: ${{ vars.AZURE_SUBSCRIPTION_ID }}

      - name: Promote image to production slot
        run: |
          az containerapp update \
            --name my-api-prod \
            --resource-group ${{ vars.RG_NAME_PROD }} \
            --image ${{ vars.ACR_NAME }}.azurecr.io/api:${{ github.sha }}
```
