// A suppression is allowed only with its reason beside it (`eslint-disable` and `oxlint-disable` alike):
//   // oxlint-disable-next-line no-console -- the CLI prints its result
// `eslint-enable` and `oxlint-enable` need no reason.
//
// The option `directive` (default `disable`) is the word after `eslint-` and `oxlint-`. project-suppressions.test.js
// sets another word on a copy of the files in which the directives were renamed, because a real bare `oxlint-disable`
// hides the report of this rule.

const reason = /\s-{2,}\s+\S/;

export default {
  meta: {
    type: "problem",
    docs: { description: "Require a reason after `--` in every eslint-disable and oxlint-disable directive." },
    messages: { reason: "A disable directive needs its reason: add ` -- <why>` after the rules." },
    schema: [{ type: "object", properties: { directive: { type: "string" } }, additionalProperties: false }],
  },
  create(context) {
    const word = context.options[0]?.directive ?? "disable";
    const directive = new RegExp(`^\\s*(?:eslint|oxlint)-${word}(?:-next-line|-line)?(?![\\w-])`);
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
