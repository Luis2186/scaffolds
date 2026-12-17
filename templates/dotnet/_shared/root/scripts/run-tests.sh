#!/usr/bin/env bash
# Builds once, then runs every test project. xUnit v3 projects are their own runner.
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
config="${1:-Debug}"

dotnet build -c "$config" --nologo

failed=0
for project in tests/*/*.csproj; do
  echo "== $(basename "$project" .csproj)"
  dotnet run --project "$project" -c "$config" --no-build || failed=1
done
exit "$failed"
