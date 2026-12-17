# Failing checks

Find the job that failed first, then its file in `.github/workflows/`. Read the log before proposing a cause: `gh pr checks <number>`, then `gh run view <run-id> --log-failed`.

| Symptom | Cause | Fix |
|---|---|---|
| `pr-title` fails | The title does not follow the format | Edit the title. The check runs again by itself |
| `build-and-test` fails | Build, analyzers or tests | Reproduce it with `bash scripts/run-tests.sh Release` and fix the code |
| `audit` fails | A package, or one it depends on, has a known vulnerability. It is not a required check | Update it in its own pull request. If it is indirect, find what brings it with `dotnet nuget why <project> <package>` and update that one. Force a version only when no update fixes it, with the reason beside it |
| A required check stays pending forever | The job was renamed, and the ruleset waits for the old name | Update the required checks of the ruleset |
| The checks of the release pull request never start | They wait for approval, because a workflow opened it | Ask the user to press "Approve workflows to run" in the pull request |
| The first push is rejected because of the `workflow` scope | The session of the GitHub CLI cannot change workflows | Ask the user to run `gh auth refresh -h github.com -s workflow` |
| No release pull request | No `feat`, `fix`, `perf` or `revert` since the last release, or Actions cannot open pull requests | Check the merged titles, then the permission in the repository or organization |
| The same version is released again | `release-as` is still in `release-please-config.json` | Remove it |

Never make a check pass by disabling it, skipping a test or relaxing a rule without the user's agreement.

If a secret was committed, removing it is not enough: it stays in the history. Tell the user to replace the credential first.
