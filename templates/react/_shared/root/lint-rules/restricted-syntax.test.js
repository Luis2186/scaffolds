import { options } from "./config.js";
import rule from "./restricted-syntax.js";
import { createTester } from "./tester.js";

// The selectors of the project, as config.js sets them: this tests what `pnpm lint` enforces.
const [, ...selectors] = options["project/restricted-syntax"];

const invalid = (code, count = 1) => ({
  code,
  options: selectors,
  errors: Array.from({ length: count }, () => ({ messageId: "restricted" })),
});
const valid = (code) => ({ code, options: selectors });

createTester().run("restricted-syntax", rule, {
  valid: [
    valid('import { useState } from "react"; const [a] = useState(0);'),
    valid("const el = <div className=\"p-4\" />;"),
    valid('it("works", () => {});'),
    valid('describe("group", () => { test("a", () => {}); });'),
    valid("const result = Memo.use();"),
    valid("const fit = 1;"),
    valid("scheduler.skip();"),
  ],
  invalid: [
    invalid("const a = React.useMemo(() => 1, []);"),
    invalid("const a = React.useCallback(() => 1, []);"),
    invalid("const A = React.memo(B);"),
    invalid('const el = <div style={{ color: "red" }} />;'),
    invalid('xit("a", () => {});'),
    invalid('xdescribe("a", () => {});'),
    invalid('fit("a", () => {});'),
    invalid('it.skip("a", () => {});'),
    invalid('it.only("a", () => {});'),
    invalid('test.fixme("a", () => {});'),
    invalid('describe.skipIf(true)("a", () => {});'),
    invalid('test.describe.only("a", () => {});'),
    // Two selectors can match one node: each reports.
    invalid('it.skip("a", () => { React.useMemo(() => 1, []); });', 2),
  ],
});
