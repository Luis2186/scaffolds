import AxeBuilder from "@axe-core/playwright";
import { expect, test } from "@playwright/test";

for (const { path, status, heading } of [
  { path: "/", status: 200, heading: "app-template" },
  { path: "/missing", status: 404, heading: "Page not found" },
]) {
  test(`${path} shows its page, protected and accessible`, async ({ page }) => {
    const errors: string[] = [];
    page.on("console", (message) => {
      // The browser reports the expected 404 of the page itself as an error too.
      const expected404 = status === 404 && message.location().url === page.url() && message.text().includes("404");
      if (message.type() === "error" && !expected404) errors.push(message.text());
    });

    const response = await page.goto(path);

    expect(response?.status()).toBe(status);
    expect(response?.headers()["content-security-policy"]).toMatch(/'nonce-/);
    await expect(page.getByRole("heading", { level: 1, name: heading })).toBeVisible();
    const { violations } = await new AxeBuilder({ page }).analyze();
    expect(violations).toEqual([]);
    // A script blocked by the Content-Security-Policy, or a page that failed to start, shows here.
    expect(errors).toEqual([]);
  });
}

test("search engines find the sitemap", async ({ request }) => {
  const robots = await (await request.get("/robots.txt")).text();

  expect(robots).toContain("/sitemap.xml");
  expect((await request.get("/sitemap.xml")).ok()).toBe(true);
});
