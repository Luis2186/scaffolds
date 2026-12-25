#!/usr/bin/env bash
# Publishes the whole application and tests it in a browser, with its own database, so the one of development is not
# touched. Needs Docker, and the browser of Playwright: pnpm --dir frontend exec playwright install chromium
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."

# Another Compose project for each run: the same PostgreSQL in another container, with other data and a free port.
compose() { docker compose -p "app-template-e2e-$$" "$@"; }
container=""
clean_up() {
  # The result of the tests is what counts, so a problem here is only shown.
  local failed=false
  [ -z "$container" ] || docker rm --force --volumes "$container" >/dev/null || failed=true
  compose --progress quiet down --volumes || failed=true
  [ "$failed" = false ] || echo "Could not remove the test database app-template-e2e-$$. Remove it with Docker." >&2
}
trap clean_up EXIT
container="$(compose run --detach --publish 127.0.0.1::5432 postgres)"
for _ in {1..60}; do
  health="$(docker inspect --format '{{.State.Health.Status}}' "$container")"
  [ "$health" != healthy ] || break
  sleep 1
done
[ "$health" = healthy ] || { echo "The database did not start: $health" >&2; exit 1; }
address="$(docker port "$container" 5432/tcp)"

# The connection of development, with that port.
connection="$(sed -n 's/.*"Default": "\(Host=.*\)".*/\1/p' backend/src/App.Template.Api/appsettings.Development.json)"
export ConnectionStrings__Default="${connection/Port=5432/Port=${address##*:}}"
[[ "$ConnectionStrings__Default" == *"Port=${address##*:};"* ]] || { echo "Could not set the port of the test database" >&2; exit 1; }

cd frontend
pnpm e2e
