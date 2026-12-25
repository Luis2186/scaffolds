// Copied by scripts/test-templates.sh into a new project with the example: its generated client against its published API.
import { expect, test } from "@playwright/test";
import { cancelOrder, createOrder, getOrder, shipOrder } from "../src/shared/api/generated/client";
import { problemOf } from "../src/shared/api/problem";

test("the generated client works with the API", async ({ baseURL }) => {
  // In the browser a relative address has the origin of the page. Node needs it.
  const nodeFetch = globalThis.fetch;
  globalThis.fetch = (input, options) => nodeFetch(new URL(String(input), baseURL), options);

  const { id } = await createOrder({ customerName: "Ada" });
  await shipOrder(id);
  const order = await getOrder(id);
  const refusal: unknown = await cancelOrder(id).catch((error: unknown) => error);

  expect(order).toMatchObject({ id, customerName: "Ada", status: "Shipped" });
  expect(problemOf(refusal)).toMatchObject({ status: 409, code: "Orders.AlreadyShipped" });
});
