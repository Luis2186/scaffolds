import { RuleTester } from "eslint";
import tseslint from "typescript-eslint";
import { describe, it } from "vitest";

// Runs ESLint's RuleTester inside Vitest, so `pnpm test` covers the local rules.
RuleTester.describe = describe;
RuleTester.it = it;
RuleTester.itOnly = it.only;

export function createTester() {
  return new RuleTester({
    // A stand-in, so that a test can write a directive for a rule other than the one under test.
    plugins: { x: { rules: { other: { create: () => ({}) } } } },
    languageOptions: {
      parser: tseslint.parser,
      parserOptions: { ecmaFeatures: { jsx: true } },
    },
  });
}
