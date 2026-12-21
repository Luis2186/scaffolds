#!/usr/bin/env bash
# Tests the Claude Code hooks shipped in the templates: each case sends an event and checks the exit code.
# 2 means the hook refused and told Claude why; 0 means it let the action through.
set -uo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
hooks="${1:-templates/react/_shared/root/.claude/hooks}"
hooks="$(cd "$hooks" && pwd)"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
failed=0

# expect <code> <hook> <description> <event JSON>
expect() {
  local code
  (cd "$work/project" && printf '%s' "$4" | CLAUDE_PROJECT_DIR="$work/project" bash "$hooks/$2.sh" >/dev/null 2>&1)
  code=$?
  if [ "$code" != "$1" ]; then
    echo "FAIL $2: $3 (exit $code, expected $1)"
    failed=1
  fi
}

write() { printf '{"tool_name":"Write","tool_input":{"file_path":"%s","content":"%s"}}' "$1" "$2"; }
edit() { printf '{"tool_name":"Edit","tool_input":{"file_path":"%s","old_string":"%s","new_string":"%s"}}' "$1" "$2" "$3"; }
run() { printf '{"tool_name":"Bash","tool_input":{"command":"%s"}}' "$1"; }
read_file() { printf '{"tool_name":"Read","tool_input":{"file_path":"%s"}}' "$1"; }

mkdir -p "$work/project"
p="$work/project"

# Secrets are built here from parts, so this file holds none.
aws="AKIA""ABCDEFGHIJKLMNOP"
github="ghp_""abcdefghijklmnopqrstuvwxyz0123456789"
key="-----BEGIN ""RSA PRIVATE KEY-----"

expect 2 before-edit "an AWS key in a new file" "$(write "$p/a.ts" "const key = '$aws';")"
expect 2 before-edit "a GitHub token in an edit" "$(edit "$p/a.ts" "x" "token: $github")"
expect 2 before-edit "a private key" "$(write "$p/id_rsa" "$key")"
expect 0 before-edit "removing a token" "$(edit "$p/a.ts" "token: $github" "token: readFromEnv()")"
expect 0 before-edit "ordinary code" "$(write "$p/a.ts" "export const answer = 42;")"
expect 0 before-edit "the local development password" "$(write "$p/appsettings.json" "Host=localhost;Password=postgres")"
expect 0 before-edit "a password placeholder" "$(write "$p/appsettings.json" "Host=db;Password=\${DB_PASSWORD}")"
expect 2 before-edit "a real password" "$(write "$p/appsettings.json" "Host=db;Password=S3cret-2024")"
expect 2 before-edit "the pnpm lockfile" "$(edit "$p/pnpm-lock.yaml" "a" "b")"
expect 2 before-edit "the NuGet lockfile" "$(write "$p/src/packages.lock.json" "{}")"
expect 2 before-edit "the model snapshot" "$(edit "$p/src/Migrations/AppDbContextModelSnapshot.cs" "a" "b")"
expect 2 before-edit "a Windows path to the lockfile" "$(edit 'D:\\\\app\\\\pnpm-lock.yaml' "a" "b")"

# A migration on main is refused; a new one is not.
(cd "$p" && git init -q -b main && mkdir -p src/Migrations && echo "class Init {}" >src/Migrations/0001_Init.cs &&
  git -c core.autocrlf=false add . && git -c user.name=t -c user.email=t@t -c core.autocrlf=false commit -qm init && git checkout -qb feature)
expect 2 before-edit "a migration already on main" "$(edit "$p/src/Migrations/0001_Init.cs" "Init" "Start")"
expect 0 before-edit "a new migration" "$(write "$p/src/Migrations/0002_AddName.cs" "class AddName {}")"

expect 2 before-command "a force push" "$(run "git push --force origin main")"
expect 2 before-command "a short force push" "$(run "git push -f")"
expect 2 before-command "a force push with lease" "$(run "git push --force-with-lease origin feature")"
expect 2 before-command "a force push by refspec" "$(run "git push origin +main")"
expect 0 before-command "a normal push" "$(run "git push -u origin feature")"
expect 2 before-command "a hard reset" "$(run "git reset --hard HEAD~1")"
expect 0 before-command "a soft reset" "$(run "git reset --soft HEAD~1")"
expect 2 before-command "rm -rf on an absolute path" "$(run "rm -rf /tmp/other")"
expect 2 before-command "rm -rf above the project" "$(run "rm -rf ../other")"
expect 2 before-command "rm -rf in the home folder" "$(run "rm -rf ~/projects")"
expect 2 before-command "rm -r -f on a drive" "$(run "rm -r -f C:/work")"
expect 0 before-command "rm -rf inside the project" "$(run "rm -rf node_modules dist")"
expect 0 before-command "rm of one file" "$(run "rm /tmp/notes.txt")"
expect 2 before-command "printing .env" "$(run "cat .env")"
expect 2 before-command "printing .env.local" "$(run "cat apps/web/.env.local")"
expect 2 before-command "searching .env" "$(run "grep API_KEY .env")"
expect 2 before-command "loading .env" "$(run "source .env && pnpm dev")"
expect 0 before-command "printing .env.example" "$(run "cat .env.example")"
expect 0 before-command "creating .env from the example" "$(run "cp .env.example .env")"
expect 0 before-command "a command with quotes" "$(run 'git commit -m \"fix: a \\\"quoted\\\" title\"')"

expect 2 before-read ".env" "$(read_file "$p/.env")"
expect 2 before-read ".env.production" "$(read_file "$p/.env.production")"
expect 2 before-read "a Windows path to .env" "$(read_file 'D:\\\\app\\\\.env')"
expect 0 before-read ".env.example" "$(read_file "$p/.env.example")"
expect 0 before-read "a file named like env" "$(read_file "$p/src/env.ts")"

expect 0 after-edit "a file outside the project" "$(write "$work/elsewhere.ts" "x")"
expect 0 after-edit "a file of no checked type" "$(write "$p/notes.md" "x")"

# The stop check runs scripts/run-tests.sh of a .NET project: here a fake that passes or fails on demand.
mkdir -p "$p/scripts" && touch "$p/App.slnx"
printf 'exit "$(cat "%s/result")"\n' "$work" >"$p/scripts/run-tests.sh"
echo 1 >"$work/result"
(cd "$p" && git -c core.autocrlf=false add . && git -c user.name=t -c user.email=t@t -c core.autocrlf=false commit -qm tooling)
stop='{"hook_event_name":"Stop","stop_hook_active":false}'
again='{"hook_event_name":"Stop","stop_hook_active":true}'
expect 0 before-stop "nothing changed" "$stop"
echo "class Order {}" >"$p/src/Order.cs"
expect 2 before-stop "code changed and the tests fail" "$stop"
expect 0 before-stop "sent back once and nothing changed since" "$again"
echo "class Order { }" >"$p/src/Order.cs"
expect 2 before-stop "a new change and the tests still fail" "$again"
echo 0 >"$work/result"
echo "class Order { int Id; }" >"$p/src/Order.cs"
expect 0 before-stop "code changed and the tests pass" "$stop"
echo 1 >"$work/result"
expect 0 before-stop "the same state already passed" "$stop"
rm -rf "$p/.git"
expect 0 before-stop "a folder without Git" "$stop"

[ "$failed" = 0 ] && echo "PASS hooks" || { echo "FAIL hooks"; exit 1; }
