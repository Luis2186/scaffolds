import { createTester } from "./tester.js";
import rule from "./disable-reason.js";

const invalid = (code) => ({ code, errors: [{ messageId: "reason" }] });

// A real bare directive hides the report of this rule, so project-suppressions.test.js lints the project with the
// directives renamed. The cases here use directives that hide nothing else.
createTester().run("disable-reason", rule, {
  valid: [
    "// eslint-disable-next-line x/other -- the CLI prints its result\nconsole.log(1);",
    "console.log(1); // eslint-disable-line x/other -- the CLI prints its result",
    "/* eslint-disable x/other -- the whole file is a CLI */\nconsole.log(1);",
    "// oxlint-disable-next-line x/other -- the CLI prints its result\nconsole.log(1);",
    "console.log(1); // oxlint-disable-line x/other -- the CLI prints its result",
    "/* oxlint-disable x/other -- the whole file is a CLI */\nconsole.log(1);",
    "// eslint-enable\nconst a = 1;",
    "/* eslint-enable x/other */\nconst a = 1;",
    "// oxlint-enable\nconst a = 1;",
    "// A comment that mentions eslint-disable in the middle.\nconst a = 1;",
    "// regular comment\nconst a = 1;",
    // Another word is not a directive unless the option names it.
    "// eslint-disabl3-next-line x/other\nconsole.log(1);",
  ],
  invalid: [
    invalid("// eslint-disable-next-line x/other\nconsole.log(1);"),
    invalid("// eslint-disable-next-line\nconsole.log(1);"),
    invalid("console.log(1); // eslint-disable-line x/other"),
    invalid("const a = 1;\n/* eslint-disable x/other */\nconsole.log(1);"),
    invalid("// eslint-disable-next-line x/other -- \nconsole.log(1);"),
    invalid("// oxlint-disable-next-line x/other\nconsole.log(1);"),
    invalid("console.log(1); // oxlint-disable-line x/other"),
    invalid("/* oxlint-disable x/other */\nconsole.log(1);"),
    invalid("/* oxlint-disable */\nconsole.log(1);"),
    { code: "// eslint-disabl3-next-line x/other\nconsole.log(1);", options: [{ directive: "disabl3" }], errors: [{ messageId: "reason" }] },
  ],
});
