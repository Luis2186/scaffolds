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
      const text = message.text();
      if (message.type() === "error" && !expected404) errors.push(text);
    });

    const response = await page.goto(path);

    const policy = response?.headers()["content-security-policy"];
    const title = page.getByRole("heading", { level: 1, name: heading });
    const code = response?.status();

    expect(code).toBe(status);
    expect(policy).toMatch(/'nonce-/);
    await expect(title).toBeVisible();
    // Every rule axe enables by default, plus target-size: axe ships its WCAG 2.2 rules disabled.
    const { violations } = await new AxeBuilder({ page })
      .options({ rules: { "target-size": { enabled: true } } })
      .analyze();
    expect(violations).toEqual([]);
    // A script blocked by the Content-Security-Policy, or a page that failed to start, shows here.
    expect(errors).toEqual([]);
  });
}

test("search engines find the sitemap", async ({ request }) => {
  const robotsResponse = await request.get("/robots.txt");
  const robots = await robotsResponse.text();
  const sitemap = await request.get("/sitemap.xml");
  const sitemapFound = sitemap.ok();

  expect(robots).toContain("/sitemap.xml");
  expect(sitemapFound).toBe(true);
});

test("the policy allows style attributes and blocks style elements", async ({ page }) => {
  await page.goto("/");

  // next/image and the style prop reach the browser as style attributes in the HTML of the server.
  const styles = await page.evaluate(() => {
    const box = document.createElement("div");
    box.innerHTML = '<p style="position: absolute">Text</p><style>p { opacity: 0.5 }</style>';
    document.body.append(box);
    const { position, opacity } = getComputedStyle(box.querySelector("p") ?? box);
    return { position, opacity };
  });

  expect(styles).toEqual({ position: "absolute", opacity: "1" });
});
