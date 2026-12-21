import { execFileSync } from "node:child_process";
import { globSync, mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from "node:fs";
import { createRequire } from "node:module";
import { tmpdir } from "node:os";
import { dirname, join } from "node:path";
import { expect, it } from "vitest";

// `/* oxlint-disable */` and `// eslint-disable-line` hide the rule that asks for their reason, so oxlint cannot
// report them while it lints the real files. This test lints a copy of the files in which `disable` of every
// directive is renamed to `disabl3`, which hides nothing, with the rule set to look for that word.
const require = createRequire(import.meta.url);
const packageFile = require.resolve("oxlint/package.json");
const folder = dirname(packageFile);
const oxlint = join(folder, "bin", "oxlint");
const plugin = join(import.meta.dirname, "index.js");
const directive = /\b(eslint|oxlint)-disable/g;

function copyRenamed(root, file, target) {
  const source = join(root, file);
  const text = readFileSync(source, "utf8");
  const renamed = text.replace(directive, "$1-disabl3");
  const copy = join(target, file);
  const parent = dirname(copy);
  mkdirSync(parent, { recursive: true });
  writeFileSync(copy, renamed);
}

function lint(scratch) {
  const config = {
    categories: { correctness: "off" },
    jsPlugins: [plugin],
    rules: { "project/disable-reason": ["error", { directive: "disabl3" }] },
    options: { reportUnusedDisableDirectives: "off" },
  };
  const configFile = join(scratch, "oxlintrc.json");
  const json = JSON.stringify(config);
  writeFileSync(configFile, json);
  const args = [oxlint, "-c", configFile, "--disable-nested-config", "--no-ignore", "-f", "json", "files"];
  try {
    return execFileSync(process.execPath, args, { cwd: scratch, encoding: "utf8" });
  } catch (error) {
    // oxlint exits with 1 when it reports something: the report is on its stdout.
    return error.stdout;
  }
}

// The directives without a reason, as `path:line`, in the files that `patterns` select inside `root`.
function findBare(root, patterns) {
  const scratch = mkdtempSync(join(tmpdir(), "suppressions-"));
  try {
    const files = globSync(patterns, { cwd: root, exclude: ["node_modules/**", ".git/**"] });
    const target = join(scratch, "files");
    for (const file of files) copyRenamed(root, file, target);
    const output = lint(scratch);
    const report = JSON.parse(output);
    return report.diagnostics
      .filter((item) => item.code === "project(disable-reason)")
      .map((item) => `${item.filename.replace(/^files[\\/]/, "").replaceAll("\\", "/")}:${String(item.labels[0].span.line)}`);
  } finally {
    rmSync(scratch, { recursive: true, force: true });
  }
}

it("finds a directive without a reason (the check itself works)", () => {
  const fixture = mkdtempSync(join(tmpdir(), "fixture-"));
  try {
    const first = join(fixture, "a.ts");
    const second = join(fixture, "b.ts");
    writeFileSync(first, "/* oxlint-disable */\nexport const a = 1;\n// eslint-disable-next-line x -- ok\nexport const b = 2;\n");
    writeFileSync(second, "export const c = 3; // eslint-disable-line x\n");
    const found = findBare(fixture, ["*.ts"]);
    const sorted = found.toSorted();
    expect(sorted).toEqual(["a.ts:1", "b.ts:1"]);
  } finally {
    rmSync(fixture, { recursive: true, force: true });
  }
});

it("finds no eslint-disable or oxlint-disable directive without a reason in the project", () => {
  const missing = findBare(process.cwd(), ["src/**/*.{ts,tsx}", "e2e/**/*.ts", "*.{js,mjs,ts}", "lint-rules/**/*.js"]);
  expect(missing).toEqual([]);
});
