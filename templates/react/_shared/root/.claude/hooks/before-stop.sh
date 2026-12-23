#!/usr/bin/env bash
# Runs when Claude is about to finish. If code changed, the project's checks must pass first:
# lint, types and tests for React, build and every test project for .NET.
# It needs Git to know what changed. A state that already passed is not checked again.
. "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

root="${CLAUDE_PROJECT_DIR:-$PWD}"
cd "$root" || exit 0
git rev-parse --git-dir >/dev/null 2>&1 || exit 0

changes="$(git status --porcelain --untracked-files=all)"
printf '%s\n' "$changes" | grep -qE '\.(cs|csproj|props|targets|slnx|ts|tsx|js|mjs|cjs|json|css)"?$' || exit 0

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

# The checks of a folder: its lint, typecheck and test scripts, with its package manager; or its .NET tests.
checks_of() (
  cd "$1" || exit 0
  if [ -f package.json ]; then
    runner="npm run"
    [ -f yarn.lock ] && runner="yarn run"
    [ -f pnpm-lock.yaml ] && runner="pnpm run"
    scripts="$(node -e 'const s = JSON.parse(require("fs").readFileSync("package.json", "utf8")).scripts ?? {};
      console.log(["lint", "typecheck", "test"].filter((name) => typeof s[name] === "string").join(" "))' 2>/dev/null)"
    checks=""
    for script in $scripts; do checks="${checks:+$checks && }$runner $script"; done
    printf '%s' "$checks"
  elif [ -f scripts/run-tests.sh ]; then
    printf 'bash scripts/run-tests.sh'
  else
    # dotnet test needs to know which solution: with none, or several, there is nothing certain to run.
    mapfile -t solutions < <(compgen -G "*.sln"; compgen -G "*.slnx")
    [ "${#solutions[@]}" = 1 ] && printf 'dotnet test "%s"' "${solutions[0]}"
  fi
)

checks="$(checks_of .)"
if [ -z "$checks" ] && [ ! -f package.json ]; then
  # The parts of the project are in folders, such as backend and frontend: check the ones that changed.
  for folder in */; do
    folder="${folder%/}"
    printf '%s\n' "$changes" | grep -qE "(^.. |-> )\"?$folder/.*\.(cs|csproj|props|targets|slnx|ts|tsx|js|mjs|cjs|json|css)\"?\$" || continue
    part="$(checks_of "$folder")"
    [ -z "$part" ] || checks="${checks:+$checks && }(cd \"$folder\" && $part)"
  done
fi
[ -n "$checks" ] || exit 0

if output="$(bash -c "$checks" 2>&1)"; then
  printf '%s\n' "$state" >"$git_dir/claude-checks-passed"
  exit 0
fi

printf '%s\n' "$state" >"$git_dir/claude-checks-failed"
block "The project's checks failed ($checks). Fix them before finishing, or tell the person what blocks you:" \
  "$(printf '%s\n' "$output" | tail -n 60)"
