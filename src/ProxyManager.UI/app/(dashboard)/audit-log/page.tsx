import { redirect } from "next/navigation";
import { headers } from "next/headers";
import { getSession } from "@/lib/auth";
import AuditLogClient from "./AuditLogClient";

export default async function AuditLogPage() {
  const headersList = await headers();
  const session = getSession(headersList);

  // Admin-only (ADR 0006); the BFF route and the API enforce the same rule.
  if (!session.isAdmin) {
    redirect("/");
  }

  return (
    <div className="mx-auto max-w-6xl p-6 sm:p-8 space-y-8">
      <div className="space-y-1">
        <h1 className="text-2xl font-bold tracking-tight text-gradient">Audit Log</h1>
        <p className="text-sm text-muted-foreground">
          Every change to proxy hosts and certificates: who made it, what changed and when.
        </p>
      </div>

      <AuditLogClient />
    </div>
  );
}
