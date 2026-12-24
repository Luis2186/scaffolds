#!/usr/bin/env bash
# Generates a clean project and a --sample project from each .NET template, builds them, runs their tests
# and checks their migrations. Generates each React template and runs its lint, types, tests and build.
# Joins every .NET template with the React frontend, and tests one of those projects as a published application.
# Needs Docker, Node.js and pnpm.
# Usage: scripts/test-templates.sh [.NET template folder, React template name or fullstack...]   JOBS=2 limits the parallel runs (default 4).
set -uo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
repo="$PWD"

work="$(mktemp -d)"
# Windows programs need a drive path.
command -v cygpath >/dev/null && work="$(cygpath -m "$work")"
hive="$work/hive"
trap 'rm -rf "$work"' EXIT

[ $# -gt 0 ] || set -- layered clean vsa modular react-spa react-next fullstack
# Test the packages, because they are what people install.
bash scripts/pack-templates.sh "$work/packages" >"$work/pack.log" 2>&1 || { cat "$work/pack.log"; exit 1; }
for package in "$work"/packages/*.nupkg; do
  dotnet new install "$package" --debug:custom-hive "$hive" >/dev/null || exit 1
done
(cd "$work" && tar -xzf packages/scaffold-skills.tar.gz) || exit 1
bash "$work/scaffold-skills/scripts/install-skills.sh" "$work/skills" >/dev/null && diff -r skills "$work/skills" ||
  { echo "FAIL the skills file does not install the skills"; exit 1; }

check() {
  local template="$1" variant="$2" name="Acme.Ads" out="$work/$1-$2" short leftovers
  local options=()
  [ "$variant" = sample ] && options=(--sample)
  short="$(sed -n 's/.*"shortName": "\(.*\)".*/\1/p' "templates/dotnet/$template/.template.config/template.json")"
  dotnet new "$short" -n "$name" -o "$out" "${options[@]}" --debug:custom-hive "$hive" >/dev/null || return 1

  leftovers="$(grep -rnE 'App\.Template|app_template|(Results|Http|Orders)Namespace|#if|#endif' "$out" --exclude-dir=.claude)"
  [ -z "$leftovers" ] || { echo "LEFTOVER $leftovers"; return 1; }

  if [ "$variant" = clean ]; then
    leftovers="$(grep -rnE '\bOrder[A-Za-z.]|\borders\b|[Cc]ustomer|Notification|[Ss]hipped' "$out" --exclude-dir=.claude)"
    [ -z "$leftovers" ] || { echo "LEFTOVER sample code in a clean project: $leftovers"; return 1; }
  fi

  [ -f "$out/.gitignore" ] || { echo "error: the project has no .gitignore"; return 1; }
  for file in .claude/settings.json .claude/hooks/before-edit.sh .gitleaks.toml .github/workflows/secrets.yml; do
    [ -f "$out/$file" ] || { echo "error: the project has no $file"; return 1; }
  done
  (cd "$out" && bash scripts/run-tests.sh) || return 1
  [ "$variant" = sample ] || return 0

  # Every DbContext must have a migration for its current model.
  (cd "$out" && dotnet tool restore) || return 1
  local file project
  while read -r file; do
    project="$(dirname "$file")"
    while ! compgen -G "$out/$project/*.csproj" >/dev/null; do
      [ "$project" != . ] || { echo "error: no project for $file"; return 1; }
      project="$(dirname "$project")"
    done
    (cd "$out" && dotnet ef migrations has-pending-model-changes --no-build \
      --context "$(basename "$file" .cs)" --project "$project" --startup-project "src/$name.Api") || return 1
  done < <(cd "$out" && grep -rlE 'sealed class \w+DbContext\(' src --include='*DbContext.cs')
}

# A React project must pass its own checks, installed from the lockfile of its template.
check_react() {
  local template="$1" name="acme-${1#react-}" out leftovers
  out="$work/$name"
  (cd "$work" && node "$repo/packaging/create.js" "$template" "$name") || return 1
  leftovers="$(grep -rn 'app-template' "$out" --exclude-dir=.claude)"
  [ -z "$leftovers" ] || { echo "LEFTOVER $leftovers"; return 1; }
  for file in .gitignore .npmrc .claude/settings.json .claude/hooks/before-edit.sh .gitleaks.toml .github/workflows/secrets.yml; do [ -f "$out/$file" ] || { echo "error: the project has no $file"; return 1; }; done
  for file in gitignore npmrc scaffold.json; do [ ! -e "$out/$file" ] || { echo "error: $file is in the project"; return 1; }; done
  cd "$out" || return 1
  pnpm install --frozen-lockfile && pnpm lint && pnpm typecheck && pnpm test && pnpm build || return 1
  pnpm exec playwright install chromium && CI=1 pnpm e2e
}

# A project with a backend and a frontend: every .NET template must build with the frontend, and one of them, with
# its example, must pass its own checks and work in a browser once published.
check_fullstack() {
  local template name out leftovers image page tested=vsa change project sample
  mkdir "$work/fullstack" && cd "$work/fullstack" || return 1
  for project in "clean" "layered --sample" "clean --sample" "modular --sample" "vsa --sample"; do
    read -r template sample <<<"$project"
    name="Acme.Full.$template"
    [ -n "$sample" ] || name="Acme.Bare.$template"
    out="$work/fullstack/$name"
    node "$repo/packaging/create.js" "dotnet-$template" "$name" --web react-spa $sample || return 1
    leftovers="$(grep -rnE 'App\.Template|app[-_]template' "$out" --exclude-dir=.claude; find "$out" -type d -empty)"
    [ -z "$leftovers" ] || { echo "LEFTOVER $leftovers"; return 1; }
    [ "$(node -p 'require(process.argv[1]).name' "$out/frontend/package.json")" = "$(tr . - <<<"${name,,}")" ] || { echo "error: wrong name in package.json"; return 1; }
    # Its document and its client are the ones of its API. Development would need a database.
    git -C "$out" init -q && git -C "$out" add -A && git -C "$out" -c user.name=t -c user.email=t@t commit -qm new || return 1
    ASPNETCORE_ENVIRONMENT=Development bash "$out/scripts/generate-api.sh" --check ||
      { echo "error: templates/fullstack-samples is not up to date for $project. Run scripts/update-fullstack-api.sh"; return 1; }
  done
  cd "$work/fullstack/Acme.Full.$tested" || return 1
  bash backend/scripts/run-tests.sh && bash scripts/check-frontend.sh || return 1
  (cd "$work/fullstack/Acme.Bare.clean" && bash scripts/check-frontend.sh) || return 1
  # An endpoint that changes its name or what it answers, without its client, is refused.
  for change in 's/WithName("ShipOrder")/WithName("SendOrder")/' 's/TypedResults.Ok(order)/TypedResults.Ok(new { order.Id })/'; do
    grep -rlE 'WithName\("ShipOrder"\)|TypedResults.Ok\(order\)' backend/src | xargs sed -i "$change"
    ! bash scripts/generate-api.sh --check >"$work/stale.log" 2>&1 && grep -q "The API changed and its client did not" "$work/stale.log" ||
      { cat "$work/stale.log"; echo "error: a client that is not up to date was accepted after $change"; return 1; }
    git checkout -q . || return 1
  done
  cp "$repo/scripts/fixtures/client.spec.ts" frontend/e2e/ || return 1
  # The image is another way to publish: it must build, start and serve the page, which needs no database.
  image="scaffolds-test-$$"
  # The name is written now: the variable no longer exists when the trap runs.
  trap "docker rm --force $image; docker rmi $image" EXIT
  docker build --quiet --tag "$image" . || return 1
  docker run --detach --name "$image" --publish 127.0.0.1::8080 \
    --env ConnectionStrings__Default="Host=none;Database=none;Username=none;Password=postgres" "$image" || return 1
  page="$(curl --silent --retry 20 --retry-delay 1 --retry-all-errors "http://$(docker port "$image" 8080/tcp)/customers/acme.com")"
  docker logs "$image"
  grep -q "<title>acme-full-$tested</title>" <<<"$page" || { echo "error: the image does not serve the page: $page"; return 1; }
  pnpm --dir frontend exec playwright install chromium && CI=1 bash scripts/e2e.sh
}

# templates/fullstack writes these files by hand, with pieces of both technologies: each piece must still be theirs.
check_fullstack_sources() {
  local line sources=(templates/dotnet/_shared/root templates/react/_shared/root templates/react/spa/Dockerfile)
  while read -r line; do
    grep -rqF -- "$line" "${sources[@]}" || { echo "templates/fullstack has a version that no template uses: $line"; return 1; }
  done < <(grep -rhoE 'uses: .*|FROM [^ ]+|node-version: .*|dotnet-version: .*|pnpm audit .*|dotnet restore .*' \
    templates/fullstack/.github templates/fullstack/Dockerfile | sort -u)
  # The same Content-Security-Policy as the frontend alone.
  [ "$(grep -oE "[a-z-]+ '(self|none)'( data:)?" templates/react/spa/nginx/headers.conf | sort)" = \
    "$(grep -oE "[a-z-]+ '(self|none)'( data:)?" templates/fullstack/backend/src/App.Template.Api/Hosting/FrontendExtensions.cs | sort)" ] ||
    { echo "The Content-Security-Policy of templates/fullstack and templates/react/spa differ"; return 1; }
}

# Some files are the same for every technology. They are copies, because each .NET package must be complete.
check_shared() {
  local file section='/^## Versions and GitHub/,/^## Documentation/p'
  for file in .github/ISSUE_TEMPLATE/bug.yml .github/ISSUE_TEMPLATE/feature.yml .github/pull_request_template.md \
    .github/workflows/pr-title.yml .github/workflows/release.yml docs/decisions/0000-template.md \
    CLAUDE.md GEMINI.md .gitattributes scripts/setup-github.sh \
    .github/workflows/secrets.yml .gitleaks.toml .claude/settings.json templates/react/_shared/root/.claude/hooks/*.sh; do
    file="${file#templates/react/_shared/root/}"
    cmp "templates/dotnet/_shared/root/$file" "templates/react/_shared/root/$file" || return 1
  done
  # Every core skill that both technologies ship is one skill, kept identical.
  local skill
  for skill in templates/react/_shared/skills/core/*/; do
    skill="$(basename "$skill")"
    [ -d "templates/dotnet/_shared/skills/core/$skill" ] || continue
    diff -r "templates/dotnet/_shared/skills/core/$skill" "templates/react/_shared/skills/core/$skill" || return 1
  done
  diff <(sed -n "$section" templates/dotnet/_shared/root/docs/conventions.md) \
    <(sed -n "$section" templates/react/_shared/root/docs/conventions.md) || return 1
  # The libraries of the browser are installed once, for this version, so every React template must use it.
  [ "$(node -p 'new Set(process.argv.slice(1).map(f => require(f).devDependencies["@playwright/test"])).size' \
    "$repo"/templates/react/*/package.json)" = 1 ] || { echo "The React templates use different Playwright versions"; return 1; }
}
# The Claude Code hooks: each one refuses what it must and lets the rest through.
bash scripts/test-hooks.sh || exit 1

if check_shared >"$work/shared.log" 2>&1 && check_fullstack_sources >>"$work/shared.log" 2>&1; then
  echo "PASS shared files"
else
  echo "FAIL shared files: they differ between technologies"
  cat "$work/shared.log"
  touch "$work/failed"
fi

# expected message, command...
refuses() {
  local message="$1" output
  shift
  if output="$("$@" 2>&1)"; then echo "It should have failed: $*"; return 1; fi
  grep -qF -- "$message" <<<"$output" || { echo "Unexpected error: $output"; return 1; }
}

# The skills command must bring the guides, skills and hooks of a new project to an existing one, named after
# its solution, keep the skills, hooks and settings of the team, and refuse to overwrite changes that are not committed.
check_skills() (
  package="$1"
  expected="$work/expected/Skills.App"
  scaffolds() { npx --yes --package "$package" scaffolds "$@"; }
  # message, then the paths to commit
  commit() { git add -- "${@:2}" && git -c user.name=t -c user.email=t@t commit -qm "$1"; }
  same_json() { node -e 'const [a, b] = process.argv.slice(1).map((f) => JSON.stringify(JSON.parse(require("fs").readFileSync(f, "utf8")))); process.exit(a === b ? 0 : 1)' "$@"; }
  dotnet new dotnet-vsa -n Skills.App -o "$expected" --debug:custom-hive "$hive" >/dev/null || exit 1
  mkdir skills-project && cd skills-project || exit 1
  refuses "uses Git" scaffolds skills dotnet-vsa || exit 1
  git init -q && git config core.autocrlf false && touch Skills.App.slnx || exit 1
  commit start . || exit 1
  # Changes in other files do not stop it, before or after the first install.
  echo "Work in progress" >Unrelated.cs
  scaffolds skills dotnet-vsa || exit 1
  diff -r "$expected/.claude/hooks" .claude/hooks || exit 1
  same_json "$expected/.claude/settings.json" .claude/settings.json || { echo "The settings differ from a new project"; exit 1; }
  commit skills . || exit 1
  echo "More work" >>Unrelated.cs
  # It replaces its own files, removing what is gone from a skill, and keeps the skills of the team.
  mkdir .claude/skills/team-skill && echo "Ours" >.claude/skills/team-skill/SKILL.md
  echo "Old" >AGENTS.md && echo "Old" >.claude/skills/vsa-cqrs/removed.md
  # The team has its own hook and settings, and an old copy of a template hook.
  echo "exit 0" >.claude/hooks/team.sh && echo "Old" >.claude/hooks/before-edit.sh
  node -e '
    const fs = require("fs"), file = ".claude/settings.json", settings = JSON.parse(fs.readFileSync(file, "utf8"));
    settings.permissions = { allow: ["Bash(ls)"] };
    settings.hooks.PreToolUse.unshift({ matcher: "Read", hooks: [{ type: "command", command: "bash .claude/hooks/team.sh" }] });
    // A team hook next to a template hook in one entry, and one whose name starts like a template hook.
    settings.hooks.PostToolUse[0].hooks.push({ type: "command", command: "bash .claude/hooks/after-edit.sh.bak" });
    fs.writeFileSync(file, JSON.stringify(settings));' || exit 1
  commit old .claude AGENTS.md || exit 1 # Unrelated.cs stays uncommitted
  scaffolds skills dotnet-vsa || exit 1
  diff "$expected/.claude/hooks/before-edit.sh" .claude/hooks/before-edit.sh || exit 1
  [ -f .claude/hooks/team.sh ] || { echo "A hook of the team was deleted"; exit 1; }
  node -e '
    const fs = require("fs"), read = (f) => JSON.parse(fs.readFileSync(f, "utf8"));
    const [template, project] = [read(process.argv[1]), read(".claude/settings.json")];
    const commands = (settings) => Object.values(settings.hooks).flat().flatMap((entry) => entry.hooks.map((hook) => hook.command));
    const ours = commands(project), expected = [...commands(template), "bash .claude/hooks/team.sh", "bash .claude/hooks/after-edit.sh.bak"].sort();
    if (JSON.stringify(ours.sort()) !== JSON.stringify(expected)) throw new Error(`Hooks: ${ours.join(", ")}`);
    if (project.permissions?.allow?.[0] !== "Bash(ls)") throw new Error("The permissions of the team were lost");' \
    "$expected/.claude/settings.json" || exit 1
  for path in AGENTS.md CLAUDE.md GEMINI.md docs/conventions.md; do
    cmp "$expected/$path" "$path" || exit 1
  done
  for skill in "$expected"/.claude/skills/*/; do
    diff -r "$skill" ".claude/skills/$(basename "$skill")" || exit 1
  done
  [ "$(cat .claude/skills/team-skill/SKILL.md)" = Ours ] || { echo "A skill of the team changed"; exit 1; }
  grep -q "More work" Unrelated.cs || { echo "An unrelated file changed"; exit 1; }
  commit updated . || exit 1
  # It touches nothing that Git could not restore.
  echo "Mine" >>AGENTS.md
  refuses "not committed" scaffolds skills dotnet-vsa || exit 1
  grep -q Mine AGENTS.md || { echo "Uncommitted changes were lost"; exit 1; }
  git checkout -q AGENTS.md
  echo "Local" >.claude/skills/vsa-api/notes.md && echo ".claude/skills/vsa-api/notes.md" >.gitignore
  refuses "Git ignores" scaffolds skills dotnet-vsa || exit 1
  [ -f .claude/skills/vsa-api/notes.md ] || { echo "An ignored file was deleted"; exit 1; }
  rm .gitignore .claude/skills/vsa-api/notes.md
  # Settings that are not JSON are not overwritten.
  cp .claude/settings.json "$work/settings.json" && echo "{" >.claude/settings.json && commit broken .claude || exit 1
  refuses "not valid JSON" scaffolds skills dotnet-vsa || exit 1
  [ "$(cat .claude/settings.json)" = "{" ] || { echo "Settings that are not JSON were overwritten"; exit 1; }
  echo '{ "hooks": { "Stop": {} } }' >.claude/settings.json && commit odd .claude || exit 1
  refuses "shape of Claude Code settings" scaffolds skills dotnet-vsa || exit 1
  cp "$work/settings.json" .claude/settings.json && commit fixed .claude || exit 1
  # The name comes from --name when there is no single solution file, and the options are checked.
  rm Skills.App.slnx
  refuses "--name" scaffolds skills dotnet-vsa || exit 1
  scaffolds skills dotnet-vsa --name Skills.App || exit 1
  refuses "is only for" scaffolds dotnet-vsa Other.App --name X || exit 1
  refuses "for example" scaffolds skills || exit 1
)

# For React the name comes from package.json, and a skill group of one template only reaches that template.
check_react_skills() (
  package="$1"
  scaffolds() { npx --yes --package "$package" scaffolds "$@"; }
  (cd "$work/expected" && node "$repo/packaging/create.js" react-next acme-web >/dev/null) || exit 1
  mkdir react-skills && cd react-skills || exit 1
  git init -q && echo '{ "name": "acme-web" }' >package.json || exit 1
  scaffolds skills react-next || exit 1
  for path in AGENTS.md CLAUDE.md GEMINI.md docs/conventions.md; do
    cmp "$work/expected/acme-web/$path" "$path" || exit 1
  done
  diff -r "$work/expected/acme-web/.claude/skills" .claude/skills || exit 1
  diff -r "$work/expected/acme-web/.claude/hooks" .claude/hooks || exit 1
  [ -d .claude/skills/nextjs-16 ] || { echo "react-next has no nextjs-16 skill"; exit 1; }
  (cd "$work/expected" && node "$repo/packaging/create.js" react-spa acme-spa-skills >/dev/null) || exit 1
  [ ! -d "$work/expected/acme-spa-skills/.claude/skills/nextjs-16" ] || { echo "react-spa got a Next.js skill"; exit 1; }
)

# The one-command way must create the same project. npm packs it because it drops more files than pnpm.
check_command() {
  local package failure extra folder template name sample root="$PWD"
  failure="$(node -p 'require("node:url").pathToFileURL(process.argv[1]).href' "$root/scripts/fail-halfway.mjs")"
  mkdir "$work/command" "$work/expected" && npm pack --silent --pack-destination "$work/command" >/dev/null || return 1
  package="$(echo "$work"/command/scaffolds-*.tgz)"
  cd "$work/command" || return 1
  npx --yes --package "$package" scaffolds list >list.txt || return 1
  for extra in --sample other; do
    refuses "without anything else" node "$root/packaging/create.js" list "$extra" || return 1
  done
  # Every .NET folder with a scaffold.json must be listed and must create the same project as its package.
  for folder in "$root"/templates/dotnet/*/scaffold.json; do
    folder="$(basename "$(dirname "$folder")")"
    template="dotnet-$folder"
    name="App.$folder"
    sample=()
    [ "$folder" != vsa ] || sample=(--sample) # one of them is enough to check the option
    grep -qE "^  $template +[A-Z]" list.txt || { echo "Not listed: $template"; return 1; }
    npx --yes --package "$package" scaffolds "$template" "$name" ${sample[@]+"${sample[@]}"} || return 1
    dotnet new "$template" -n "$name" -o "$work/expected/$name" ${sample[@]+"${sample[@]}"} --debug:custom-hive "$hive" >/dev/null || return 1
    diff -r "$work/expected/$name" "$name" || return 1
  done
  # Every React folder with a scaffold.json must be listed, and the package must create what the repository creates.
  for folder in "$root"/templates/react/*/scaffold.json; do
    folder="$(basename "$(dirname "$folder")")"
    template="react-$folder"
    name="acme-$folder"
    grep -qE "^  $template +[A-Z]" list.txt || { echo "Not listed: $template"; return 1; }
    npx --yes --package "$package" scaffolds "$template" "$name" || return 1
    (cd "$work/expected" && node "$root/packaging/create.js" "$template" "$name" >/dev/null) || return 1
    diff -r "$work/expected/$name" "$name" || return 1
  done
  # The package must also have every file of a project with a backend and a frontend.
  npx --yes --package "$package" scaffolds dotnet-clean App.Joined --web react-spa || return 1
  (cd "$work/expected" && node "$root/packaging/create.js" dotnet-clean App.Joined --web react-spa >/dev/null) || return 1
  diff -r "$work/expected/App.Joined" App.Joined || return 1
  refuses "adds a frontend to a .NET template" node "$root/packaging/create.js" react-spa acme-x --web react-spa || return 1
  refuses "cannot be the frontend" node "$root/packaging/create.js" dotnet-clean App.X --web react-next || return 1
  refuses "There is no template" node "$root/packaging/create.js" dotnet-clean App.X --web other || return 1
  refuses "with a frontend" node "$root/packaging/create.js" dotnet-clean _1.App --web react-spa || return 1
  refuses "Write 'scaffolds skills" node "$root/packaging/create.js" skills dotnet-clean --web react-spa || return 1
  [ ! -e App.X ] && [ ! -e acme-x ] || { echo "A refused project was created"; return 1; }
  refuses "has no example" npx --yes --package "$package" scaffolds react-spa acme-other --sample || return 1
  refuses "is not a valid name" npx --yes --package "$package" scaffolds react-spa Acme.Other || return 1
  [ ! -e acme-other ] && [ ! -e Acme.Other ] || { echo "A refused project was created"; return 1; }
  [ -z "$(find . -name scaffold.json)" ] || { echo "scaffold.json is in a project"; return 1; }
  check_skills "$package" || return 1
  check_react_skills "$package" || return 1
  # A second run must refuse and leave the project as it was.
  refuses "The folder 'App.clean' already exists" npx --yes --package "$package" scaffolds dotnet-clean App.clean || return 1
  diff -r "$work/expected/App.clean" App.clean || return 1
  # When .NET fails halfway, nothing must be left.
  refuses "disk full" node --import "$failure" "$root/packaging/create.js" dotnet-clean App.half || return 1
  [ ! -e App.half ]
}
if (check_command) >"$work/command.log" 2>&1; then
  echo "PASS one command"
else
  echo "FAIL one command"
  tail -20 "$work/command.log"
  touch "$work/failed"
fi

run() {
  local id="$1-$2" command=(check_react "$2")
  if [ "$1" = single ]; then
    [ "$2" != fullstack ] || command=(check_fullstack)
    if ("${command[@]}") >"$work/$id.log" 2>&1; then
      # Vitest colors its summary even in a log, so the codes are removed before counting.
      echo "PASS $2 ($(sed 's/\x1b\[[0-9;]*m//g' "$work/$id.log" | grep -oE 'Tests +[0-9]+ passed|^ +[0-9]+ passed \(|Total: [0-9]+' | grep -oE '[0-9]+' | awk '{ n += $1 } END { print n }') tests)"
    else
      echo "FAIL $2"
      grep -E 'error|Error|✘|failed|LEFTOVER|\[FAIL\]' "$work/$id.log" | sort -u | head -30
      touch "$work/failed"
    fi
    return
  fi
  if check "$1" "$2" >"$work/$id.log" 2>&1; then
    echo "PASS $id ($(grep -oE 'Total: [0-9]+' "$work/$id.log" | awk '{ n += $2 } END { print n }') tests)"
  else
    echo "FAIL $id"
    grep -E 'error|\[FAIL\]|LEFTOVER|Failed: [1-9]|hanges have' "$work/$id.log" | sort -u | head -30
    # The reason of each failed test comes after its name.
    grep -A 12 '\[FAIL\]' "$work/$id.log" | head -60
    touch "$work/failed"
  fi
}

# GitHub runners also need the system libraries of the browser. They are installed once, before the React
# projects run in parallel, because two package installs at the same time fail on the lock of apt.
if [ -n "${GITHUB_ACTIONS:-}" ] && [[ " $* " == *" react-"* || " $* " == *" fullstack "* ]]; then
  # check_shared makes sure every React template uses this same version.
  playwright="$(node -p 'require(process.argv[1]).devDependencies["@playwright/test"]' "$repo/templates/react/spa/package.json")"
  npx --yes "playwright@$playwright" install-deps chromium >"$work/browser-deps.log" 2>&1 ||
    { echo "FAIL the libraries of the browser"; tail -20 "$work/browser-deps.log"; exit 1; }
fi

for template in "$@"; do
  variants=(clean sample)
  # These have one variant, with its own check.
  [[ "$template" != react-* && "$template" != fullstack ]] || { variants=("$template"); template=single; }
  for variant in "${variants[@]}"; do
    while [ "$(jobs -rp | wc -l)" -ge "${JOBS:-4}" ]; do wait -n; done
    run "$template" "$variant" &
  done
done
wait
[ ! -e "$work/failed" ]
