import { getSession } from "@/lib/auth";
import { listAuditLog, type AuditLogParams } from "@/lib/proxy-manager-client";
import type { ProblemDetails } from "@/types";

const MAX_PAGE_SIZE = 100;

/** Query parameters passed through to the API; anything else is dropped. */
const PASSTHROUGH = ["from", "to", "resourceType", "operation", "actor", "search"] as const;

function problemResponse(problem: ProblemDetails): Response {
  return Response.json(problem, {
    status: problem.status,
    headers: { "Content-Type": "application/problem+json" },
  });
}

/** GET /manage/api/audit-log — admin-only; the API enforces the same rule on its side (ADR 0006). */
export async function GET(request: Request): Promise<Response> {
  const session = getSession(request.headers);

  if (!session.isAdmin) {
    return problemResponse({
      type: "https://tools.ietf.org/html/rfc9457",
      title: "Forbidden",
      status: 403,
      detail: "Only administrators can view the audit log",
    });
  }

  const url = new URL(request.url);
  const params: AuditLogParams = {};
  for (const key of PASSTHROUGH) {
    const value = url.searchParams.get(key);
    if (value) params[key] = value;
  }
  const page = parseInt(url.searchParams.get("page") ?? "", 10);
  if (!Number.isNaN(page)) params.page = page;
  const pageSize = parseInt(url.searchParams.get("pageSize") ?? "", 10);
  if (!Number.isNaN(pageSize)) params.pageSize = Math.min(pageSize, MAX_PAGE_SIZE);

  try {
    return Response.json(await listAuditLog(session, params));
  } catch (err) {
    const problem = err as ProblemDetails;
    return problemResponse(
      problem?.status
        ? problem
        : {
            type: "https://tools.ietf.org/html/rfc9457",
            title: "Upstream Error",
            status: 502,
            detail: "Failed to reach ProxyManager API",
          }
    );
  }
}
