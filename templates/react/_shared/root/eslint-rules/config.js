// The checks that every project shares, for both eslint.config.js files. The conventions say what each one protects.
import plugin from "./index.js";

const memoized = "useMemo|useCallback|memo";

export const projectChecks = [
  {
    // A suppression that hides nothing is a leftover.
    linterOptions: { reportUnusedDisableDirectives: "error" },
  },
  {
    plugins: { project: plugin },
    rules: {
      "project/no-nested-calls": "error",
      "project/feature-boundaries": "error",
      "project/disable-reason": "error",
      "project/no-arbitrary-tailwind-values": "error",

      // `@ts-expect-error` only with a reason. `@ts-ignore` and `@ts-nocheck` never. (Other rules of
      // strictTypeChecked, such as no-explicit-any, already apply and are not repeated here.)
      "@typescript-eslint/ban-ts-comment": [
        "error",
        {
          "ts-ignore": true,
          "ts-nocheck": true,
          "ts-check": false,
          "ts-expect-error": "allow-with-description",
          minimumDescriptionLength: 10,
        },
      ],

      // The React Compiler memoizes, so `import { useMemo } from "react"` is not needed.
      "no-restricted-imports": [
        "error",
        {
          paths: [
            {
              name: "react",
              importNames: ["useMemo", "useCallback", "memo"],
              message: "The React Compiler memoizes. Remove it, or measure first and relax this rule there with the reason.",
            },
          ],
        },
      ],
      "no-restricted-syntax": [
        "error",
        {
          selector: `MemberExpression[object.name='React'][property.name=/^(${memoized})$/]`,
          message: "The React Compiler memoizes. Remove it, or measure first and relax this rule there with the reason.",
        },
        {
          selector: "JSXAttribute[name.name='style']",
          message: "Style with Tailwind classes. Put the value in the theme (@theme in src/styles.css).",
        },
        {
          selector: "CallExpression[callee.name=/^(xit|xtest|xdescribe|fit|fdescribe)$/]",
          message: "A skipped or focused test hides the others. Fix it or delete it.",
        },
        {
          selector: "MemberExpression[object.name=/^(it|test|describe|suite)$/][property.name=/^(skip|only|fixme|skipIf)$/]",
          message: "A skipped or focused test hides the others. Fix it or delete it.",
        },
        {
          selector: "MemberExpression[object.property.name='describe'][property.name=/^(skip|only|fixme)$/]",
          message: "A skipped or focused test hides the others. Fix it or delete it.",
        },
      ],
    },
  },
];
