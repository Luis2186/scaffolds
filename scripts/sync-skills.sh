#!/usr/bin/env bash
# Refreshes the skills bundled with the templates from the global library.
# To bundle a new skill, create its folder under templates/dotnet/_shared/skills/<group>/ and run this.
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
library="${1:-$HOME/.claude/skills}"

for target in templates/dotnet/_shared/skills/*/*/; do
  name="$(basename "$target")"
  if [ ! -f "$library/$name/SKILL.md" ]; then
    echo "skip $name: not in $library"
    continue
  fi
  rm -rf "$target"
  cp -rL "$library/$name" "${target%/}"
done
git status --short templates/dotnet/_shared/skills
