import js from "@eslint/js";
import nextPlugin from "@next/eslint-plugin-next";
import { defineConfig, globalIgnores } from "eslint/config";
import jsxA11y from "eslint-plugin-jsx-a11y-x";
import reactHooks from "eslint-plugin-react-hooks";
import youMightNotNeedAnEffect from "eslint-plugin-react-you-might-not-need-an-effect";
import globals from "globals";
import tseslint from "typescript-eslint";
import { projectChecks } from "./eslint-rules/config.js";

export default defineConfig([
  globalIgnores([".claude", ".next", "coverage", "playwright-report", "test-results", "next-env.d.ts", "*.config.{js,mjs}", "eslint-rules"]),
  js.configs.recommended,
  tseslint.configs.strictTypeChecked,
  reactHooks.configs.flat["recommended-latest"],
  // The rules that keep pages fast (Core Web Vitals) and Next.js used as intended.
  nextPlugin.configs["core-web-vitals"],
  // An effect that only derives state from props or state is state the render could have computed.
  youMightNotNeedAnEffect.configs.recommended,
  // Catches what only a screen reader would report: a label bound to nothing, a click on a plain div.
  jsxA11y.configs.recommended,
  // The checks every project shares: nested calls, feature boundaries, reasons for suppressions, and the conventions.
  ...projectChecks,
  {
    languageOptions: {
      globals: { ...globals.browser, ...globals.node },
      parserOptions: { projectService: true, tsconfigRootDir: import.meta.dirname },
    },
  },
]);
