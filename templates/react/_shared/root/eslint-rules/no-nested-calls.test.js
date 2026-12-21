import { createTester } from "./tester.js";
import rule from "./no-nested-calls.js";

const invalid = (code, count = 1) => ({ code, errors: Array.from({ length: count }, () => ({ messageId: "nested" })) });

createTester().run("no-nested-calls", rule, {
  valid: [
    // Named results.
    "const sum = add(2, 2); const mean = average(sum);",
    // A method chain: the receiver is not an argument.
    "builder.services.addOne().addTwo();",
    "a.b().c();",
    // A call inside a function argument.
    "orders.map((order) => order.toResponse());",
    "orders.map(function (order) { return order.toResponse(); });",
    // A call inside an object or an array literal.
    "const schema = z.object({ name: z.string().min(1) });",
    "use([first(), second()]);",
    // `new` as an argument is allowed.
    "get(new URL(path), signal);",
    "const y = new Foo(1, 2);",
    // Not an argument: operators, templates, JSX.
    "f(a + 1);",
    "const text = `${format(value)}`;",
    "render(<Page title={title()} />);",
    "const el = <div>{items.map((item) => <li key={item.id}>{item.name}</li>)}</div>;",
    // Arguments that are not calls.
    "f(a.b.c, d[0], await e, !g);",
    "f(typeof x, x as string);",
  ],
  invalid: [
    invalid("average(add(2, 2));"),
    invalid("log(getElapsed(start).ms);"),
    invalid("log(getElapsed(start)[0]);"),
    invalid("process(await fetchOrder());"),
    invalid('expect(screen.getByRole("heading")).toBeVisible();'),
    invalid("f(a.b().c());"),
    invalid("f(g()!);"),
    invalid("f(g() as string);"),
    invalid("f(...g());"),
    invalid("f(g?.());"),
    invalid("f(a?.g());"),
    invalid("f(g(), h());", 2),
    invalid("f(g(h()));", 2),
    // The constructor takes arguments like a call.
    invalid("new Foo(bar());"),
    invalid("const x = new Foo(await bar());"),
  ],
});
