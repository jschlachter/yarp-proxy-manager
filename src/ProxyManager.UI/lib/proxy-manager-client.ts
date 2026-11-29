import type {
  AuditLogEntry,
  Certificate,
  FileAsset,
  HealthCheck,
  MaintainerAssignment,
  ProblemDetails,
  ProxyHost,
  TlsMode,
  UserSession,
} from "@/types";

function getBaseUrl(): string {
  const url = process.env.PROXY_MANAGER_API_URL;
  if (!url) {
    throw new Error("PROXY_MANAGER_API_URL environment variable is not set");
  }
  return url.replace(/\/$/, "");
}

function getFilesBaseUrl(): string {
  const url = process.env.PROXY_MANAGER_FILES_URL;
  if (!url) {
    throw new Error("PROXY_MANAGER_FILES_URL environment variable is not set");
  }
  return url.replace(/\/$/, "");
}

async function toProblem(response: Response): Promise<ProblemDetails> {
  const contentType = response.headers.get("Content-Type") ?? "";
  if (contentType.includes("problem+json") || contentType.includes("application/json")) {
    return (await response.json()) as ProblemDetails;
  }
  return {
    type: "https://tools.ietf.org/html/rfc9457",
    title: "Upstream Error",
    status: response.status,
    detail: await response.text(),
  };
}

async function apiFetch<T>(
  session: UserSession,
  path: string,
  init?: RequestInit
): Promise<T> {
  const url = `${getBaseUrl()}${path}`;

  const response = await fetch(url, {
    ...init,
    headers: {
      "Content-Type": "application/json",
      Authorization: `Bearer ${session.accessToken}`,
      ...(init?.headers as Record<string, string> | undefined),
    },
  });

  if (!response.ok) {
    throw await toProblem(response);
  }

  if (response.status === 204) {
    return undefined as T;
  }

  return response.json() as Promise<T>;
}

/**
 * Multipart uploads must NOT set Content-Type manually — the boundary lives in that
 * header and only `fetch` (from the `FormData` body) can generate it correctly.
 */
export async function uploadFileAsset(
  session: UserSession,
  file: File,
  assetType: string
): Promise<FileAsset> {
  const form = new FormData();
  form.append("file", file, file.name);

  const url = `${getFilesBaseUrl()}/files?assetType=${encodeURIComponent(assetType)}`;
  const response = await fetch(url, {
    method: "POST",
    headers: {
      Authorization: `Bearer ${session.accessToken}`,
      // Required by YARP's filesRoute CSRF match — see proxysettings.json.
      "X-Requested-With": "proxymanager-ui",
    },
    body: form,
  });

  if (!response.ok) {
    throw await toProblem(response);
  }

  return response.json() as Promise<FileAsset>;
}

export interface PaginatedRoutes {
  items: ProxyHost[];
  page: number;
  pageSize: number;
  totalCount: number;
}

export interface CreateRouteRequest {
  domainNames?: string[];
  destinationUri?: string;
  tlsMode?: TlsMode;
  healthCheck?: HealthCheck | null;
}

export interface UpdateRouteRequest {
  domainNames?: string[];
  destinationUri?: string;
  isEnabled?: boolean;
  tlsMode?: TlsMode;
  healthCheck?: HealthCheck | null;
}

export function listRoutes(
  session: UserSession,
  page = 1,
  pageSize = 50
): Promise<PaginatedRoutes> {
  return apiFetch<PaginatedRoutes>(
    session,
    `/api/proxyHosts?page=${page}&pageSize=${pageSize}`
  );
}

export function getRoute(session: UserSession, id: string): Promise<ProxyHost> {
  return apiFetch<ProxyHost>(session, `/api/proxyHosts/${encodeURIComponent(id)}`);
}

export function createRoute(
  session: UserSession,
  body: CreateRouteRequest
): Promise<ProxyHost> {
  return apiFetch<ProxyHost>(session, `/api/proxyHosts`, {
    method: "POST",
    body: JSON.stringify(body),
  });
}

export function updateRoute(
  session: UserSession,
  id: string,
  body: UpdateRouteRequest
): Promise<ProxyHost> {
  return apiFetch<ProxyHost>(session, `/api/proxyHosts/${encodeURIComponent(id)}`, {
    method: "PUT",
    body: JSON.stringify(body),
  });
}

export function deleteRoute(session: UserSession, id: string): Promise<void> {
  return apiFetch<void>(session, `/api/proxyHosts/${encodeURIComponent(id)}`, {
    method: "DELETE",
  });
}

export function listMaintainers(
  session: UserSession,
  routeId: string
): Promise<MaintainerAssignment[]> {
  return apiFetch<MaintainerAssignment[]>(
    session,
    `/api/proxyHosts/${encodeURIComponent(routeId)}/maintainers`
  );
}

export function assignMaintainer(
  session: UserSession,
  routeId: string,
  userId: string
): Promise<MaintainerAssignment> {
  return apiFetch<MaintainerAssignment>(
    session,
    `/api/proxyHosts/${encodeURIComponent(routeId)}/maintainers`,
    { method: "POST", body: JSON.stringify({ userId }) }
  );
}

export function removeMaintainer(
  session: UserSession,
  routeId: string,
  userId: string
): Promise<void> {
  return apiFetch<void>(
    session,
    `/api/proxyHosts/${encodeURIComponent(routeId)}/maintainers/${encodeURIComponent(userId)}`,
    { method: "DELETE" }
  );
}

export interface PaginatedCertificates {
  items: Certificate[];
  page: number;
  pageSize: number;
  totalCount: number;
}

export interface CreateCertificateRequest {
  name: string;
  format: string;
  certificateAssetId: string;
  keyAssetId?: string;
  passPhrase?: string;
}

export interface UpdateCertificateRequest {
  name?: string;
  passPhrase?: string;
}

export function listCertificates(
  session: UserSession,
  page = 1,
  pageSize = 50
): Promise<PaginatedCertificates> {
  return apiFetch<PaginatedCertificates>(
    session,
    `/api/certificates?page=${page}&pageSize=${pageSize}`
  );
}

export function getCertificate(session: UserSession, id: string): Promise<Certificate> {
  return apiFetch<Certificate>(session, `/api/certificates/${encodeURIComponent(id)}`);
}

export function createCertificate(
  session: UserSession,
  body: CreateCertificateRequest
): Promise<Certificate> {
  return apiFetch<Certificate>(session, `/api/certificates`, {
    method: "POST",
    body: JSON.stringify(body),
  });
}

export function updateCertificate(
  session: UserSession,
  id: string,
  body: UpdateCertificateRequest
): Promise<Certificate> {
  return apiFetch<Certificate>(session, `/api/certificates/${encodeURIComponent(id)}`, {
    method: "PUT",
    body: JSON.stringify(body),
  });
}

export function deleteCertificate(session: UserSession, id: string): Promise<void> {
  return apiFetch<void>(session, `/api/certificates/${encodeURIComponent(id)}`, {
    method: "DELETE",
  });
}

export interface PaginatedAuditLog {
  items: AuditLogEntry[];
  page: number;
  pageSize: number;
  totalCount: number;
}

/** Filters accepted by GET /api/audit-log; unset (or empty) ones are left off the query string. */
export interface AuditLogParams {
  from?: string;
  to?: string;
  resourceType?: string;
  operation?: string;
  actor?: string;
  search?: string;
  page?: number;
  pageSize?: number;
}

export function listAuditLog(
  session: UserSession,
  params: AuditLogParams
): Promise<PaginatedAuditLog> {
  const query = new URLSearchParams();
  for (const [key, value] of Object.entries(params)) {
    if (value !== undefined && value !== "") query.set(key, String(value));
  }
  const qs = query.toString();
  return apiFetch<PaginatedAuditLog>(session, `/api/audit-log${qs ? `?${qs}` : ""}`);
}
