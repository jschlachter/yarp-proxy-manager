/**
 * @jest-environment node
 */

jest.mock("@/lib/auth");
jest.mock("@/lib/proxy-manager-client");

import { getSession } from "@/lib/auth";
import { listAuditLog } from "@/lib/proxy-manager-client";
import { GET } from "@/app/api/audit-log/route";
import type { UserSession } from "@/types";

const adminSession: UserSession = {
  userId: "admin-1",
  name: "Admin",
  groups: ["proxy-admins"],
  isAdmin: true,
  accessToken: "admin-token",
};

const regularSession: UserSession = { ...adminSession, userId: "user-1", groups: [], isAdmin: false };

const emptyPage = { items: [], page: 1, pageSize: 25, totalCount: 0 };

function get(query: string): Promise<Response> {
  return GET(new Request(`http://localhost/api/audit-log${query}`));
}

afterEach(() => jest.resetAllMocks());

describe("GET /api/audit-log", () => {
  it("passes known parameters through and drops unknown ones", async () => {
    (getSession as jest.Mock).mockReturnValue(adminSession);
    (listAuditLog as jest.Mock).mockResolvedValue(emptyPage);

    const response = await get(
      "?from=2026-01-01T00:00:00Z&to=2026-02-01T00:00:00Z&resourceType=Certificate&operation=Deleted" +
        "&actor=alice&search=shop&page=3&pageSize=50&evil=1&actor_id=x"
    );

    expect(response.status).toBe(200);
    expect(listAuditLog).toHaveBeenCalledWith(adminSession, {
      from: "2026-01-01T00:00:00Z",
      to: "2026-02-01T00:00:00Z",
      resourceType: "Certificate",
      operation: "Deleted",
      actor: "alice",
      search: "shop",
      page: 3,
      pageSize: 50,
    });
  });

  it("clamps pageSize to 100", async () => {
    (getSession as jest.Mock).mockReturnValue(adminSession);
    (listAuditLog as jest.Mock).mockResolvedValue(emptyPage);

    await get("?pageSize=500");

    expect(listAuditLog).toHaveBeenCalledWith(adminSession, { pageSize: 100 });
  });

  it("returns 403 Problem Details for a non-admin without calling the API", async () => {
    (getSession as jest.Mock).mockReturnValue(regularSession);

    const response = await get("");

    expect(response.status).toBe(403);
    expect(response.headers.get("Content-Type")).toContain("application/problem+json");
    expect(listAuditLog).not.toHaveBeenCalled();
  });

  it("forwards an upstream problem response", async () => {
    (getSession as jest.Mock).mockReturnValue(adminSession);
    (listAuditLog as jest.Mock).mockRejectedValue({
      type: "about:blank",
      title: "Validation error",
      status: 400,
      detail: "'from' must not be later than 'to'.",
    });

    const response = await get("?from=2026-02-01&to=2026-01-01");

    expect(response.status).toBe(400);
    expect((await response.json()).detail).toBe("'from' must not be later than 'to'.");
  });

  it("maps a network failure to 502", async () => {
    (getSession as jest.Mock).mockReturnValue(adminSession);
    (listAuditLog as jest.Mock).mockRejectedValue(new TypeError("fetch failed"));

    const response = await get("");

    expect(response.status).toBe(502);
  });
});
