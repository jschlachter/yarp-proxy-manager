import { Badge } from "@/components/ui/badge";
import { cn } from "@/lib/utils";
import type { AuditOperation } from "@/types";

const STYLES: Record<AuditOperation, string> = {
  Created: "bg-emerald-500/10 text-emerald-500 ring-emerald-500/20",
  Updated: "bg-sky-500/10 text-sky-500 ring-sky-500/20",
  Deleted: "bg-rose-500/10 text-rose-500 ring-rose-500/20",
};

/** Colour-coded badge for an audit operation. */
export function OperationBadge({ operation }: { operation: AuditOperation }) {
  return (
    <Badge variant="outline" className={cn("border-transparent ring-1", STYLES[operation])}>
      {operation}
    </Badge>
  );
}
