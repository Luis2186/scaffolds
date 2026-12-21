// A call cannot be an argument of another call: give its result a name first.
//
//   average(add(2, 2))                 -> const sum = add(2, 2); average(sum)
//   log(getElapsed(start).ms)          -> const elapsed = getElapsed(start); log(elapsed.ms)
//   process(await fetchOrder())        -> const order = await fetchOrder(); process(order)
//   expect(screen.getByRole("h1"))     -> const heading = screen.getByRole("h1"); expect(heading)
//
// Not reported: a method chain (`a.b().c()`), a call inside a function argument (`items.map((i) => i.id())`),
// a call inside an object or array literal (`z.object({ name: z.string() })`), a call inside an operator, a
// template literal or JSX (`f(a + g())`, `f(`${g()}`)`, `render(<Page title={g()} />)`), and `new X(...)` as an
// argument (`get(new URL(path))`). The arguments of `new X(...)` are checked like those of a call.

// Wrappers that keep the call as the value of the argument: `await g()`, `g().x`, `g()!`, `g() as T`, `g()?.x`.
function unwrap(node) {
  let current = node;
  for (;;) {
    switch (current.type) {
      case "AwaitExpression":
        current = current.argument;
        break;
      case "SpreadElement":
        current = current.argument;
        break;
      case "MemberExpression":
        current = current.object;
        break;
      case "ChainExpression":
      case "TSNonNullExpression":
      case "TSAsExpression":
      case "TSSatisfiesExpression":
      case "TSTypeAssertion":
        current = current.expression;
        break;
      default:
        return current;
    }
  }
}

/** @type {import("eslint").Rule.RuleModule} */
export default {
  meta: {
    type: "suggestion",
    docs: { description: "Disallow a call as an argument of another call." },
    messages: {
      nested: "Do not pass a call as an argument. Assign its result to a named constant first.",
    },
    schema: [],
  },
  create(context) {
    function check(node) {
      for (const argument of node.arguments) {
        const value = unwrap(argument);
        if (value.type === "CallExpression") context.report({ node: value, messageId: "nested" });
      }
    }
    return { CallExpression: check, NewExpression: check };
  },
};
