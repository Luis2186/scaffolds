#!/usr/bin/env bash
# Installs the skills of this repository in Claude Code, for every project of this user.
# To update them, run the newest version again. Edit them in the repository: the installed copy is replaced.
# Usage: install-skills.sh [folder]   (default: ~/.claude/skills)
set -euo pipefail
target="${1:-$HOME/.claude/skills}"
mkdir -p "$target"
target="$(cd "$target" && pwd)" # before changing folder, so that a relative path works
cd "$(dirname "${BASH_SOURCE[0]}")/.."

# The line "author: scaffolds" in SKILL.md marks a skill as ours, so it can be replaced. Do not change it.
is_ours() { grep -qE "^ +author: scaffolds"$'\r'"?$" "$1/SKILL.md" 2>/dev/null; }

# The new copy is prepared here and the old one waits here until the new one is in place.
# If something fails in between, the old one goes back.
staging="$(mktemp -d "$target/.installing-XXXXXX")"
mkdir "$staging/new" "$staging/old"
finish() {
  for old in "$staging"/old/*/; do
    [ ! -d "$old" ] || [ -e "$target/$(basename "$old")" ] || mv "$old" "$target/"
  done
  rm -rf "$staging"
}
trap finish EXIT

echo "Installing in $target"
skipped=0
for skill in skills/*/; do
  name="$(basename "$skill")"
  state=installed
  if [ -e "$target/$name" ]; then
    if diff -rq "$skill" "$target/$name" >/dev/null; then
      echo "unchanged $name"
      continue
    fi
    if ! is_ours "$target/$name"; then
      echo "SKIPPED $name: there is another skill with that name" >&2
      skipped=1
      continue
    fi
    state=updated
  fi
  cp -r "${skill%/}" "$staging/new/$name"
  [ "$state" = installed ] || mv "$target/$name" "$staging/old/$name"
  mv "$staging/new/$name" "$target/$name"
  echo "$state $name"
done
exit "$skipped"
