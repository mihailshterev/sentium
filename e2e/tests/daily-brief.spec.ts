import { test, expect } from "../fixtures";

/**
 * The e2e LLM stub has no models, so a brief always comes back without its summary (or with the fixed "nothing needs
 * your attention" line when no module has anything to say). Either way a generated brief carries its "generated"
 * time, which is what these tests wait for.
 */
const GENERATION_WAIT = 45_000;
const GENERATED_AT = /generated \d{2}:\d{2}/i;

/** The browser and the server share a machine; this only absorbs sub-second rounding. */
const CLOCK_SLACK_MS = 2_000;

test.describe("Daily brief", () => {
  test.beforeEach(async ({ dashboardPage }) => {
    await dashboardPage.goto();
    await dashboardPage.expectLoaded();
  });

  test("shows the brief card at the top of Home", { tag: "@smoke" }, async ({ dashboardPage }) => {
    const card = dashboardPage.briefCard;

    await expect(card.getByRole("heading", { name: "Daily brief" })).toBeVisible();
    await expect(card.getByRole("button", { name: /generate now|regenerate/i })).toBeVisible();
  });

  test("writes the brief on request", { tag: "@regression" }, async ({ dashboardPage, page }) => {
    const card = dashboardPage.briefCard;
    const button = card.getByRole("button", { name: /generate now|regenerate/i });
    await expect(button).toBeEnabled({ timeout: GENERATION_WAIT });

    const clickedAt = Date.now() - CLOCK_SLACK_MS;
    const request = page.waitForResponse(
      (response) => response.url().endsWith("/api/aurora/brief/today/regenerate") && response.request().method() === "POST",
    );
    const written = page.waitForResponse(
      async (response) => {
        if (!response.url().endsWith("/api/aurora/brief/today") || response.request().method() !== "GET") {
          return false;
        }
        const brief = (await response.json()) as { state: string; generatedAt: string | null };
        return brief.state === "Ready" && brief.generatedAt !== null && Date.parse(brief.generatedAt) >= clickedAt;
      },
      { timeout: GENERATION_WAIT },
    );
    await button.click();

    // 409 means a scheduled brief was already being written; it finishes the same way.
    expect([202, 409]).toContain((await request).status());
    await written;

    await expect(card.getByRole("button", { name: "Regenerate" })).toBeEnabled();
    await expect(card.getByText(GENERATED_AT)).toBeVisible();
    await expect(card.getByText(/summary unavailable|nothing needs your attention today/i)).toBeVisible();
  });

  test("offers the brief time in Settings", { tag: "@regression" }, async ({ settingsPage, page }) => {
    await settingsPage.goto();
    await settingsPage.expectLoaded();

    await expect(settingsPage.section("Daily brief")).toBeVisible();
    await expect(page.getByRole("switch", { name: "Write a daily brief" })).toBeVisible();
  });
});
