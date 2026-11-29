import { render, screen } from "@testing-library/react";
import { SidebarNav } from "@/components/SidebarNav";

jest.mock("next/navigation", () => ({ usePathname: () => "/" }));

describe("SidebarNav", () => {
  it("shows Audit Log to an administrator", () => {
    render(<SidebarNav isAdmin={true} />);
    expect(screen.getByRole("link", { name: /audit log/i })).toHaveAttribute("href", "/audit-log");
  });

  it("hides Audit Log from a non-administrator but keeps the other modules", () => {
    render(<SidebarNav isAdmin={false} />);
    expect(screen.queryByRole("link", { name: /audit log/i })).not.toBeInTheDocument();
    expect(screen.getByRole("link", { name: /routes/i })).toBeInTheDocument();
  });
});
