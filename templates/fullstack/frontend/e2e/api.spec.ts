import { expect, test } from "@playwright/test";

test("the page reaches the API on its own origin", async ({ page }) => {
  await page.goto("/");

  const answer = await page.evaluate(async () => {
    const response = await fetch("/api/v1/missing");
    return { status: response.status, type: response.headers.get("content-type") };
  });

  expect(answer).toEqual({ status: 404, type: "application/problem+json" });
});

test("the API and its database are ready", async ({ request }) => {
  const response = await request.get("/health/ready");
  const status = await response.text();

  expect(status).toBe("Healthy");
});
