#!/usr/bin/env bash
# Runs after Claude writes or edits a file, and checks that file with the project's own tools:
# oxlint for TypeScript and JavaScript, the build (with its analyzers) for C#. The rules live in those tools.
. "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

root="${CLAUDE_PROJECT_DIR:-$PWD}"
root="${root//\\//}"
path="$(json_path file_path)"

# Files outside the project, such as a scratch file, are not this project's business.
[[ "$path" == "$root"/* ]] || exit 0

case "$path" in
  *.ts | *.tsx | *.js | *.mjs | *.cjs)
    # The oxlint the project installed, whatever its package manager: the nearest one above the file, because the
    # frontend can be in its own folder. A project without it is not checked here.
    # A file that the config ignores is not an error (--no-error-on-unmatched-pattern).
    folder="${path%/*}"
    until [ -x "$folder/node_modules/.bin/oxlint" ]; do
      [[ "$folder" == "$root" || "$folder" != */* ]] && exit 0
      folder="${folder%/*}"
    done
    if ! output="$(cd "$folder" && node_modules/.bin/oxlint --deny-warnings --no-error-on-unmatched-pattern "$path" 2>&1)"; then
      block "oxlint found problems in $path. Fix them now:" "$(printf '%s\n' "$output" | tail -n 40)"
    fi
    ;;
  *.cs)
    # The project that holds the file: the nearest folder above it with a .csproj.
    folder="${path%/*}"
    until compgen -G "$folder/*.csproj" >/dev/null; do
      [[ "$folder" == "$root" || "$folder" != */* ]] && exit 0
      folder="${folder%/*}"
    done
    project="$(compgen -G "$folder/*.csproj" | head -n 1)"
    if ! output="$(dotnet build "$project" --nologo -v quiet -clp:NoSummary 2>&1)"; then
      # The compiler errors, or the end of the output when the build failed for another reason.
      errors="$(printf '%s\n' "$output" | grep -E ' error ' | sort -u | head -n 30)"
      [ -n "$errors" ] || errors="$(printf '%s\n' "$output" | tail -n 30)"
      block "The build of ${project##*/} failed after editing $path. Fix it now:" "$errors"
    fi
    ;;
esac

exit 0
