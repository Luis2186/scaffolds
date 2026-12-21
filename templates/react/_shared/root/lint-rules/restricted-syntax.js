// The core `no-restricted-syntax` of ESLint, which oxlint does not have: it reports every node that matches one of
// the selectors in its options ({ selector, message }), with the selector syntax of ESLint (esquery).
// The selectors of the project live in config.js.

export default {
  meta: {
    type: "suggestion",
    docs: { description: "Disallow the syntax that its options name, with a message each." },
    messages: { restricted: "{{message}}" },
    schema: {
      type: "array",
      items: {
        type: "object",
        properties: { selector: { type: "string" }, message: { type: "string" } },
        required: ["selector", "message"],
        additionalProperties: false,
      },
    },
  },
  create(context) {
    const visitors = {};
    for (const { selector, message } of context.options) {
      const previous = visitors[selector];
      visitors[selector] = (node) => {
        previous?.(node);
        context.report({ node, messageId: "restricted", data: { message } });
      };
    }
    return visitors;
  },
};
