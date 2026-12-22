// The checks that every project shares, for both oxlint.config.ts files. The conventions (docs/conventions.md) say
// what each one protects. A rule written here is an error: oxlint runs with `--deny-warnings`, so a warning would
// fail too, and project-rules.test.js checks that the project's own config never turns one of them off.
import { join } from "node:path";
import { defineConfig } from "oxlint";

const memoized = "useMemo|useCallback|memo";
const memoMessage = "The React Compiler memoizes. Remove it, or measure first and relax this rule there with the reason.";
const skippedMessage = "A skipped or focused test hides the others. Fix it or delete it.";

// Native rules, by plugin. The names are the ones of ESLint, typescript-eslint and eslint-plugin-jsx-a11y.
export const core = [
  "for-direction",
  "no-array-constructor",
  "no-async-promise-executor",
  "no-case-declarations",
  "no-compare-neg-zero",
  "no-cond-assign",
  "no-constant-binary-expression",
  "no-constant-condition",
  "no-control-regex",
  "no-debugger",
  "no-delete-var",
  "no-dupe-else-if",
  "no-duplicate-case",
  "no-empty",
  "no-empty-character-class",
  "no-empty-pattern",
  "no-empty-static-block",
  "no-ex-assign",
  "no-extra-boolean-cast",
  "no-fallthrough",
  "no-global-assign",
  "no-invalid-regexp",
  "no-irregular-whitespace",
  "no-loss-of-precision",
  "no-misleading-character-class",
  "no-nonoctal-decimal-escape",
  "no-prototype-builtins",
  "no-regex-spaces",
  "no-self-assign",
  "no-shadow-restricted-names",
  "no-sparse-arrays",
  "no-unassigned-vars",
  "no-unexpected-multiline",
  "no-unsafe-finally",
  "no-unsafe-optional-chaining",
  "no-unused-expressions",
  "no-unused-labels",
  "no-unused-private-class-members",
  "no-unused-vars",
  "no-useless-assignment",
  "no-useless-backreference",
  "no-useless-catch",
  "no-useless-constructor",
  "no-useless-escape",
  "no-var",
  "prefer-const",
  "prefer-rest-params",
  "prefer-spread",
  "preserve-caught-error",
  "require-yield",
  "use-isnan",
  "valid-typeof",
];

// typescript-eslint `strictTypeChecked`. The ones that need types run through tsgolint (`options.typeAware`).
export const typescript = [
  "await-thenable",
  "ban-ts-comment",
  "no-array-delete",
  "no-base-to-string",
  "no-confusing-void-expression",
  "no-deprecated",
  "no-duplicate-enum-values",
  "no-duplicate-type-constituents",
  "no-dynamic-delete",
  "no-empty-object-type",
  "no-explicit-any",
  "no-extra-non-null-assertion",
  "no-extraneous-class",
  "no-floating-promises",
  "no-for-in-array",
  "no-generated-empty-object-type",
  "no-implied-eval",
  "no-invalid-void-type",
  "no-meaningless-void-operator",
  "no-misused-new",
  "no-misused-promises",
  "no-misused-spread",
  "no-mixed-enums",
  "no-namespace",
  "no-non-null-asserted-nullish-coalescing",
  "no-non-null-asserted-optional-chain",
  "no-non-null-assertion",
  "no-redundant-type-constituents",
  "no-require-imports",
  "no-this-alias",
  "no-unnecessary-boolean-literal-compare",
  "no-unnecessary-condition",
  "no-unnecessary-template-expression",
  "no-unnecessary-type-arguments",
  "no-unnecessary-type-assertion",
  "no-unnecessary-type-constraint",
  "no-unnecessary-type-conversion",
  "no-unnecessary-type-parameters",
  "no-unsafe-argument",
  "no-unsafe-assignment",
  "no-unsafe-call",
  "no-unsafe-class-instance-assignment",
  "no-unsafe-declaration-merging",
  "no-unsafe-enum-assignment",
  "no-unsafe-enum-comparison",
  "no-unsafe-function-type",
  "no-unsafe-member-access",
  "no-unsafe-return",
  "no-unsafe-unary-minus",
  "no-useless-default-assignment",
  "no-wrapper-object-types",
  "only-throw-error",
  "prefer-as-const",
  "prefer-literal-enum-member",
  "prefer-namespace-keyword",
  "prefer-promise-reject-errors",
  "prefer-reduce-type-parameter",
  "prefer-return-this-type",
  "related-getter-setter-pairs",
  "require-await",
  "restrict-plus-operands",
  "restrict-template-expressions",
  "return-await",
  "triple-slash-reference",
  "unbound-method",
  "unified-signatures",
  "use-unknown-in-catch-callback-variable",
];

// jsx-a11y `recommended`, as eslint-plugin-jsx-a11y-x sets it.
export const a11y = [
  "alt-text",
  "anchor-has-content",
  "anchor-is-valid",
  "aria-activedescendant-has-tabindex",
  "aria-props",
  "aria-proptypes",
  "aria-role",
  "aria-unsupported-elements",
  "autocomplete-valid",
  "click-events-have-key-events",
  "heading-has-content",
  "html-has-lang",
  "iframe-has-title",
  "img-redundant-alt",
  "interactive-supports-focus",
  "label-has-associated-control",
  "media-has-caption",
  "mouse-events-have-key-events",
  "no-access-key",
  "no-autofocus",
  "no-distracting-elements",
  "no-interactive-element-to-noninteractive-role",
  "no-noninteractive-element-interactions",
  "no-noninteractive-element-to-interactive-role",
  "no-noninteractive-tabindex",
  "no-redundant-roles",
  "no-static-element-interactions",
  "role-has-required-aria-props",
  "role-supports-aria-props",
  "scope",
  "tabindex-no-positive",
];

// eslint-plugin-react-hooks `recommended-latest`: the rules of hooks and the React Compiler rules. It is a JS plugin
// because oxlint has no native version of the compiler rules.
export const hooks = [
  "rules-of-hooks",
  "exhaustive-deps",
  "static-components",
  "use-memo",
  "void-use-memo",
  "preserve-manual-memoization",
  "incompatible-library",
  "immutability",
  "globals",
  "refs",
  "set-state-in-effect",
  "error-boundaries",
  "purity",
  "set-state-in-render",
  "unsupported-syntax",
  "config",
  "gating",
];

// eslint-plugin-react-you-might-not-need-an-effect `recommended`.
export const effects = [
  "no-derived-state",
  "no-chain-state-updates",
  "no-event-handler",
  "no-adjust-state-on-prop-change",
  "no-reset-all-state-on-prop-change",
  "no-pass-live-state-to-parent",
  "no-pass-data-to-parent",
  "no-external-store-subscription",
  "no-initialize-state",
];

// The local rules (lint-rules/index.js).
export const local = ["no-nested-calls", "feature-boundaries", "disable-reason", "no-arbitrary-tailwind-values"];

const enable = (prefix, names) => Object.fromEntries(names.map((name) => [`${prefix}${name}`, "error"]));

// The options that go with a rule.
export const options = {
  "typescript/ban-ts-comment": [
    "error",
    // `@ts-expect-error` only with a reason. `@ts-ignore` and `@ts-nocheck` never.
    {
      "ts-ignore": true,
      "ts-nocheck": true,
      "ts-check": false,
      "ts-expect-error": "allow-with-description",
      minimumDescriptionLength: 10,
    },
  ],
  "typescript/restrict-plus-operands": [
    "error",
    { allowAny: false, allowBoolean: false, allowNullish: false, allowNumberAndString: false, allowRegExp: false },
  ],
  "typescript/restrict-template-expressions": [
    "error",
    { allowAny: false, allowBoolean: false, allowNever: false, allowNullish: false, allowNumber: false, allowRegExp: false },
  ],
  "typescript/return-await": ["error", "error-handling-correctness-only"],
  // The options of eslint-plugin-jsx-a11y-x `recommended`, so that the native rules judge the same markup.
  "jsx-a11y/interactive-supports-focus": [
    "error",
    { tabbable: ["button", "checkbox", "link", "searchbox", "spinbutton", "switch", "textbox"] },
  ],
  "jsx-a11y/no-interactive-element-to-noninteractive-role": ["error", { tr: ["none", "presentation"], canvas: ["img"] }],
  "jsx-a11y/no-noninteractive-element-interactions": [
    "error",
    {
      handlers: ["onClick", "onError", "onLoad", "onMouseDown", "onMouseUp", "onKeyPress", "onKeyDown", "onKeyUp"],
      alert: ["onKeyUp", "onKeyDown", "onKeyPress"],
      body: ["onError", "onLoad"],
      dialog: ["onKeyUp", "onKeyDown", "onKeyPress"],
      iframe: ["onError", "onLoad"],
      img: ["onError", "onLoad"],
    },
  ],
  "jsx-a11y/no-noninteractive-element-to-interactive-role": [
    "error",
    {
      ul: ["listbox", "menu", "menubar", "radiogroup", "tablist", "tree", "treegrid"],
      ol: ["listbox", "menu", "menubar", "radiogroup", "tablist", "tree", "treegrid"],
      li: ["menuitem", "menuitemradio", "menuitemcheckbox", "option", "row", "tab", "treeitem"],
      table: ["grid"],
      td: ["gridcell"],
      fieldset: ["radiogroup", "presentation"],
    },
  ],
  "jsx-a11y/no-noninteractive-tabindex": ["error", { tags: [], roles: ["tabpanel"], allowExpressionValues: true }],
  "jsx-a11y/no-static-element-interactions": [
    "error",
    {
      allowExpressionValues: true,
      handlers: ["onClick", "onMouseDown", "onMouseUp", "onKeyPress", "onKeyDown", "onKeyUp"],
    },
  ],
  // The React Compiler memoizes, so `import { useMemo } from "react"` is not needed.
  "no-restricted-imports": [
    "error",
    { paths: [{ name: "react", importNames: ["useMemo", "useCallback", "memo"], message: memoMessage }] },
  ],
  // What ESLint's `no-restricted-syntax` did, as the local rule `project/restricted-syntax`.
  "project/restricted-syntax": [
    "error",
    { selector: `MemberExpression[object.name='React'][property.name=/^(${memoized})$/]`, message: memoMessage },
    {
      selector: "JSXAttribute[name.name='style']",
      message: "Style with Tailwind classes. Put the value in the theme (@theme in src/styles.css).",
    },
    { selector: "CallExpression[callee.name=/^(xit|xtest|xdescribe|fit|fdescribe)$/]", message: skippedMessage },
    {
      selector: "MemberExpression[object.name=/^(it|test|describe|suite)$/][property.name=/^(skip|only|fixme|skipIf)$/]",
      message: skippedMessage,
    },
    { selector: "MemberExpression[object.property.name='describe'][property.name=/^(skip|only|fixme)$/]", message: skippedMessage },
  ],
};

// The rules of the base, by name. project-rules.test.js reads them to compare with the project's config.
export const rules = {
  ...enable("", core),
  ...enable("typescript/", typescript),
  ...enable("jsx-a11y/", a11y),
  ...enable("react-hooks-js/", hooks),
  ...enable("react-you-might-not-need-an-effect/", effects),
  ...enable("project/", local),
  ...options,
};

export const base = defineConfig({
  // Only the rules above run: no category is turned on by itself.
  categories: { correctness: "off" },
  // The globals of the browser, as ESLint had them: rules that ask whether `location` or `window` is the global one need them.
  env: { browser: true },
  plugins: ["typescript", "jsx-a11y"],
  jsPlugins: [
    { name: "react-hooks-js", specifier: "eslint-plugin-react-hooks" },
    "eslint-plugin-react-you-might-not-need-an-effect",
    join(import.meta.dirname, "index.js"),
  ],
  options: {
    typeAware: true,
    // A suppression that hides nothing is a leftover.
    reportUnusedDisableDirectives: "error",
  },
  rules,
});
