import { Page, expect } from "@playwright/test";

/** Every page object extends this. Shared navigation and verification live here, never duplicated. */
export class BasePage {
  constructor(protected page: Page) {}

  async goto(path: string): Promise<void> {
    // Playwright auto-waits before every action; no waitForLoadState here.
    await this.page.goto(path);
  }

  /** Web-first assertion with auto-retry — preferred over waitForSelector. */
  async waitForNotification(): Promise<void> {
    await expect(this.page.locator('[role="status"]')).toBeVisible();
  }

  async verifyNotificationMessage(message: string): Promise<void> {
    await expect(this.page.locator('[role="status"]')).toContainText(message);
  }
}
