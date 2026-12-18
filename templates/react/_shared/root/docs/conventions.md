# Conventions

These rules are the same for every React project. [AGENTS.md](../AGENTS.md) holds what is specific to this one.

## Code

- **TypeScript is strict, and `any` is not an answer.** Data that comes from outside (an API, the URL, storage, environment variables) is `unknown` until a Zod schema parses it. Take the type from the schema with `z.infer`.
- **Server data lives in TanStack Query**, never copied into component state. Build query keys in one place per feature, so that invalidating them is predictable.
- **Forms use React Hook Form with a Zod schema.** The same schema validates and types the form.
- **The React Compiler memoizes.** Do not add `useMemo`, `useCallback` or `memo` unless a measurement shows it is needed.
- **An effect is for synchronizing with something outside React.** State that can be computed from props or state is computed while rendering.
- **Style with Tailwind classes.** Colors, fonts and spacing come from the theme in `src/styles.css` (`@theme`), never from values written in a component. Join classes with `cn()`.
- **Accessible by default:** a real `<button>` or `<a>` for actions, a label for every field, and a page that works with the keyboard alone. ESLint checks part of it and the end-to-end tests check the rest with axe.
- **Lint errors are errors, and the answer is to fix them.** Do not hide a finding with `eslint-disable`, `@ts-ignore`, `@ts-expect-error`, a skipped test or a weaker setting.
- If a rule is wrong for a case, relax it only there, with the reason beside it. An agent asks before doing it.

## Tests

- Component and unit tests use Vitest and Testing Library, next to the code they test (`*.test.ts` or `*.test.tsx`). Find elements as a person does: by role, label or text.
- A test that reaches the network fails, saying which request was not mocked. Mock what the code reads.
- End-to-end tests use Playwright in `e2e/` and run against the production build. Each page checks its accessibility with axe.

## Dependencies

- Add packages with `pnpm add`, which writes the exact version. Commit `pnpm-lock.yaml` with the change.
- pnpm refuses versions published less than 3 days ago, and packages that run install scripts unless `pnpm-workspace.yaml` allows them. Allow one only after reading what its script does. The `pnpm-security` skill explains each setting.
- Node.js is pinned in `package.json` (`devEngines`), and pnpm downloads that version by itself. Change it there, in CI and in the Dockerfile together.

## Versions and GitHub

`main` is always ready to release. Every change reaches it through a pull request, merged by squash, so **the title of the pull request becomes the commit, and the commit decides the version**.

| Title | Version | When |
|---|---|---|
| `fix: ...` or `perf: ...` | 1.4.2 to 1.4.3 | Corrects or speeds up something that already existed |
| `feat: ...` | 1.4.2 to 1.5.0 | Adds something, and nothing that worked stops working |
| `feat!: ...` or `fix!: ...` | 1.4.2 to 2.0.0 | Someone who uses the API has to change their code |
| `revert: ...` | 1.4.2 to 1.4.3 | Undoes an earlier change |
| `docs:`, `refactor:`, `test:`, `build:`, `ci:`, `chore:` | No release | Users do not notice it |

Before 1.0.0, a `!` change raises the minor version: 0.4.2 to 0.5.0. Only the title counts: the description is not kept in the commit, so mark a breaking change with `!` and not with a note.

Each push to `main` updates a release pull request with the next version and the changelog. When you want to release, press "Approve workflows to run" in it, wait for the checks and merge it: that creates the tag and the GitHub release. GitHub asks for that approval because a workflow opened the pull request. Never edit the version or `CHANGELOG.md` by hand.

To publish 1.0.0, add `"release-as": "1.0.0"` next to `"release-type"` in `release-please-config.json`, in a `feat:` pull request. Remove that line after the release, or every version will be 1.0.0.

The `release-versioning` skill guides all of this, and what to do when a check fails.

## Documentation

Write it when the code is finished and **before merging, in the same pull request**. Update what the change made outdated, and nothing else: `README.md` to run it, `AGENTS.md` for the structure, this file for the rules, and `docs/decisions` for a choice that is hard to undo. Decisions are not rewritten: add another and mark the old one as replaced. The `docs-after-change` skill guides it.

## Skills

The skills in `.claude/skills` describe general practice. **When a skill and this project differ, this project wins.** [AGENTS.md](../AGENTS.md) says which skill to read for each task.

`release-versioning` and `docs-after-change` are not copied here: they are installed once per person from the Scaffolds repository, so every project uses the latest version.
