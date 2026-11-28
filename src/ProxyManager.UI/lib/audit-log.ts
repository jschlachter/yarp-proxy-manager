import type { AuditLogEntry } from "@/types";

export const PAGE_SIZES = [25, 50, 100] as const;
export const DEFAULT_PAGE_SIZE = 25;

/** Time range presets; "all" is the default and leaves `range` off the URL. */
export const TIME_RANGES = {
  "24h": { label: "Last 24 hours", ms: 24 * 60 * 60 * 1000 },
  "7d": { label: "Last 7 days", ms: 7 * 24 * 60 * 60 * 1000 },
  "30d": { label: "Last 30 days", ms: 30 * 24 * 60 * 60 * 1000 },
  all: { label: "All time", ms: null },
  custom: { label: "Custom range", ms: null },
} as const;

export type TimeRange = keyof typeof TIME_RANGES;

/** Filter keys the page keeps in the URL (besides `page` and `pageSize`). */
export const FILTER_KEYS = ["range", "from", "to", "resourceType", "operation", "actor", "search"] as const;

/**
 * Turns the page's URL search params into the BFF query string. Presets become an ISO `from`
 * relative to `now`; a custom range's dates (YYYY-MM-DD, local time) cover whole days.
 */
export function toApiQuery(params: URLSearchParams, now: Date = new Date()): string {
  const query = new URLSearchParams();
  const range = (params.get("range") ?? "all") as TimeRange;

  const preset = TIME_RANGES[range]?.ms;
  if (preset) {
    query.set("from", new Date(now.getTime() - preset).toISOString());
  } else if (range === "custom") {
    const from = params.get("from");
    const to = params.get("to");
    if (from) query.set("from", new Date(`${from}T00:00:00`).toISOString());
    if (to) query.set("to", new Date(`${to}T23:59:59.999`).toISOString());
  }

  for (const key of ["resourceType", "operation", "actor", "search", "page", "pageSize"]) {
    const value = params.get(key);
    if (value) query.set(key, value);
  }
  return query.toString();
}

/** "5 minutes ago"-style text for a timestamp. */
export function formatRelativeTime(iso: string, now: Date = new Date()): string {
  const seconds = Math.round((new Date(iso).getTime() - now.getTime()) / 1000);
  const rtf = new Intl.RelativeTimeFormat(undefined, { numeric: "auto" });
  const units: [Intl.RelativeTimeFormatUnit, number][] = [
    ["year", 31536000],
    ["month", 2592000],
    ["week", 604800],
    ["day", 86400],
    ["hour", 3600],
    ["minute", 60],
  ];
  for (const [unit, size] of units) {
    if (Math.abs(seconds) >= size) return rtf.format(Math.round(seconds / size), unit);
  }
  return rtf.format(seconds, "second");
}

/** Detail page for an entry's resource, or null when it no longer exists. */
export function resourceHref(entry: AuditLogEntry): string | null {
  if (entry.operation === "Deleted") return null;
  const id = encodeURIComponent(entry.resourceId);
  return entry.resourceType === "ProxyHost" ? `/routes/${id}` : `/certificates/${id}`;
}

/** Parses stored state JSON into an object; null when absent, `{ value }` when it isn't an object. */
export function parseState(json: string | null): Record<string, unknown> | null {
  if (json === null) return null;
  try {
    const parsed: unknown = JSON.parse(json);
    return parsed !== null && typeof parsed === "object" && !Array.isArray(parsed)
      ? (parsed as Record<string, unknown>)
      : { value: parsed };
  } catch {
    return { value: json };
  }
}

/** Top-level keys whose values differ between the two states. A missing side changes nothing. */
export function changedKeys(
  previous: Record<string, unknown> | null,
  next: Record<string, unknown> | null
): Set<string> {
  if (!previous || !next) return new Set();
  const keys = new Set([...Object.keys(previous), ...Object.keys(next)]);
  return new Set(
    [...keys].filter((key) => JSON.stringify(previous[key]) !== JSON.stringify(next[key]))
  );
}
