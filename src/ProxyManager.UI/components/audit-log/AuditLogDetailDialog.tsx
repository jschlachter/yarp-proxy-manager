"use client";

import { useState } from "react";
import { Badge } from "@/components/ui/badge";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { changedKeys, parseState } from "@/lib/audit-log";
import { cn } from "@/lib/utils";
import type { AuditLogEntry } from "@/types";
import { OperationBadge } from "./OperationBadge";

interface AuditLogDetailDialogProps {
  entry: AuditLogEntry | undefined;
  onOpenChange: (open: boolean) => void;
}

/** Before/after state of one audit entry, side by side, with changed top-level keys highlighted. */
export default function AuditLogDetailDialog({ entry, onOpenChange }: AuditLogDetailDialogProps) {
  // Keep rendering the last entry after close so the exit animation has content to fade out.
  const [shown, setShown] = useState(entry);
  if (entry && entry !== shown) setShown(entry);

  const previous = parseState(shown?.previousState ?? null);
  const next = parseState(shown?.newState ?? null);
  const changed = changedKeys(previous, next);

  return (
    <Dialog open={!!entry} onOpenChange={onOpenChange}>
      {shown && (
        <DialogContent className="gap-5 p-6 sm:max-w-4xl max-h-[85vh] overflow-y-auto">
          <DialogHeader className="gap-3 pr-8">
            <DialogTitle className="truncate">{shown.resourceName ?? shown.resourceId}</DialogTitle>
            <DialogDescription className="flex flex-wrap items-center gap-1.5">
              <OperationBadge operation={shown.operation} />
              <Badge variant="outline" className="border-transparent bg-primary/10 text-primary">
                {shown.resourceType === "ProxyHost" ? "Proxy host" : "Certificate"}
              </Badge>
              <span className="text-xs text-muted-foreground">
                by {shown.actorName ?? shown.actorId} · {new Date(shown.occurredAt).toLocaleString()}
              </span>
            </DialogDescription>
          </DialogHeader>

          {changed.size > 0 && (
            <p className="text-xs text-muted-foreground">
              {changed.size} changed {changed.size === 1 ? "field" : "fields"} highlighted.
            </p>
          )}

          <div className="grid gap-4 md:grid-cols-2">
            <StatePane title="Before" state={previous} changed={changed} tone="before" />
            <StatePane title="After" state={next} changed={changed} tone="after" />
          </div>
        </DialogContent>
      )}
    </Dialog>
  );
}

function StatePane({
  title,
  state,
  changed,
  tone,
}: {
  title: string;
  state: Record<string, unknown> | null;
  changed: Set<string>;
  tone: "before" | "after";
}) {
  return (
    <section aria-label={title} className="min-w-0 space-y-2">
      <h3 className="text-xs font-semibold uppercase tracking-wider text-muted-foreground">{title}</h3>
      <div className="rounded-xl border border-border/60 bg-muted/40 p-3 font-mono text-xs leading-relaxed">
        {state === null ? (
          <p className="text-muted-foreground">—</p>
        ) : (
          <pre className="whitespace-pre-wrap break-words">
            {"{\n"}
            {Object.entries(state).map(([key, value], i, all) => (
              <span
                key={key}
                data-changed={changed.has(key) || undefined}
                className={cn(
                  "-mx-3 block px-3",
                  changed.has(key) &&
                    (tone === "before"
                      ? "bg-rose-500/10 text-rose-700 dark:text-rose-300 shadow-[inset_2px_0_0] shadow-rose-500"
                      : "bg-emerald-500/10 text-emerald-700 dark:text-emerald-300 shadow-[inset_2px_0_0] shadow-emerald-500")
                )}
              >
                {`  ${JSON.stringify(key)}: ${JSON.stringify(value, null, 2).replace(/\n/g, "\n  ")}${i < all.length - 1 ? "," : ""}`}
              </span>
            ))}
            {"}"}
          </pre>
        )}
      </div>
    </section>
  );
}
