import { test, expect } from "../fixtures";

// The e2e stack runs without kiwix-serve, so Orbis is not configured: the page explains how to switch it on and the
// API reports it as off rather than failing.
test.describe("Library", () => {
  test("explains how to set up the offline library", { tag: "@smoke" }, async ({ libraryPage, page }) => {
    await libraryPage.goto();
    await libraryPage.expectLoaded();

    await expect(page.getByText("The offline library is not set up")).toBeVisible();
    await expect(page.getByText(/docker-compose\.orbis\.yml/)).toBeVisible();
  });

  test("keeps the library out of the sidebar while it is not set up", async ({ dashboardPage, page }) => {
    await dashboardPage.goto();
    const navigation = page.getByRole("navigation", { name: "Main navigation" });

    await expect(navigation.getByRole("link", { name: "Vault" })).toBeVisible();
    await expect(navigation.getByRole("link", { name: "Library" })).toHaveCount(0);
    await expect(navigation.getByRole("link", { name: "Map", exact: true })).toHaveCount(0);
  });
});
