import js from "@eslint/js";
import { defineConfig, globalIgnores } from "eslint/config";
import jsxA11y from "eslint-plugin-jsx-a11y-x";
import reactHooks from "eslint-plugin-react-hooks";
import youMightNotNeedAnEffect from "eslint-plugin-react-you-might-not-need-an-effect";
import globals from "globals";
import tseslint from "typescript-eslint";
import { projectChecks } from "./eslint-rules/config.js";

// The shared rule sets. eslint-rules/project-rules.test.js checks that no rule they turn on is turned off later.
export const presets = [
  js.configs.recommended,
  tseslint.configs.strictTypeChecked,
  reactHooks.configs.flat["recommended-latest"],
  // An effect that only derives state from props or state is state the render could have computed.
  youMightNotNeedAnEffect.configs.recommended,
  // Catches what only a screen reader would report: a label bound to nothing, a click on a plain div.
  jsxA11y.configs.recommended,
];

export default defineConfig([
  globalIgnores([".claude", "dist", "coverage", "playwright-report", "test-results", "eslint.config.js", "eslint-rules"]),
  ...presets,
  // The checks every project shares: nested calls, feature boundaries, reasons for suppressions, and the conventions.
  ...projectChecks,
  {
    languageOptions: {
      globals: globals.browser,
      parserOptions: { projectService: true, tsconfigRootDir: import.meta.dirname },
    },
  },
  {
    files: ["vite.config.ts", "playwright.config.ts", "e2e/**"],
    languageOptions: { globals: globals.node },
  },
]);
