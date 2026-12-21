// A suppression is allowed only with its reason beside it:
//   // eslint-disable-next-line no-console -- the CLI prints its result
// `eslint-enable` needs no reason.

const directive = /^\s*eslint-disable(?:-next-line|-line)?(?![\w-])/;
const reason = /\s-{2,}\s+\S/;

/** @type {import("eslint").Rule.RuleModule} */
export default {
  meta: {
    type: "problem",
    docs: { description: "Require a reason after `--` in every eslint-disable directive." },
    messages: { reason: "An eslint-disable directive needs its reason: add ` -- <why>` after the rules." },
    schema: [],
  },
  create(context) {
    return {
      Program() {
        for (const comment of context.sourceCode.getAllComments()) {
          if (directive.test(comment.value) && !reason.test(comment.value)) {
            context.report({ loc: comment.loc, messageId: "reason" });
          }
        }
      },
    };
  },
};
