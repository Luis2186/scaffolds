import { Linter } from "eslint";
import { expect, it } from "vitest";
import { createTester } from "./tester.js";
import rule from "./disable-reason.js";

const invalid = (code) => ({ code, errors: [{ messageId: "reason" }] });

createTester().run("disable-reason", rule, {
  valid: [
    "// eslint-disable-next-line x/other -- the CLI prints its result\nconsole.log(1);",
    "console.log(1); // eslint-disable-line x/other -- the CLI prints its result",
    "/* eslint-disable x/other -- the whole file is a CLI */\nconsole.log(1);",
    "// eslint-enable\nconst a = 1;",
    "/* eslint-enable x/other */\nconst a = 1;",
    "// A comment that mentions eslint-disable in the middle.\nconst a = 1;",
    "// regular comment\nconst a = 1;",
  ],
  invalid: [
    invalid("// eslint-disable-next-line x/other\nconsole.log(1);"),
    invalid("// eslint-disable-next-line\nconsole.log(1);"),
    invalid("console.log(1); // eslint-disable-line x/other"),
    invalid("const a = 1;\n/* eslint-disable x/other */\nconsole.log(1);"),
    invalid("// eslint-disable-next-line x/other -- \nconsole.log(1);"),
  ],
});

// A bare `eslint-disable` also hides this rule's own report, so inline directives are turned off to see it.
// The project test (project-suppressions.test.js) lints the real files this way.
it("reports a bare eslint-disable once inline directives cannot hide it", () => {
  const linter = new Linter();
  const config = [
    {
      plugins: { project: { rules: { "disable-reason": rule } } },
      rules: { "project/disable-reason": "error" },
      linterOptions: { noInlineConfig: true },
    },
  ];

  const bare = linter.verify("/* eslint-disable */\nconsole.log(1);", config);
  const line = linter.verify("console.log(1); // eslint-disable-line", config);

  expect(bare.filter((message) => message.ruleId === "project/disable-reason")).toHaveLength(1);
  expect(line.filter((message) => message.ruleId === "project/disable-reason")).toHaveLength(1);
});
