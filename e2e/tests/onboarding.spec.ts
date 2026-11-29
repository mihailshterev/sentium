import type { Page, Route } from "@playwright/test";
import { test, expect } from "../fixtures";

/**
 * The welcome flow's navigation and draft handling. The seeded user has no flow of its own (and the other specs share
 * it), so the onboarding endpoints are answered here from a small in-memory Member flow; every step is skipped, so
 * nothing real is written.
 */

type Status = "Pending" | "Current" | "Completed" | "Skipped";

const MEMBER_STEPS = ["profile", "personal", "devices", "tour"] as const;

function memberFlow() {
  const statuses = new Map<string, Status>(MEMBER_STEPS.map((id) => [id, "Pending"]));
  let version = 1;

  const state = () => {
    const current = MEMBER_STEPS.find((id) => statuses.get(id) === "Pending" || statuses.get(id) === "Current") ?? null;
    return {
      flow: "Member",
      steps: MEMBER_STEPS.map((id) => ({
        id,
        status: id === current ? "Current" : statuses.get(id),
        isRequired: false,
      })),
      currentStep: current,
      isComplete: current === null,
      version,
    };
  };

  const handle = async (route: Route) => {
    const request = route.request();
    const step = /\/onboarding\/steps\/([^/?]+)/.exec(request.url())?.[1];
    if (request.method() === "POST" && step) {
      const { outcome } = request.postDataJSON() as { outcome: "Completed" | "Skipped" };
      statuses.set(step, outcome);
      version++;
    }
    await route.fulfill({ json: state() });
  };

  return { handle };
}

async function useMemberFlow(page: Page) {
  const flow = memberFlow();
  await page.route(/\/api\/identity\/onboarding(\/.*)?$/, flow.handle);
}

test.describe("Onboarding", () => {
  test("walks a new member through the welcome flow", { tag: "@regression" }, async ({ page }) => {
    await useMemberFlow(page);

    await page.goto("/");
    await expect(page).toHaveURL(/\/onboarding\/profile$/);
    await expect(page.getByRole("heading", { name: "Tell Sentium who you are" })).toBeVisible();

    // An unsaved draft survives a reload.
    const firstName = page.getByLabel("First name");
    await expect(firstName).not.toHaveValue("");
    await firstName.fill("Draft name");
    await expect
      .poll(() => page.evaluate(() => sessionStorage.getItem("sentium.onboarding.draft.profile")))
      .toContain("Draft name");
    await page.reload();
    await expect(page.getByLabel("First name")).toHaveValue("Draft name");

    await page.getByRole("button", { name: "Skip for now" }).click();
    await expect(page).toHaveURL(/\/onboarding\/personal$/);

    // A step further ahead than the current one is not reachable from the URL.
    await page.goto("/onboarding/tour");
    await expect(page).toHaveURL(/\/onboarding\/personal$/);

    await page.getByRole("button", { name: "Skip for now" }).click();
    await expect(page.getByRole("heading", { name: "Bring your devices along" })).toBeVisible();

    await page.getByRole("button", { name: "Back" }).click();
    await expect(page).toHaveURL(/\/onboarding\/personal$/);
    // The in-app Back is a navigation of its own, so the browser's back button returns to where the user was.
    await page.goBack();
    await expect(page).toHaveURL(/\/onboarding\/devices$/);

    await page.getByRole("button", { name: "Skip for now" }).click();
    await expect(page.getByRole("heading", { name: "You're all set" })).toBeVisible();

    await page.getByRole("button", { name: "Go to Home" }).click();
    await expect(page.getByRole("heading", { name: "Home", exact: true })).toBeVisible();
  });
});
