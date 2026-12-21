#!/usr/bin/env bash
# Runs before Claude runs a shell command. It refuses commands that destroy work no one can recover
# and commands that print a .env file, whose secrets would then sit in the conversation.
. "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

command="$(json_value command)"

matches() { printf '%s' "$command" | grep -qE -e "$1"; }

if matches 'git[[:space:]]+push([[:space:]].*)?[[:space:]](-f|--force|--force-with-lease|--force-if-includes|\+[^[:space:]]+)([[:space:]=]|$)'; then
  block "Refused: a force push rewrites history others may have. Push normally, or ask the person to do it."
fi

if matches 'git[[:space:]]+reset([[:space:]].*)?[[:space:]]--hard([[:space:]]|$)'; then
  block "Refused: 'git reset --hard' throws away uncommitted work. Use 'git stash' or ask the person first."
fi

# rm with both -r and -f, whose target is outside the project: absolute, in the home folder, or above (..).
if matches '(^|[;&|[:space:]])rm[[:space:]]' &&
  matches '[[:space:]]-[a-zA-Z]*r|--recursive' && matches '[[:space:]]-[a-zA-Z]*f|--force' &&
  matches '[[:space:]](/|~|\$HOME|[A-Za-z]:[\\/]|\.\.)'; then
  block "Refused: 'rm -rf' on a path outside the project. Delete only inside the project, with a relative path."
fi

# A command that reads a .env file. Creating one (cp .env.example .env) is allowed.
if matches '(^|[;&|[:space:]])(cat|less|more|head|tail|bat|grep|rg|awk|sed|source|\.|xxd|od|strings|base64|type|Get-Content)[[:space:]]' &&
  printf '%s' "$command" | grep -oE '[^[:space:]"'"'"'=]*\.env(\.[A-Za-z0-9_-]+)?' | grep -qvE '\.env\.example$'; then
  if ! matches '^[[:space:]]*cp[[:space:]]'; then
    block "Refused: the command reads a .env file, and its secrets would end up in the conversation." \
      "Read .env.example to see the names, and ask the person for a value if you need one."
  fi
fi

exit 0
