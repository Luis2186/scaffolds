---
name: release-versioning
description: "Trigger: pull request, PR title, branch name, version, release, changelog, tag, semver, release-please, failing check. Prepare PRs and releases versioned by the PR title."
license: Apache-2.0
metadata:
  author: scaffolds
  version: "1.0"
  based_on: "branch-pr 2.0 and app-ci 1.0 (Apache-2.0)"
---

## Activation Contract

Use when naming a branch, opening or reviewing a pull request, choosing a version, publishing a release, or explaining a failing check, in a repository that has `release-please-config.json`.

In a repository without it, follow that repository's own rules and say this skill does not apply.

## Hard Rules

- `docs/conventions.md` and the workflows of the repository win over this skill.
- Merges are by squash and keep only the title: **the pull request title decides the version**.
- Mark a breaking change with `!` in the title. A `BREAKING CHANGE:` note in the description is lost.
- Never edit `CHANGELOG.md`, `.release-please-manifest.json` or the version by hand, and never create the tag.
- Push, open, edit or merge only when the user asks. Never force-push or bypass a required check.
- Do not add `Co-Authored-By` or AI attribution.

## Decision Gates

Choose by what the user of the system notices, not by the size of the diff. With several kinds of change, the highest one wins.

| The change... | Title | 1.4.2 becomes |
|---|---|---|
| Forces API users to change their code | `feat!:` or `fix!:` | 2.0.0 (before 1.0.0: 0.4.2 to 0.5.0) |
| Adds something | `feat:` | 1.5.0 |
| Corrects, speeds up or undoes something | `fix:`, `perf:`, `revert:` | 1.4.3 |
| Is not noticed | `refactor:`, `docs:`, `test:`, `build:`, `ci:`, `chore:` | No release |

`style:` is not accepted: use `refactor:` or `chore:`.

## Execution Steps

1. Name the branch `<type>/<short-description>`, in lowercase with hyphens.
2. Read the whole diff against the default branch and choose the type with the table. If it is unclear whether something breaks, ask.
3. Write the title as `type(optional-scope): what changes`, under 72 characters, with a lowercase scope.
4. Fill in `.github/pull_request_template.md`: what and why, and the commands that were run with their result. Link an issue with `Closes #N` only if there is one.
5. Check the documentation with `docs-after-change`, if it is installed.
6. To publish, request 1.0.0, or set up a new repository, read [releasing](references/releasing.md). If a check fails, read [failing checks](references/failing-checks.md).

## Output Contract

Return the title, the version it produces and why, and any check that failed or was not run.

## References

- [Releasing](references/releasing.md)
- [Failing checks](references/failing-checks.md)
