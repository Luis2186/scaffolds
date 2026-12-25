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
expect 2 before-edit "the generated client" "$(edit "$p/src/shared/api/generated/client.ts" "a" "b")"
expect 2 before-edit "the generated OpenAPI document" "$(edit "$p/openapi/v1.json" "a" "b")"
expect 0 before-edit "the code beside the generated client" "$(edit "$p/src/shared/api/problem.ts" "a" "b")"
expect 0 before-edit "ordinary code" "$(write "$p/a.ts" "export const answer = 42;")"
expect 0 before-edit "the local development password" "$(write "$p/appsettings.json" "Host=localhost;Password=postgres")"
expect 0 before-edit "a password placeholder" "$(write "$p/appsettings.json" "Host=db;Password=\${DB_PASSWORD}")"
expect 2 before-edit "a real password" "$(write "$p/appsettings.json" "Host=db;Password=S3cret-2024")"
expect 2 before-edit "a real password after a semicolon and a space" "$(write "$p/appsettings.json" "Host=db; Password=S3cret-2024")"
expect 2 before-edit "a real password in a prefixed key" "$(write "$p/compose.yml" "POSTGRES_PASSWORD=S3cret-2024")"
expect 0 before-edit "a variable named like a password" "$(write "$p/a.ts" "const newPassword=readInput();")"
expect 0 before-edit "a placeholder in .env.example" "$(write "$p/.env.example" "DB_PASSWORD=your-password")"
expect 0 before-edit "a password in a query string" "$(write "$p/a.ts" "const url = base + '?password=' + value;")"
expect 2 before-edit "a token in the second edit of a MultiEdit" \
  "$(printf '{"tool_name":"MultiEdit","tool_input":{"file_path":"%s","edits":[{"old_string":"a","new_string":"b"},{"old_string":"c","new_string":"%s"}]}}' "$p/a.ts" "$github")"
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
expect 2 before-command "creating .env and then printing it" "$(run "cp .env.example .env && cat .env")"
expect 2 before-command "printing .env on a second line" "$(run 'echo start\\ncat .env')"
expect 2 before-command "reading .env from code" "$(run "node -e \\\"require('fs').readFileSync('.env')\\\"")"
expect 2 before-command "rm -rf on a quoted absolute path" "$(run 'rm -rf \"/tmp/other\"')"
expect 2 before-command "rm -rf with sudo" "$(run "sudo rm -rf /")"
expect 2 before-command "rm -rf after sudo options" "$(run "sudo -u admin rm -rf /srv")"
expect 2 before-command "rm -rf after a variable" "$(run "FOO=1 rm -rf /srv")"
expect 2 before-command "rm -rf after env or nohup" "$(run "nohup env rm -rf ~/work")"
expect 2 before-command "rm -rf through xargs" "$(run "echo /srv | xargs rm -rf")"
expect 2 before-command "a force push after a variable" "$(run "FOO=1 git push --force")"
expect 0 before-command "rm -rf through xargs inside the project" "$(run "find dist -name '*.map' | xargs rm -rf")"
expect 0 before-command "searching process.env" "$(run "grep -rn process.env src")"
expect 0 before-command "a file named like environment" "$(run "cat src/config.environment.ts")"
expect 0 before-command "rm -rf inside the project, then a command with an absolute path" "$(run "rm -rf dist && ls /tmp")"
expect 0 before-command "a push, then following a log" "$(run "git push && tail -f app.log")"

expect 2 before-read ".env" "$(read_file "$p/.env")"
expect 2 before-read ".env.production" "$(read_file "$p/.env.production")"
expect 2 before-read "a Windows path to .env" "$(read_file 'D:\\\\app\\\\.env')"
expect 0 before-read ".env.example" "$(read_file "$p/.env.example")"
expect 0 before-read "a file named like env" "$(read_file "$p/src/env.ts")"

expect 0 after-edit "a file outside the project" "$(write "$work/elsewhere.ts" "x")"
expect 0 after-edit "a file of no checked type" "$(write "$p/notes.md" "x")"

# The tools the hooks run are fakes, which pass or fail on demand and write down how they were called.
mkdir -p "$work/bin" "$p/src/Api/Things" "$p/node_modules/.bin"
fake() { printf '#!/usr/bin/env bash\necho "$(basename "$0") $*" >>%s/calls\necho "%s"\nexit "$(cat %s/tool)"\n' "$work" "$2" "$work" >"$1"; chmod +x "$1"; }
fake "$p/node_modules/.bin/oxlint" "src/a.ts: 1:1 error  Unexpected any"
fake "$work/bin/dotnet" "Thing.cs(1,1): error CS0103: The name does not exist"
fake "$work/bin/pnpm" "lint failed"
fake "$work/bin/npm" "lint failed"
touch "$p/package.json" "$p/src/Api/Api.csproj"
export PATH="$work/bin:$PATH"
echo 1 >"$work/tool"
expect 2 after-edit "a TypeScript file that oxlint refuses" "$(write "$p/src/a.ts" "x")"
expect 2 after-edit "a C# file whose project does not build" "$(write "$p/src/Api/Things/Thing.cs" "x")"
echo 0 >"$work/tool"
expect 0 after-edit "a TypeScript file that oxlint accepts" "$(write "$p/src/a.ts" "x")"
expect 0 after-edit "a C# file whose project builds" "$(write "$p/src/Api/Things/Thing.cs" "x")"
# A repository with its parts in folders: the nearest oxlint above the file, run from its own folder.
mkdir -p "$p/frontend/node_modules/.bin" "$p/frontend/src"
printf '#!/usr/bin/env bash\necho "oxlint in ${PWD##*/}" >>%s/calls\nexit 1\n' "$work" >"$p/frontend/node_modules/.bin/oxlint"
chmod +x "$p/frontend/node_modules/.bin/oxlint"
expect 2 after-edit "a TypeScript file of a part with its own oxlint" "$(write "$p/frontend/src/a.ts" "x")"
grep -qxF "oxlint in frontend" "$work/calls" || { echo "FAIL oxlint did not run in the folder of its part"; failed=1; }
rm -r "$p/frontend"
rm -r "$p/node_modules"
echo 1 >"$work/tool"
expect 0 after-edit "a project that has not installed oxlint" "$(write "$p/src/a.ts" "x")"
rm "$p/package.json" "$p/src/Api/Api.csproj"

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

# A project that did not come from a template: the checks it has, with its own tools.
called() { grep -qxF "$1" "$work/calls" || { echo "FAIL expected the call: $1"; cat "$work/calls"; failed=1; }; }
rm "$p/scripts/run-tests.sh"
: >"$work/calls"
echo "class Order { int Id; int Total; }" >"$p/src/Order.cs"
expect 2 before-stop ".NET without scripts/run-tests.sh runs dotnet test" "$stop"
called "dotnet test App.slnx"
touch "$p/App.sln" && : >"$work/calls"
echo "class Order { int Id; int Total; long Tax; }" >"$p/src/Order.cs"
expect 0 before-stop "two solutions: nothing certain to test" "$stop"
[ ! -s "$work/calls" ] || { echo "FAIL ran a check with two solutions"; failed=1; }
rm "$p/App.slnx"
echo 0 >"$work/tool" && : >"$work/calls"
echo "class Order { int Id; int Total; int Tax; }" >"$p/src/Order.cs"
expect 0 before-stop "a .sln solution" "$stop"
called "dotnet test App.sln"
rm "$p/App.sln"
printf '{ "scripts": { "lint": "oxlint", "test": "vitest run" } }\n' >"$p/package.json"
echo 1 >"$work/tool" && : >"$work/calls"
expect 2 before-stop "npm runs the scripts the project has" "$stop"
called "npm run lint"
touch "$p/pnpm-lock.yaml"
echo 0 >"$work/tool" && : >"$work/calls"
echo "export const a = 1;" >"$p/src/a.ts"
expect 0 before-stop "pnpm runs lint and test, and no typecheck it lacks" "$stop"
called "pnpm run lint" && called "pnpm run test"
! grep -q typecheck "$work/calls" || { echo "FAIL ran a typecheck script the project does not have"; failed=1; }
printf '{ "scripts": { "dev": "vite" }, "tool": { "test": "x", "lint": "y" } }\n' >"$p/package.json"
echo 1 >"$work/tool"
echo "export const a = 2;" >"$p/src/a.ts"
expect 0 before-stop "a project with none of the scripts, and keys of that name elsewhere" "$stop"
rm "$p/pnpm-lock.yaml" && touch "$p/yarn.lock"
printf '{ "scripts": { "test": "vitest run" } }\n' >"$p/package.json"
fake "$work/bin/yarn" "tests failed"
: >"$work/calls"
echo "export const a = 3;" >"$p/src/a.ts"
expect 2 before-stop "yarn runs the test script" "$stop"
called "yarn run test"

# A repository with its parts in folders: only the checks of the parts that changed.
rm "$p/yarn.lock" "$p/package.json"
mkdir -p "$p/backend/scripts" "$p/frontend/src"
echo 'echo "backend tests in ${PWD##*/}" >>'"$work/calls" >"$p/backend/scripts/run-tests.sh"
printf '{ "scripts": { "lint": "oxlint" } }\n' >"$p/frontend/package.json" && touch "$p/frontend/pnpm-lock.yaml"
(cd "$p" && git -c core.autocrlf=false add . && git -c user.name=t -c user.email=t@t -c core.autocrlf=false commit -qm parts)
echo 0 >"$work/tool" && : >"$work/calls"
echo "class Order {}" >"$p/backend/Order.cs"
expect 0 before-stop "a change in the backend" "$stop"
[ "$(cat "$work/calls")" = "backend tests in backend" ] || { echo "FAIL a backend change must run only the backend checks"; cat "$work/calls"; failed=1; }
echo 1 >"$work/tool" && : >"$work/calls"
echo "export const a = 1;" >"$p/frontend/src/a.ts"
expect 2 before-stop "a change in both parts, and the frontend fails" "$stop"
called "backend tests in backend" && called "pnpm run lint"
# The name of a folder is text, not a pattern.
rm -r "$p/frontend" && mv "$p/backend" "$p/c++ (\$HOME)" && mkdir "$p/cXapp"
(cd "$p" && git -c core.autocrlf=false add -A . && git -c user.name=t -c user.email=t@t -c core.autocrlf=false commit -qm names)
: >"$work/calls"
echo "class Order { int Id; }" >"$p/c++ (\$HOME)/Order.cs"
expect 0 before-stop "a change in a folder with symbols in its name" "$stop"
called "backend tests in c++ (\$HOME)"

rm -rf "$p/.git"
expect 0 before-stop "a folder without Git" "$stop"

[ "$failed" = 0 ] && echo "PASS hooks" || { echo "FAIL hooks"; exit 1; }
