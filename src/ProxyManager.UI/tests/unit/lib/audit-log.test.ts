import { changedKeys, formatRelativeTime, parseState, resourceHref, toApiQuery } from "@/lib/audit-log";
import type { AuditLogEntry } from "@/types";

describe("toApiQuery", () => {
  const now = new Date("2026-11-28T12:00:00Z");

  it("turns a preset into an ISO from relative to now", () => {
    expect(toApiQuery(new URLSearchParams("range=24h"), now)).toBe(
      "from=2026-11-27T12%3A00%3A00.000Z"
    );
  });

  it("covers whole local days for a custom range", () => {
    const query = new URLSearchParams(toApiQuery(new URLSearchParams("range=custom&from=2026-11-01&to=2026-11-02"), now));
    expect(query.get("from")).toBe(new Date("2026-11-01T00:00:00").toISOString());
    expect(query.get("to")).toBe(new Date("2026-11-02T23:59:59.999").toISOString());
  });

  it("ignores from/to without the custom range, and passes the other filters", () => {
    expect(
      toApiQuery(new URLSearchParams("from=2026-11-01&actor=alice&page=2&pageSize=50&junk=1"), now)
    ).toBe("actor=alice&page=2&pageSize=50");
  });
});

describe("formatRelativeTime", () => {
  it("uses the largest whole unit", () => {
    const now = new Date("2026-11-28T12:00:00Z");
    expect(formatRelativeTime("2026-11-28T11:55:00Z", now)).toMatch(/5 minutes ago/);
    expect(formatRelativeTime("2026-11-26T12:00:00Z", now)).toMatch(/2 days ago/);
  });
});

describe("resourceHref", () => {
  const base = { resourceId: "abc" } as AuditLogEntry;

  it("links hosts to routes and certificates to certificates", () => {
    expect(resourceHref({ ...base, operation: "Updated", resourceType: "ProxyHost" })).toBe("/routes/abc");
    expect(resourceHref({ ...base, operation: "Created", resourceType: "Certificate" })).toBe("/certificates/abc");
  });

  it("does not link deleted resources", () => {
    expect(resourceHref({ ...base, operation: "Deleted", resourceType: "ProxyHost" })).toBeNull();
  });
});

describe("parseState / changedKeys", () => {
  it("parses objects and wraps anything else", () => {
    expect(parseState(null)).toBeNull();
    expect(parseState('{"a":1}')).toEqual({ a: 1 });
    expect(parseState("not json")).toEqual({ value: "not json" });
  });

  it("finds added, removed and changed keys, comparing nested values", () => {
    expect(changedKeys({ a: 1, b: [1], c: 3 }, { a: 1, b: [2], d: 4 })).toEqual(new Set(["b", "c", "d"]));
    expect(changedKeys(null, { a: 1 })).toEqual(new Set());
  });
});
