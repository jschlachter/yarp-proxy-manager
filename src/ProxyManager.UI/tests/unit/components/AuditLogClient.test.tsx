import { act, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import AuditLogClient from "@/app/(dashboard)/audit-log/AuditLogClient";
import type { PaginatedAuditLog } from "@/lib/proxy-manager-client";
import type { AuditLogEntry } from "@/types";

const replace = jest.fn();
let search = "";

jest.mock("next/navigation", () => ({
  useRouter: () => ({ replace }),
  usePathname: () => "/audit-log",
  useSearchParams: () => new URLSearchParams(search),
}));

function entry(overrides: Partial<AuditLogEntry> = {}): AuditLogEntry {
  return {
    id: crypto.randomUUID(),
    occurredAt: new Date().toISOString(),
    actorId: "sub-1",
    actorName: "alice",
    operation: "Updated",
    resourceType: "ProxyHost",
    resourceId: "host-1",
    resourceName: "shop.example.com",
    previousState: "{}",
    newState: "{}",
    ...overrides,
  };
}

function respondWith(page: Partial<PaginatedAuditLog>) {
  (global.fetch as jest.Mock).mockResolvedValue({
    ok: true,
    status: 200,
    json: () => Promise.resolve({ items: [], page: 1, pageSize: 25, totalCount: 0, ...page }),
  });
}

beforeEach(() => {
  search = "";
  global.fetch = jest.fn();
});

afterEach(() => {
  jest.useRealTimers();
  jest.resetAllMocks();
});

describe("AuditLogClient", () => {
  it("renders entries with actor name, operation and a link to the resource", async () => {
    respondWith({ items: [entry()], totalCount: 1 });

    render(<AuditLogClient />);

    expect(await screen.findByText("alice")).toBeInTheDocument();
    expect(within(screen.getByRole("table")).getByText("Updated")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "shop.example.com" })).toHaveAttribute("href", "/routes/host-1");
    expect(screen.getByText("Showing 1–1 of 1")).toBeInTheDocument();
  });

  it("falls back to IDs and does not link a deleted resource", async () => {
    respondWith({
      items: [entry({ operation: "Deleted", actorName: null, resourceName: null, resourceId: "gone-1" })],
      totalCount: 1,
    });

    render(<AuditLogClient />);

    expect(await screen.findByText("sub-1")).toBeInTheDocument();
    expect(screen.getByText("gone-1")).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "gone-1" })).not.toBeInTheDocument();
  });

  it("passes URL filters to the BFF", async () => {
    search = "resourceType=Certificate&operation=Deleted&page=2&pageSize=50";
    respondWith({});

    render(<AuditLogClient />);

    await waitFor(() => expect(global.fetch).toHaveBeenCalled());
    const url = (global.fetch as jest.Mock).mock.calls[0][0] as string;
    expect(url).toContain("/manage/api/audit-log?");
    expect(url).toContain("resourceType=Certificate");
    expect(url).toContain("operation=Deleted");
    expect(url).toContain("page=2");
    expect(url).toContain("pageSize=50");
  });

  it("writes a changed filter to the URL and resets the page", async () => {
    search = "page=3&actor=bob";
    respondWith({ items: [entry()], totalCount: 100 });
    render(<AuditLogClient />);
    await screen.findByText("alice");

    fireEvent.change(screen.getByLabelText("Resource"), { target: { value: "Certificate" } });

    expect(replace).toHaveBeenCalledWith("/audit-log?actor=bob&resourceType=Certificate", { scroll: false });
  });

  it("debounces the text filters", async () => {
    jest.useFakeTimers();
    respondWith({});
    render(<AuditLogClient />);

    fireEvent.change(screen.getByLabelText("Actor"), { target: { value: "ali" } });
    expect(replace).not.toHaveBeenCalled();
    act(() => jest.advanceTimersByTime(300));

    expect(replace).toHaveBeenCalledWith("/audit-log?actor=ali", { scroll: false });
  });

  it("keeps a select change made while a text filter is still debouncing", async () => {
    jest.useFakeTimers();
    respondWith({});
    // Like Next, re-render with the new search params after router.replace.
    replace.mockImplementation((url: string) => {
      search = url.split("?")[1] ?? "";
    });
    const { rerender } = render(<AuditLogClient />);

    fireEvent.change(screen.getByLabelText("Actor"), { target: { value: "ali" } });
    fireEvent.change(screen.getByLabelText("Action"), { target: { value: "Deleted" } });
    rerender(<AuditLogClient />);
    act(() => jest.advanceTimersByTime(300));

    expect(replace).toHaveBeenLastCalledWith("/audit-log?operation=Deleted&actor=ali", { scroll: false });
  });

  it("disables Previous on the first page and Next on the last", async () => {
    respondWith({ items: [entry()], totalCount: 1 });

    render(<AuditLogClient />);
    await screen.findByText("alice");

    expect(screen.getByRole("button", { name: /previous/i })).toBeDisabled();
    expect(screen.getByRole("button", { name: /next/i })).toBeDisabled();
  });

  it("moves to the next page without dropping filters", async () => {
    search = "operation=Created";
    respondWith({ items: [entry()], totalCount: 30 });
    render(<AuditLogClient />);
    await screen.findByText("alice");

    expect(screen.getByRole("button", { name: /previous/i })).toBeDisabled();
    fireEvent.click(screen.getByRole("button", { name: /next/i }));

    expect(replace).toHaveBeenCalledWith("/audit-log?operation=Created&page=2", { scroll: false });
  });

  it("shows the empty state when nothing matches", async () => {
    respondWith({});

    render(<AuditLogClient />);

    expect(await screen.findByText(/no audit entries found/i)).toBeInTheDocument();
  });

  it("shows the problem detail when the request fails", async () => {
    (global.fetch as jest.Mock).mockResolvedValue({
      ok: false,
      status: 403,
      json: () => Promise.resolve({ detail: "Only administrators can view the audit log" }),
    });

    render(<AuditLogClient />);

    expect(await screen.findByRole("alert")).toHaveTextContent("Only administrators can view the audit log");
  });

  it("opens the details dialog for an entry", async () => {
    respondWith({ items: [entry({ previousState: '{"isEnabled":true}', newState: '{"isEnabled":false}' })], totalCount: 1 });
    render(<AuditLogClient />);
    await screen.findByText("alice");

    fireEvent.click(screen.getByRole("button", { name: "Details" }));

    expect(await screen.findByRole("dialog")).toBeInTheDocument();
    expect(screen.getByRole("region", { name: "Before" })).toHaveTextContent('"isEnabled": true');
  });
});
