// Colors and sizes come from the theme (`@theme` in src/styles.css), not from values written in a class:
//   bg-[#fff]  text-[13px]  p-[3px]  w-[calc(100%-2rem)]  hover:bg-[rgb(0,0,0)]
// Allowed: a variable (`bg-[var(--brand)]`), a unitless value (`z-[10]`, `grid-cols-[1fr_2fr]`), an arbitrary
// variant (`[&>svg]:size-4`, `data-[state=open]:p-4`) and an arbitrary property (`[mask-type:luminance]`).
//
// It looks at every string and template text, because classes also travel through `cn()` and variables.

// `variant:variant:!-utility-[value]/opacity`: the variants end at the last colon outside brackets.
const utility = /^!?-?([a-z][a-z0-9]*(?:-[a-z0-9]+)*)-\[([^\]]+)\](?:\/[\w.[\]%-]+)?!?$/;
const color = /^#[0-9a-f]{3,8}$|(?:^|[^\w-])(?:rgb|rgba|hsl|hsla|hwb|lab|lch|oklab|oklch|color)\(/i;
const length = /\d(?:px|rem|em|ex|ch|%|vh|vw|svh|svw|lvh|lvw|dvh|dvw|vmin|vmax|cqw|cqh|pt|pc|cm|mm|in)(?![a-z])/i;

function withoutVariants(token) {
  let depth = 0;
  let cut = 0;
  for (let index = 0; index < token.length; index++) {
    const char = token[index];
    if (char === "[") depth++;
    else if (char === "]") depth--;
    else if (char === ":" && depth === 0) cut = index + 1;
  }
  return token.slice(cut);
}

function isArbitrary(token) {
  const match = utility.exec(withoutVariants(token));
  if (!match) return false;
  const value = match[2];
  return color.test(value) || length.test(value);
}

/** @type {import("eslint").Rule.RuleModule} */
export default {
  meta: {
    type: "suggestion",
    docs: { description: "Disallow arbitrary Tailwind values for colors and sizes." },
    messages: {
      arbitrary: "Use a class from the theme, or add the value to @theme in src/styles.css. Do not write it in the class.",
    },
    schema: [],
  },
  create(context) {
    function check(node, text) {
      for (const token of text.split(/\s+/)) {
        if (isArbitrary(token)) context.report({ node, messageId: "arbitrary" });
      }
    }
    return {
      Literal(node) {
        if (typeof node.value === "string") check(node, node.value);
      },
      TemplateElement(node) {
        check(node, node.value.cooked ?? "");
      },
    };
  },
};
