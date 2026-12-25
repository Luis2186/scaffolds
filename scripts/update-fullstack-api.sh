#!/usr/bin/env bash
# Writes again the OpenAPI documents and clients that new projects with --web start with. Run it after changing the
# endpoints of an example, orval or its settings. scripts/test-templates.sh fails when they are not up to date.
# Requires the .NET 10 SDK or later, Node.js, pnpm and Git.
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
repo="$PWD"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

update() {
  local template="$1" target="$2" sample="$3" name="Acme.Update" folder="$work/$1$3"
  mkdir "$folder" && cd "$folder"
  node "$repo/packaging/create.js" "$template" "$name" --web react-spa ${sample:+"$sample"} >/dev/null
  bash "$name/scripts/generate-api.sh" >"$folder/log" 2>&1 || { cat "$folder/log"; return 1; }
  rm -rf "$target/openapi" "$target/frontend/src/shared/api/generated"
  mkdir -p "$target/openapi" "$target/frontend/src/shared/api"
  sed "s/$name/App.Template/g" "$name/openapi/v1.json" >"$target/openapi/v1.json"
  cp -R "$name/frontend/src/shared/api/generated" "$target/frontend/src/shared/api/generated"
}

for template in dotnet-layered dotnet-clean dotnet-vsa dotnet-modular; do
  mkdir -p "templates/fullstack-samples/$template"
  (update "$template" "$repo/templates/fullstack-samples/$template" --sample) &
  pids+=($!)
done
# Without an example every template has the same document.
(update dotnet-clean "$repo/templates/fullstack" "") &
pids+=($!)
# Waits for all of them, because leaving deletes the folder that they use.
failed=0
for pid in "${pids[@]}"; do wait "$pid" || failed=1; done
exit "$failed"
