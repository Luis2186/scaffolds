import { globSync } from "node:fs";
import { ESLint } from "eslint";
import { defineConfig } from "eslint/config";
import { expect, it } from "vitest";
import { presets } from "../eslint.config.js";
import { projectChecks } from "./config.js";

// The rules are relaxed one line at a time, with the reason beside it, never for a file or the whole project.
// This test compares eslint.config.js with the shared rule sets and the project checks alone: a rule they turn on
// that eslint.config.js turns off, for any file, fails here. A rule set to "warn" still fails `pnpm lint`.
const project = new ESLint({ cwd: process.cwd() });
const candidates = globSync(["src/**/*.{ts,tsx}", "e2e/**/*.ts", "*.ts"], { exclude: ["node_modules/**"] });
const ignored = await Promise.all(candidates.map((file) => project.isPathIgnored(file)));
// The files ESLint lints: the others have no configuration to compare.
const files = candidates.filter((_, index) => !ignored[index]);
const shared = new ESLint({
  cwd: process.cwd(),
  overrideConfigFile: true,
  overrideConfig: defineConfig([...presets, ...projectChecks]),
});

function severity(entry) {
  const level = Array.isArray(entry) ? entry[0] : entry;
  return { off: 0, warn: 1, error: 2 }[level] ?? level ?? 0;
}

it("has files to check", () => {
  expect(files.length).toBeGreaterThan(0);
});

it("turns off no rule of the shared rule sets or the project checks", async () => {
  const relaxed = [];
  for (const file of files) {
    const actual = await project.calculateConfigForFile(file);
    const expected = await shared.calculateConfigForFile(file);
    for (const [rule, entry] of Object.entries(expected.rules)) {
      if (severity(entry) > 0 && severity(actual.rules[rule]) === 0) relaxed.push(`${file}: ${rule}`);
    }
  }
  expect(relaxed).toEqual([]);
});

// The tools that docs/conventions.md names. Removing one of them from the shared rule sets removes its checks.
it.each(["@typescript-eslint", "react-hooks", "react-you-might-not-need-an-effect", "jsx-a11y-x", "project"])(
  "applies the rules of %s",
  async (tool) => {
    const [file] = files;
    const actual = await project.calculateConfigForFile(file);
    const applied = Object.entries(actual.rules).filter(([rule, entry]) => rule.startsWith(`${tool}/`) && severity(entry) > 0);
    expect(applied.length).toBeGreaterThan(0);
  },
);

it("reports every suppression that hides nothing", async () => {
  const [file] = files;
  const actual = await project.calculateConfigForFile(file);
  expect(severity(actual.linterOptions.reportUnusedDisableDirectives)).toBe(2);
});
