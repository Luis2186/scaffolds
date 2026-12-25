# CI jobs

Follow the `github-actions` skill: pin actions by SHA, least-privilege `permissions`. Actions below are written by tag for readability; replace each tag with its SHA.

## API repo: document is stale

```yaml
api-contract:
  runs-on: ubuntu-latest
  permissions: { contents: read }
  steps:
    - uses: actions/checkout@v7
    - uses: actions/setup-dotnet@v5
      with: { global-json-file: global.json }
    - run: dotnet build --configuration Release
    - run: git diff --exit-code -- openapi/
```

If the build rewrote `openapi/v1.json`, the committed copy was stale and the job fails.

## API repo: breaking change

```yaml
api-breaking:
  if: github.event_name == 'pull_request'
  runs-on: ubuntu-latest
  permissions: { contents: read, pull-requests: write }
  steps:
    - uses: actions/checkout@v7
    - run: git fetch --depth=1 origin ${{ github.base_ref }}
    - uses: oasdiff/oasdiff-action/breaking@v0
      with:
        base: origin/${{ github.base_ref }}:openapi/v1.json
        revision: HEAD:openapi/v1.json
        fail-on: ERR
```

`oasdiff` is Apache-2.0; its action supports `breaking`, `changelog`, `diff` and `validate`, and `fail-on` of `ERR`, `WARN` or `MISSING-VERSION-BUMP`. Pin the action to a release tag or SHA instead of `@v0`. Check the 3.1 support page of oasdiff for the document you emit.

## React repo: client is stale

```yaml
client-stale:
  runs-on: ubuntu-latest
  permissions: { contents: read }
  steps:
    - uses: actions/checkout@v7
    - uses: pnpm/action-setup@v4
    - uses: actions/setup-node@v6
      with: { node-version: 24, cache: pnpm }
    - run: pnpm install --frozen-lockfile
    - run: pnpm generate:api
    - run: git add --intent-to-add . && git diff --exit-code -- src/shared/api/generated
```

For separate repos, the `generate:api` input is the document of a pinned API release; bumping that pin is the PR that changes the client.
