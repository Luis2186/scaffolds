// The checks that this project adds to ESLint. The tests are next to each rule (`*.test.js`).
import disableReason from "./disable-reason.js";
import featureBoundaries from "./feature-boundaries.js";
import noArbitraryTailwindValues from "./no-arbitrary-tailwind-values.js";
import noNestedCalls from "./no-nested-calls.js";

export default {
  meta: { name: "project" },
  rules: {
    "disable-reason": disableReason,
    "feature-boundaries": featureBoundaries,
    "no-arbitrary-tailwind-values": noArbitraryTailwindValues,
    "no-nested-calls": noNestedCalls,
  },
};
