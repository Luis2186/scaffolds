#!/usr/bin/env bash
# Configures the GitHub repository of this folder. Run it once, after the first push; running it again is safe.
# Needs the GitHub CLI (gh) signed in as an administrator of the repository.
# Usage: scripts/setup-github.sh [required approvals, default 0]
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."

approvals="${1:-0}"
[[ "$approvals" =~ ^[0-9]$ ]] || { echo "Approvals must be a number from 0 to 9." >&2; exit 1; }
repo="$(gh repo view --json nameWithOwner --jq .nameWithOwner)"

echo "This changes the settings of $repo:"
echo "  - merge only by squash, using the pull request title, and delete merged branches"
echo "  - let GitHub Actions open the release pull request"
echo "  - protect the default branch: pull request, passing checks and $approvals approval(s)"
read -r -p "Continue? [y/N] " answer
[[ "$answer" == [yY] ]] || exit 1

failed=0
step() { # name, command...
  local name="$1"
  shift
  if "$@"; then echo "OK $name"; else echo "FAILED $name" >&2; failed=1; fi
}

# The commit keeps only the title. The release reads the whole commit, and a description that quotes
# someone else's "BREAKING CHANGE" would raise the version.
merge_settings() {
  gh api --silent -X PATCH "repos/$repo" \
    -F allow_squash_merge=true -F allow_merge_commit=false -F allow_rebase_merge=false \
    -F delete_branch_on_merge=true \
    -f squash_merge_commit_title=PR_TITLE -f squash_merge_commit_message=BLANK
}

actions_permissions() {
  gh api --silent -X PUT "repos/$repo/actions/permissions/workflow" \
    -f default_workflow_permissions=read -F can_approve_pull_request_reviews=true
}

# The check names are the job names in ci.yml and pr-title.yml. If you rename a job, change the ruleset too,
# or every pull request will wait for a check that never comes.
ruleset='{
  "name": "main",
  "target": "branch",
  "enforcement": "active",
  "conditions": { "ref_name": { "include": ["~DEFAULT_BRANCH"], "exclude": [] } },
  "rules": [
    { "type": "deletion" },
    { "type": "non_fast_forward" },
    { "type": "pull_request", "parameters": {
      "required_approving_review_count": '"$approvals"',
      "dismiss_stale_reviews_on_push": true,
      "require_code_owner_review": false,
      "require_last_push_approval": false,
      "required_review_thread_resolution": true } },
    { "type": "required_status_checks", "parameters": {
      "strict_required_status_checks_policy": false,
      "required_status_checks": [{ "context": "build-and-test" }, { "context": "pr-title" }] } }
  ]
}'

branch_protection() {
  local id
  # Only rulesets of this repository: the ones inherited from the organization are not ours to change.
  id="$(gh api "repos/$repo/rulesets?includes_parents=false" --jq '.[] | select(.name == "main") | .id')" || return 1
  if [ -n "$id" ]; then
    echo "The ruleset 'main' already exists and stays as it is. To start over, delete it on GitHub and run this again."
    return 0
  fi
  gh api --silent -X POST "repos/$repo/rulesets" --input - <<<"$ruleset"
}

step "merge settings" merge_settings
step "GitHub Actions permissions" actions_permissions
step "branch protection" branch_protection

if [ "$failed" -ne 0 ]; then
  cat >&2 <<'HELP'
Some settings were not applied; the ones marked OK were. Frequent causes of a 403:
  - Branch protection: private repositories need a paid GitHub plan. Without it, not pushing to the
    default branch is an agreement of the team.
  - GitHub Actions permissions: the organization does not let Actions open pull requests. Ask an
    administrator, because releases need it.
HELP
  exit 1
fi
