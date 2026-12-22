import { defineConfig } from "oxlint";
import { base } from "./lint-rules/config.js";

// The Next.js rules of core-web-vitals (@next/eslint-plugin-next): the rules that keep pages fast and Next.js used as
// intended. oxlint runs them natively, except `no-location-assign-relative-destination`, which only the ESLint plugin
// has, so it runs as a JS plugin under the name `next-js`.
const nextjs = [
  "google-font-display",
  "google-font-preconnect",
  "next-script-for-ga",
  "no-async-client-component",
  "no-before-interactive-script-outside-document",
  "no-css-tags",
  "no-head-element",
  "no-html-link-for-pages",
  "no-img-element",
  "no-page-custom-font",
  "no-styled-jsx-in-document",
  "no-sync-scripts",
  "no-title-in-document-head",
  "no-typos",
  "no-unwanted-polyfillio",
  "inline-script-id",
  "no-assign-module-variable",
  "no-document-import-in-page",
  "no-duplicate-head",
  "no-head-import-in-document",
  "no-script-component-in-head",
];

const native = Object.fromEntries(nextjs.map((name) => [`nextjs/${name}`, "error"]));

// The shared checks are in lint-rules/config.js. lint-rules/project-rules.test.js checks that nothing here turns one off.
export default defineConfig({
  extends: [base],
  env: { browser: true, node: true },
  plugins: [...(base.plugins ?? []), "nextjs"],
  jsPlugins: [{ name: "next-js", specifier: "@next/eslint-plugin-next" }],
  rules: { ...native, "next-js/no-location-assign-relative-destination": "error" },
  ignorePatterns: [
    ".claude",
    ".next",
    "coverage",
    "playwright-report",
    "test-results",
    "next-env.d.ts",
    "*.config.{js,mjs}",
    "oxlint.config.ts",
    "lint-rules",
  ],
});
