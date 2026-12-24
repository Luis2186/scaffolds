#!/usr/bin/env bash
# Writes the OpenAPI document of the API, and from it the client of the frontend. Run it after changing an endpoint.
# With --check it fails when they are not the ones committed or staged in Git, as CI does.
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
case "${1:-}" in
  '' | --check) ;;
  *) echo "Usage: bash scripts/generate-api.sh [--check]" >&2; exit 2 ;;
esac
generated=(openapi frontend/src/shared/api/generated)

# A build that finds nothing to compile would not write the document.
dotnet build backend/src/App.Template.Api --nologo -v quiet --no-incremental
[ -d frontend/node_modules ] || pnpm --dir frontend install --frozen-lockfile
pnpm --dir frontend generate:api

[ "${1:-}" = --check ] || exit 0
status="$(git status --porcelain --untracked-files=all -- "${generated[@]}")" # alone, so that a failure of Git ends this
# The second letter of each line is what is not staged.
changes="$(grep -v '^. ' <<<"$status" || true)"
[ -z "$changes" ] || {
  git diff -- "${generated[@]}"
  echo "The API changed and its client did not. Run 'bash scripts/generate-api.sh' and commit:" >&2
  echo "$changes" >&2
  exit 1
}
