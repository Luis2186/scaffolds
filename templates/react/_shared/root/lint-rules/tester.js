import { RuleTester } from "oxlint/plugins-dev";
import { describe, it } from "vitest";

// Runs oxlint's RuleTester inside Vitest, so `pnpm test` covers the local rules. Columns are 0-indexed.
RuleTester.describe = describe;
RuleTester.it = it;

export function createTester() {
  return new RuleTester({ languageOptions: { parserOptions: { lang: "tsx" } } });
}
