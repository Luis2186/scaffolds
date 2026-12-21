import AxeBuilder from "@axe-core/playwright";
import { expect, test } from "@playwright/test";

for (const { path, heading } of [
  { path: "/", heading: "app-template" },
  { path: "/missing", heading: "Page not found" },
]) {
  test(`${path} shows its page and has no accessibility violations`, async ({ page }) => {
    const errors: string[] = [];
    page.on("console", (message) => {
      const text = message.text();
      if (message.type() === "error") errors.push(text);
    });

    await page.goto(path);

    const title = page.getByRole("heading", { level: 1, name: heading });
    await expect(title).toBeVisible();
    const { violations } = await new AxeBuilder({ page }).analyze();
    expect(violations).toEqual([]);
    // A script blocked by the Content-Security-Policy, or a page that failed to start, shows here.
    expect(errors).toEqual([]);
  });
}
