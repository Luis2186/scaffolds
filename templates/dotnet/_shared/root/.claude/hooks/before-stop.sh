#!/usr/bin/env bash
# Runs when Claude is about to finish. If code changed, the project's checks must pass first:
# lint, types and tests for React, build and every test project for .NET.
# It needs Git to know what changed. A state that already passed is not checked again.
. "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

root="${CLAUDE_PROJECT_DIR:-$PWD}"
cd "$root" || exit 0
git rev-parse --git-dir >/dev/null 2>&1 || exit 0

changes="$(git status --porcelain --untracked-files=all)"
printf '%s\n' "$changes" | grep -qE '\.(cs|csproj|props|slnx|ts|tsx|js|mjs|cjs|json|css)"?$' || exit 0

# A fingerprint of the working tree: changed files, their diff and the content of new files.
state="$({
  printf '%s\n' "$changes"
  git diff HEAD
  git ls-files -z --others --exclude-standard | while IFS= read -r -d '' file; do git hash-object -- "$file"; done
} | git hash-object --stdin)"
git_dir="$(git rev-parse --git-dir)"
[ "$(cat "$git_dir/claude-checks-passed" 2>/dev/null)" = "$state" ] && exit 0

# Claude was already sent back once and changed nothing since: let it stop instead of looping.
if printf '%s' "$input" | grep -qE '"stop_hook_active"[[:space:]]*:[[:space:]]*true' &&
  [ "$(cat "$git_dir/claude-checks-failed" 2>/dev/null)" = "$state" ]; then
  exit 0
fi

# The checks of the project: its lint, typecheck and test scripts, with its package manager; or its .NET tests.
if [ -f package.json ]; then
  runner="npm run"
  [ -f yarn.lock ] && runner="yarn run"
  [ -f pnpm-lock.yaml ] && runner="pnpm run"
  checks=""
  for script in lint typecheck test; do
    grep -qE "\"$script\"[[:space:]]*:" package.json && checks="${checks:+$checks && }$runner $script"
  done
  [ -n "$checks" ] || exit 0
elif [ -f scripts/run-tests.sh ]; then
  checks="bash scripts/run-tests.sh"
elif compgen -G "*.slnx" >/dev/null || compgen -G "*.sln" >/dev/null; then
  checks="dotnet test"
else
  exit 0
fi

if output="$(bash -c "$checks" 2>&1)"; then
  printf '%s\n' "$state" >"$git_dir/claude-checks-passed"
  exit 0
fi

printf '%s\n' "$state" >"$git_dir/claude-checks-failed"
block "The project's checks failed ($checks). Fix them before finishing, or tell the person what blocks you:" \
  "$(printf '%s\n' "$output" | tail -n 60)"
