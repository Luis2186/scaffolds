import { ESLint } from "eslint";
import tseslint from "typescript-eslint";
import { expect, it } from "vitest";
import plugin from "./index.js";

// `/* eslint-disable */` and `// eslint-disable-line` hide the rule that asks for their reason, so ESLint cannot
// report them while it runs. This test lints the project with inline directives turned off, which shows them.
it("finds no eslint-disable directive without a reason in the project", async () => {
  const eslint = new ESLint({
    cwd: process.cwd(),
    overrideConfigFile: true,
    errorOnUnmatchedPattern: false,
    overrideConfig: [
      {
        files: ["**/*.{js,mjs,ts,tsx}"],
        plugins: { project: plugin },
        languageOptions: { parser: tseslint.parser, parserOptions: { ecmaFeatures: { jsx: true } } },
        rules: { "project/disable-reason": "error" },
        linterOptions: { noInlineConfig: true },
      },
    ],
  });

  const results = await eslint.lintFiles(["src", "e2e", "*.{js,mjs,ts}", "eslint-rules"]);

  const missing = results.flatMap((result) =>
    result.messages
      .filter((message) => message.ruleId === "project/disable-reason")
      .map((message) => `${result.filePath}:${String(message.line)}`),
  );
  expect(missing).toEqual([]);
});
