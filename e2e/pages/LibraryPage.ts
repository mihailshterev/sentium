import type { Page } from "@playwright/test";
import { expect } from "@playwright/test";

export class LibraryPage {
  constructor(private readonly page: Page) {}

  async goto(): Promise<void> {
    await this.page.goto("/orbis");
  }

  async expectLoaded(): Promise<void> {
    await expect(this.page.getByRole("heading", { level: 1, name: "Library" })).toBeVisible();
  }
}
