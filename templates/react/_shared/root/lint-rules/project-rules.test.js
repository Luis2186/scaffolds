import { execFileSync } from "node:child_process";
import { globSync } from "node:fs";
import { createRequire } from "node:module";
import { dirname, join } from "node:path";
import { expect, it } from "vitest";
import { base, rules } from "./config.js";

// The rules are relaxed one line at a time, with the reason beside it, never for a file or the whole project.
// This test compares the config of the project (oxlint.config.ts, as `oxlint --print-config` resolves it) with the
// shared base in config.js: a rule the base turns on that the project turns off, at the top or in any override, fails here.
// A rule set to "warn" still fails `pnpm lint`, which runs with `--deny-warnings`.
const require = createRequire(import.meta.url);
const packageFile = require.resolve("oxlint/package.json");
const folder = dirname(packageFile);
const oxlint = join(folder, "bin", "oxlint");

function run(...args) {
  return execFileSync(process.execPath, [oxlint, ...args], { cwd: process.cwd(), encoding: "utf8" });
}

const printed = run("--print-config");
const project = JSON.parse(printed);
const linted = run("--debug=files").split("\n").filter(Boolean);

function level(entry) {
  const value = Array.isArray(entry) ? entry[0] : entry;
  return value ?? "allow";
}

// `--print-config` writes the plugin of jsx-a11y as `jsx_a11y`.
function canonical(rule) {
  return rule.replace(/^jsx-a11y\//, "jsx_a11y/");
}

function isOn(entry) {
  const value = level(entry);
  return value === "deny" || value === "error" || value === "warn";
}

const shared = Object.entries(rules)
  .filter(([, entry]) => isOn(entry))
  .map(([rule]) => canonical(rule));

it("has files to check", () => {
  const sources = linted.filter((file) => file.startsWith("src/"));
  expect(sources.length).toBeGreaterThan(0);
});

it("turns off no rule of the shared base at the top of the config", () => {
  const relaxed = shared.filter((rule) => !isOn(project.rules[rule]));
  expect(relaxed).toEqual([]);
});

it("turns off no rule of the shared base in an override", () => {
  const relaxed = [];
  for (const override of project.overrides ?? []) {
    for (const rule of shared) {
      const entry = override.rules?.[rule];
      if (entry !== undefined && !isOn(entry)) relaxed.push(`${override.files.join(",")}: ${rule}`);
    }
  }
  expect(relaxed).toEqual([]);
});

it("has no other config file that could relax a rule for a folder", () => {
  const found = globSync(["**/oxlint.config.{ts,js,mjs,cjs}", "**/.oxlintrc.json{,c}"], {
    exclude: ["node_modules/**", ".git/**"],
  });
  expect(found).toEqual(["oxlint.config.ts"]);
});

// The tools that docs/conventions.md names. Removing one of them from the base removes its checks.
it.each(["typescript/", "react-hooks-js/", "react-you-might-not-need-an-effect/", "jsx_a11y/", "project/"])(
  "applies the rules of %s",
  (tool) => {
    const applied = Object.entries(project.rules).filter(([rule, entry]) => rule.startsWith(tool) && isOn(entry));
    expect(applied.length).toBeGreaterThan(0);
  },
);

it("loads every JS plugin of the base", () => {
  const names = project.jsPlugins.map((plugin) => (typeof plugin === "string" ? plugin : plugin.specifier));
  const expected = base.jsPlugins.map((plugin) => (typeof plugin === "string" ? plugin : plugin.specifier));
  const missing = expected.filter((specifier) => !names.includes(specifier));
  expect(missing).toEqual([]);
});

it("reports every suppression that hides nothing, and types its checks", () => {
  expect(project.options.reportUnusedDisableDirectives).toBe("deny");
  expect(project.options.typeAware).toBe(true);
});
