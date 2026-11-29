import { test, expect } from "@playwright/test";

/**
 * E2E: Audit Log (ADR 0006)
 *
 * Requires:
 * - Next.js dev server running at http://localhost:3000
 * - ProxyManager API reachable at PROXY_MANAGER_API_URL, accepting DEV_AUTH_TOKEN
 * - DEV_AUTH_SUB=dev-admin, DEV_AUTH_GROUPS=proxy-admins and a DEV_AUTH_TOKEN whose groups claim
 *   holds the API's Authorization:AdminGroup, set in .env.local
 */

test.describe("Audit Log", () => {
  test("a new route shows up, filters by resource type and opens its details", async ({ page }) => {
    const domain = `audit-e2e-${Date.now()}.example.com`;

    await page.goto("/routes/new");
    await page.fill("input#destinationUri", "http://audit-backend:8080");
    await page.fill("input#domainNames", domain);
    await page.click("button:text('Create Route')");
    await expect(page).toHaveURL("/routes");

    await page.goto("/audit-log");
    const row = page.getByRole("row").filter({ hasText: domain });
    await expect(row).toBeVisible();
    await expect(row.getByText("Created")).toBeVisible();

    await page.getByLabel("Resource", { exact: true }).selectOption("Certificate");
    await expect(page).toHaveURL(/resourceType=Certificate/);
    await expect(page.getByRole("row").filter({ hasText: domain })).toHaveCount(0);

    await page.getByLabel("Resource", { exact: true }).selectOption("ProxyHost");
    await expect(row).toBeVisible();

    await row.getByRole("button", { name: "Details" }).click();
    const dialog = page.getByRole("dialog");
    await expect(dialog).toBeVisible();
    await expect(dialog.getByRole("region", { name: "Before" })).toContainText("—");
    await expect(dialog.getByRole("region", { name: "After" })).toContainText(domain);
  });
});
