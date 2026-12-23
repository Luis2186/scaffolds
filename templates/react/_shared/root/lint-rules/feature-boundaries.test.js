import { createTester } from "./tester.js";
import rule from "./feature-boundaries.js";

const feature = (name) => `/project/src/features/${name}/page.tsx`;
const shared = "/project/src/shared/lib/helper.ts";
const app = "/project/src/app/router.tsx";
const bad = (code, filename, messageId) => ({ code, filename, errors: [{ messageId }] });

createTester().run("feature-boundaries", rule, {
  valid: [
    // Inside its own feature.
    { code: 'import { x } from "./x";', filename: feature("home") },
    { code: 'import { x } from "../home/x";', filename: feature("home") },
    { code: 'import { x } from "../../shared/lib/x";', filename: feature("home") },
    { code: 'import { x } from "@/shared/lib/x";', filename: feature("home") },
    // A package, even one named like a folder.
    { code: 'import { x } from "features/x";', filename: feature("home") },
    { code: 'import React from "react";', filename: shared },
    // Shared uses shared, and the shell can use features.
    { code: 'import { x } from "./cn";', filename: shared },
    { code: 'import { x } from "../ui/button";', filename: shared },
    { code: 'import { HomePage } from "../features/home/home-page";', filename: app },
    // A file outside src is not checked.
    { code: 'import { x } from "../src/features/home/x";', filename: "/project/e2e/a.spec.ts" },
  ],
  invalid: [
    bad('import { x } from "../orders/x";', feature("home"), "feature"),
    bad('import { x } from "../../features/orders/x";', feature("home"), "feature"),
    bad('import { x } from "@/features/orders/x";', feature("home"), "feature"),
    bad('import type { X } from "../orders/x";', feature("home"), "feature"),
    bad('export { x } from "../orders/x";', feature("home"), "feature"),
    bad('export * from "../orders/x";', feature("home"), "feature"),
    bad('const page = import("../orders/x");', feature("home"), "feature"),
    bad('import { x } from "../orders/x";', "C:\\project\\src\\features\\home\\page.tsx", "feature"),
    bad('import { x } from "../../app/router";', feature("home"), "app"),
    bad('import { x } from "@/app/router";', feature("home"), "app"),
    bad('import { x } from "../../features/home/x";', shared, "shared"),
    bad('import { x } from "../../app/router";', shared, "shared"),
    bad('import { x } from "@/app/router";', shared, "shared"),
  ],
});
