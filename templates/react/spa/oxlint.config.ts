import { defineConfig } from "oxlint";
import { base } from "./lint-rules/config.js";

// The shared checks are in lint-rules/config.js. lint-rules/project-rules.test.js checks that nothing here turns one off.
export default defineConfig({
  extends: [base],
  // The files that run in Node, not in the browser.
  overrides: [{ files: ["vite.config.ts", "playwright.config.ts", "orval.config.ts", "e2e/**"], env: { node: true } }],
  ignorePatterns: [".claude", "dist", "coverage", "playwright-report", "test-results", "src/shared/api/generated", "oxlint.config.ts", "lint-rules"],
});
