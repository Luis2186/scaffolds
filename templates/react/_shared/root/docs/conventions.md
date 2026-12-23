# Conventions

These rules are the same for every React project. [AGENTS.md](../AGENTS.md) holds what is specific to this one.

Each rule says which tool checks it. A check that fails breaks `pnpm lint`, `pnpm typecheck` or `pnpm test`, and CI runs all three. The rules marked *review* cannot be decided by a tool and are left to people and agents. The local rules (JS plugin `project`) live in `lint-rules/`, each with its tests, and `oxlint.config.ts` turns them on with the shared base in `lint-rules/config.js`.

## Code

- **TypeScript is strict, and `any` is not an answer.** Data that comes from outside (an API, the URL, storage, environment variables) is `unknown` until a Zod schema parses it. An API response uses the schema of the client generated from the OpenAPI document (skill `api-contract`); a hand-written schema is only for what the document does not describe. Take the type from the schema with `z.infer`. *Checked by:* `tsc` in strict mode and the oxlint `typescript/` rules of typescript-eslint `strictTypeChecked`, type-aware through tsgolint (`typescript/no-explicit-any`, the `typescript/no-unsafe-*` rules). That the data is parsed with Zod is *review*.
- **Server data lives in TanStack Query**, never copied into component state. Build query keys in one place per feature, so that invalidating them is predictable. *Review.*
- **Forms use React Hook Form with a Zod schema.** The same schema validates and types the form. *Review.*
- **The React Compiler memoizes.** Do not add `useMemo`, `useCallback` or `memo` unless a measurement shows it is needed. *Checked by:* oxlint `no-restricted-imports` and the local rule `project/restricted-syntax` (also `React.useMemo`).
- **An effect is for synchronizing with something outside React.** State that can be computed from props or state is computed while rendering. *Checked by:* the JS plugin `eslint-plugin-react-you-might-not-need-an-effect` (`react-you-might-not-need-an-effect/`) and the React Compiler rules of the JS plugin `eslint-plugin-react-hooks` (`react-hooks-js/`, including `react-hooks-js/set-state-in-effect`).
- **Style with Tailwind classes.** Colors, fonts and spacing come from the theme in `src/styles.css` (`@theme`), never from values written in a component. Join classes with `cn()`. *Checked by:* the local rules `project/no-arbitrary-tailwind-values` (`bg-[#fff]`, `text-[13px]`, `p-[3px]`) and the local rule `project/restricted-syntax` (the JSX `style` attribute). Values that are variables (`bg-[var(--brand)]`) are allowed.
- **Accessible by default:** a real `<button>` or `<a>` for actions, a label for every field, and a page that works with the keyboard alone. The oxlint `jsx-a11y/` rules check part of it and the end-to-end tests check the rest with axe.
- **Lint errors are errors, and the answer is to fix them.** Do not hide a finding with `oxlint-disable`, `eslint-disable`, `@ts-ignore`, `@ts-expect-error`, a skipped test or a weaker setting. *Checked by:* `--deny-warnings`; oxlint `typescript/ban-ts-comment` (`@ts-ignore` and `@ts-nocheck` never, `@ts-expect-error` only with a description); the local rule `project/restricted-syntax` (`it.skip`, `it.only`, `test.fixme`, `xit` and the like).
- If a rule is wrong for a case, relax it only there, with the reason beside it: `// oxlint-disable-next-line <rule> -- <why>`. An agent asks before doing it. *Checked by:* the local rule `project/disable-reason` (a directive without ` -- <why>` fails, and `pnpm test` also finds the bare `/* oxlint-disable */` or `/* eslint-disable */` that oxlint cannot report, in `lint-rules/project-suppressions.test.js`), `--report-unused-disable-directives-severity error` (a directive that hides nothing fails), and `lint-rules/project-rules.test.js` (a rule that the shared base in `lint-rules/config.js` turns on, turned off in `oxlint.config.ts` at the top or in any override, fails `pnpm test`).
- **A call is not an argument of another call.** Give the inner result a name: `const sum = add(2, 2); average(sum)`, and `const heading = screen.getByRole("heading"); expect(heading)`. Method chains (`a.b().c()`), calls inside a function (`items.map((i) => i.id())`), calls inside an object or array literal (`z.object({ name: z.string() })`) and `new URL(path)` as an argument are fine. *Checked by:* the local rule `project/no-nested-calls`.
- **Features are independent.** A feature never imports another feature or `src/app`, and `src/shared` never imports a feature or `src/app`. *Checked by:* the local rule `project/feature-boundaries`. Naming, comments and where code belongs are *review*.

## Tests

- Component and unit tests use Vitest and Testing Library, next to the code they test (`*.test.ts` or `*.test.tsx`). Find elements as a person does: by role, label or text. *Checked by:* the oxlint `jsx-a11y/` rules for markup; the choice of query is *review*.
- A test that reaches the network fails, saying which request was not mocked. Mock what the code reads. *Checked by:* the test setup in `src/test/setup.ts`.
- End-to-end tests use Playwright in `e2e/` and run against the production build. Each page checks its accessibility with axe. *Checked by:* the e2e tests themselves (`pnpm e2e`).

## Dependencies

- Add packages with `pnpm add`, which writes the exact version. Commit `pnpm-lock.yaml` with the change. *Checked by:* CI installs with a frozen lockfile.
- pnpm refuses versions published less than 3 days ago, and packages that run install scripts unless `pnpm-workspace.yaml` allows them. Allow one only after reading what its script does. The `pnpm-security` skill explains each setting. *Checked by:* pnpm itself (`minimumReleaseAge`, `strictDepBuilds`).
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

## Hooks

`.claude/settings.json` runs the checks of this project for Claude Code at the right moment, and sends what fails back to the agent. Before writing a file it refuses secrets, hand edits to generated files (lockfiles, the EF model snapshot) and changes to a migration already on `main`. Before a command it refuses force pushes, `git reset --hard`, `rm -rf` outside the project and reading `.env`. After an edit it lints or builds what changed, and before finishing it runs the project's checks (lint, types and tests) if code changed. The hooks hold no rules of their own: change a rule in its tool, not in a hook.

## Skills

The skills in `.claude/skills` describe general practice. **When a skill and this project differ, this project wins.** [AGENTS.md](../AGENTS.md) says which skill to read for each task.

`release-versioning` and `docs-after-change` are not copied here: they are installed once per person from the Scaffolds repository, so every project uses the latest version.
