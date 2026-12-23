// The structure of src/:
//   - a feature (src/features/<a>) never imports another feature (src/features/<b>) or the application shell (src/app);
//   - shared code (src/shared) never imports a feature or the application shell (src/app).
//
// Relative imports are resolved from the file. The alias `@/` or `~/` stands for `src/`. Packages are ignored.
import { posix } from "node:path";

const alias = /^[@~]\//;

// Where a path sits in src/: { area: "features", feature: "home" }, { area: "shared" }, { area: "app" }, or undefined.
function locate(path) {
  const match = /(?:^|\/)src\/(features|shared|app)(?:\/([^/]+))?/.exec(path);
  if (!match) return undefined;
  const [, area, name] = match;
  return area === "features" ? { area, feature: name } : { area };
}

function target(importer, source) {
  if (alias.test(source)) return locate(`src/${source.replace(alias, "")}`);
  if (source.startsWith(".")) return locate(posix.join(posix.dirname(importer), source));
  return undefined;
}

export default {
  meta: {
    type: "problem",
    docs: { description: "Keep features independent of each other and of src/app, and src/shared free of both." },
    messages: {
      feature: "A feature cannot import another feature. Move the shared code to src/shared.",
      app: "A feature cannot import src/app. The shell composes features, not the other way around.",
      shared: "src/shared cannot import a feature or src/app.",
    },
    schema: [],
  },
  create(context) {
    const importer = context.filename.replaceAll("\\", "/");
    const from = locate(importer);
    if (from?.area !== "features" && from?.area !== "shared") return {};

    function check(node, source) {
      if (typeof source !== "string") return;
      const to = target(importer, source);
      if (!to) return;
      if (from.area === "features" && to.area === "features" && to.feature !== from.feature) {
        context.report({ node, messageId: "feature" });
      }
      if (from.area === "features" && to.area === "app") {
        context.report({ node, messageId: "app" });
      }
      if (from.area === "shared" && (to.area === "features" || to.area === "app")) {
        context.report({ node, messageId: "shared" });
      }
    }

    return {
      ImportDeclaration: (node) => check(node, node.source.value),
      ExportAllDeclaration: (node) => check(node, node.source.value),
      ExportNamedDeclaration: (node) => node.source && check(node, node.source.value),
      ImportExpression: (node) => node.source.type === "Literal" && check(node, node.source.value),
    };
  },
};
