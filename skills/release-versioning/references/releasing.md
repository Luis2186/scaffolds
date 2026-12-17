# Releasing

## Publish a version

1. Every push to the default branch creates or updates one release pull request, with the next version and the changelog. It appears only when there is something to release.
2. Review the version and the changelog in it. To correct an entry, do not edit the file: the next push overwrites it.
3. Ask the user to press "Approve workflows to run" in it, and wait for the checks. GitHub holds them because a workflow opened the pull request, and each update asks again, so approve only when releasing. Do not start the workflows by hand: GitHub does not count those runs for the pull request.
4. When the user asks for the release, merge it. That creates the tag and the GitHub release.

## Publish 1.0.0

1. Open a `feat:` pull request that adds `"release-as": "1.0.0"` next to `"release-type"` in `release-please-config.json`.
2. Merge it, and then the release pull request.
3. Remove the line in a `chore:` pull request. If it stays, every release will be 1.0.0.

## Set up a new repository

1. Confirm with the user the repository and the number of approvals. The script changes settings on GitHub.
2. After the first push, run `bash scripts/setup-github.sh [approvals]`. It allows only squash merges, deletes merged branches, lets Actions open pull requests and protects the default branch.
3. If it prints `FAILED`, report that setting and the cause it suggests. Do not look for a way around it.
4. If a ruleset named `main` already exists, the script keeps it without checking it. Compare its required checks with the job names in `ci.yml` and `pr-title.yml`.
