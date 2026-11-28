import { render, screen, within } from "@testing-library/react";
import AuditLogDetailDialog from "@/components/audit-log/AuditLogDetailDialog";
import type { AuditLogEntry } from "@/types";

function entry(overrides: Partial<AuditLogEntry>): AuditLogEntry {
  return {
    id: "e1",
    occurredAt: "2026-11-28T12:00:00Z",
    actorId: "sub-1",
    actorName: "alice",
    operation: "Updated",
    resourceType: "ProxyHost",
    resourceId: "host-1",
    resourceName: "shop.example.com",
    previousState: null,
    newState: null,
    ...overrides,
  };
}

function changedLines(pane: string): string[] {
  const region = screen.getByRole("region", { name: pane });
  return Array.from(region.querySelectorAll("[data-changed]")).map((el) => el.textContent ?? "");
}

describe("AuditLogDetailDialog", () => {
  it("highlights only the top-level keys that differ, on both sides", () => {
    render(
      <AuditLogDetailDialog
        entry={entry({
          previousState: JSON.stringify({ id: "host-1", destination: "http://a:80", isEnabled: true }),
          newState: JSON.stringify({ id: "host-1", destination: "http://b:80", isEnabled: true }),
        })}
        onOpenChange={() => {}}
      />
    );

    expect(changedLines("Before")).toEqual(['  "destination": "http://a:80",']);
    expect(changedLines("After")).toEqual(['  "destination": "http://b:80",']);
    expect(screen.getByText(/1 changed field/)).toBeInTheDocument();
  });

  it("shows a dash for a missing previous state (Created)", () => {
    render(
      <AuditLogDetailDialog
        entry={entry({ operation: "Created", newState: JSON.stringify({ id: "host-1" }) })}
        onOpenChange={() => {}}
      />
    );

    expect(within(screen.getByRole("region", { name: "Before" })).getByText("—")).toBeInTheDocument();
    expect(screen.getByRole("region", { name: "After" })).toHaveTextContent('"id": "host-1"');
    expect(changedLines("After")).toEqual([]);
  });

  it("shows a dash for a missing new state (Deleted)", () => {
    render(
      <AuditLogDetailDialog
        entry={entry({ operation: "Deleted", previousState: JSON.stringify({ name: "old" }) })}
        onOpenChange={() => {}}
      />
    );

    expect(within(screen.getByRole("region", { name: "After" })).getByText("—")).toBeInTheDocument();
    expect(screen.getByRole("region", { name: "Before" })).toHaveTextContent('"name": "old"');
  });

  it("renders nothing when no entry is selected", () => {
    render(<AuditLogDetailDialog entry={undefined} onOpenChange={() => {}} />);

    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
  });
});
