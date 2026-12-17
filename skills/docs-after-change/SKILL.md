---
name: docs-after-change
description: "Trigger: update docs, documentation after development, finished feature, before merging, README outdated, document a decision. Update only the docs a finished change made outdated."
license: Apache-2.0
metadata:
  author: scaffolds
  version: "1.0"
  based_on: "app-docs 1.0 (Apache-2.0)"
---

## Activation Contract

Use when the code of a change is finished and before its pull request is merged, or when asked to document something that already works. Do not use it to write specifications or plans.

## Hard Rules

- Read the final diff first. Document what the code does now, not what was planned.
- Update only what the change made outdated. If nothing did, say so and write nothing.
- Keep the documentation in the same pull request as the code.
- Each fact lives in one place. Link to it instead of copying it.
- Run every command and example you write. If you cannot, say which ones were not run.
- Never edit `CHANGELOG.md` when the repository generates it.
- Follow the language and the style of the document you edit.

## Decision Gates

If the repository says where its documentation goes, follow that. Otherwise:

| The change affects... | Update |
|---|---|
| How to run, configure or deploy the project | `README.md` |
| The structure, or how to add a feature | `AGENTS.md` |
| A rule that everyone follows | `docs/conventions.md` |
| A choice that is hard to undo or that someone will question later | A new decision in `docs/decisions` |
| An API | Its description in the code, so OpenAPI publishes it |
| How a person uses the product | Its user guide, if there is one |
| Only internal code | Nothing |

## Execution Steps

1. List what changed for someone who runs, uses or maintains the project.
2. Search the documentation for the old names, commands, settings and routes. Each result is a candidate.
3. Edit the files the table points to, with the [writing rules](references/writing.md).
4. For a decision, copy `docs/decisions/0000-template.md` with the next number and ask the user for any reason the code does not show. Never invent it. If it replaces another decision, mark the old one as replaced and do not rewrite it.
5. Check that links, paths and names exist.

## Output Contract

Return each file updated with the reason, the examples run and not run, and what needed no change.

## References

- [Writing rules](references/writing.md)
- For long guides use `cognitive-doc-design`, and for the design of a whole system `system-design`, if they are installed.
