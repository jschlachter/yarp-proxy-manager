"use client";

import { useEffect, useRef, useState } from "react";
import Link from "next/link";
import { usePathname, useRouter, useSearchParams } from "next/navigation";
import {
  ChevronLeftIcon,
  ChevronRightIcon,
  FilterXIcon,
  HistoryIcon,
  SearchIcon,
  ShieldCheckIcon,
  TriangleAlertIcon,
  RouteIcon,
  UserIcon,
} from "lucide-react";
import AuditLogDetailDialog from "@/components/audit-log/AuditLogDetailDialog";
import { OperationBadge } from "@/components/audit-log/OperationBadge";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Skeleton } from "@/components/ui/skeleton";
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from "@/components/ui/table";
import { apiFetch } from "@/lib/api-fetch";
import {
  DEFAULT_PAGE_SIZE,
  FILTER_KEYS,
  PAGE_SIZES,
  TIME_RANGES,
  formatRelativeTime,
  resourceHref,
  toApiQuery,
  type TimeRange,
} from "@/lib/audit-log";
import type { PaginatedAuditLog } from "@/lib/proxy-manager-client";
import type { AuditLogEntry } from "@/types";

const selectClass =
  "h-8 rounded-lg border border-input bg-transparent px-2.5 py-1 text-sm outline-none focus-visible:border-ring focus-visible:ring-3 focus-visible:ring-ring/50 dark:bg-input/30";

const TEXT_DEBOUNCE_MS = 300;

type LoadState =
  | { status: "loading" }
  | { status: "error"; message: string }
  | { status: "ready"; data: PaginatedAuditLog };

/**
 * Filterable, paged audit log. Filters and page live in the URL (ADR 0006), so a view can be
 * bookmarked or shared and Back works; every fetch is driven by the current search params.
 */
export default function AuditLogClient() {
  const router = useRouter();
  const pathname = usePathname();
  const searchParams = useSearchParams();
  const paramsKey = searchParams.toString();

  const page = Math.max(1, parseInt(searchParams.get("page") ?? "1", 10) || 1);
  const pageSize = PAGE_SIZES.includes(Number(searchParams.get("pageSize")) as never)
    ? Number(searchParams.get("pageSize"))
    : DEFAULT_PAGE_SIZE;
  const range = (searchParams.get("range") ?? "all") as TimeRange;

  const [state, setState] = useState<LoadState>({ status: "loading" });
  const [selected, setSelected] = useState<AuditLogEntry | undefined>();

  /** Writes changes to the URL; any filter change sends the user back to page 1. */
  function update(changes: Record<string, string | null>, resetPage = true) {
    const next = new URLSearchParams(searchParams.toString());
    for (const [key, value] of Object.entries(changes)) {
      if (value) next.set(key, value);
      else next.delete(key);
    }
    if (resetPage) next.delete("page");
    const qs = next.toString();
    router.replace(qs ? `${pathname}?${qs}` : pathname, { scroll: false });
  }

  useEffect(() => {
    let cancelled = false;
    setState({ status: "loading" });

    (async () => {
      try {
        const query = toApiQuery(new URLSearchParams(paramsKey));
        const response = await apiFetch(`/manage/api/audit-log${query ? `?${query}` : ""}`);
        const body = await response.json().catch(() => null);
        if (cancelled) return;
        if (!response.ok) {
          setState({ status: "error", message: body?.detail ?? "Failed to load the audit log." });
          return;
        }
        setState({ status: "ready", data: body as PaginatedAuditLog });
      } catch {
        if (!cancelled) setState({ status: "error", message: "Failed to load the audit log." });
      }
    })();

    return () => {
      cancelled = true;
    };
  }, [paramsKey]);

  const hasFilters = FILTER_KEYS.some((key) => searchParams.has(key));

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-end gap-3 rounded-xl border border-border bg-card/70 p-4 backdrop-blur-sm">
        <Field label="Time range" htmlFor="audit-range">
          <select
            id="audit-range"
            value={range}
            onChange={(e) => {
              const value = e.target.value as TimeRange;
              update({ range: value === "all" ? null : value, from: null, to: null });
            }}
            className={selectClass}
          >
            {Object.entries(TIME_RANGES).map(([value, { label }]) => (
              <option key={value} value={value}>
                {label}
              </option>
            ))}
          </select>
        </Field>

        {range === "custom" && (
          <>
            <Field label="From" htmlFor="audit-from">
              <Input
                id="audit-from"
                type="date"
                value={searchParams.get("from") ?? ""}
                max={searchParams.get("to") ?? undefined}
                onChange={(e) => update({ from: e.target.value })}
                className="w-40"
              />
            </Field>
            <Field label="To" htmlFor="audit-to">
              <Input
                id="audit-to"
                type="date"
                value={searchParams.get("to") ?? ""}
                min={searchParams.get("from") ?? undefined}
                onChange={(e) => update({ to: e.target.value })}
                className="w-40"
              />
            </Field>
          </>
        )}

        <Field label="Resource" htmlFor="audit-resource-type">
          <select
            id="audit-resource-type"
            value={searchParams.get("resourceType") ?? ""}
            onChange={(e) => update({ resourceType: e.target.value })}
            className={selectClass}
          >
            <option value="">All resources</option>
            <option value="ProxyHost">Proxy hosts</option>
            <option value="Certificate">Certificates</option>
          </select>
        </Field>

        <Field label="Action" htmlFor="audit-operation">
          <select
            id="audit-operation"
            value={searchParams.get("operation") ?? ""}
            onChange={(e) => update({ operation: e.target.value })}
            className={selectClass}
          >
            <option value="">All actions</option>
            <option value="Created">Created</option>
            <option value="Updated">Updated</option>
            <option value="Deleted">Deleted</option>
          </select>
        </Field>

        <DebouncedInput
          id="audit-actor"
          label="Actor"
          placeholder="Username or ID"
          icon={UserIcon}
          value={searchParams.get("actor") ?? ""}
          onCommit={(value) => update({ actor: value })}
        />
        <DebouncedInput
          id="audit-search"
          label="Resource name"
          placeholder="Domain or certificate"
          icon={SearchIcon}
          value={searchParams.get("search") ?? ""}
          onCommit={(value) => update({ search: value })}
        />

        <Button
          variant="ghost"
          size="sm"
          disabled={!hasFilters}
          onClick={() => update(Object.fromEntries(FILTER_KEYS.map((key) => [key, null])))}
          className="ml-auto"
        >
          <FilterXIcon className="h-4 w-4" />
          Clear filters
        </Button>
      </div>

      <div className="overflow-hidden rounded-xl border border-border bg-card/70 backdrop-blur-sm">
        {state.status === "error" ? (
          <div role="alert" className="flex items-center gap-3 p-6 text-sm text-destructive">
            <TriangleAlertIcon className="h-5 w-5 shrink-0" />
            {state.message}
          </div>
        ) : state.status === "loading" ? (
          <div className="space-y-3 p-4" aria-label="Loading audit log">
            {Array.from({ length: 6 }, (_, i) => (
              <Skeleton key={i} className="h-9 w-full" />
            ))}
          </div>
        ) : state.data.items.length === 0 ? (
          <EmptyState filtered={hasFilters} />
        ) : (
          <Table>
            <TableHeader>
              <TableRow className="hover:bg-transparent">
                <TableHead className="pl-4">When</TableHead>
                <TableHead>Actor</TableHead>
                <TableHead>Action</TableHead>
                <TableHead>Resource</TableHead>
                <TableHead className="pr-4 text-right">
                  <span className="sr-only">Details</span>
                </TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {state.data.items.map((entry) => (
                <EntryRow key={entry.id} entry={entry} onDetails={() => setSelected(entry)} />
              ))}
            </TableBody>
          </Table>
        )}

        <Footer
          page={page}
          pageSize={pageSize}
          total={state.status === "ready" ? state.data.totalCount : null}
          onPage={(next) => update({ page: next === 1 ? null : String(next) }, false)}
          onPageSize={(size) => update({ pageSize: size === DEFAULT_PAGE_SIZE ? null : String(size) })}
        />
      </div>

      <AuditLogDetailDialog entry={selected} onOpenChange={(open) => !open && setSelected(undefined)} />
    </div>
  );
}

function Field({ label, htmlFor, children }: { label: string; htmlFor: string; children: React.ReactNode }) {
  return (
    <div className="flex flex-col gap-1">
      <label htmlFor={htmlFor} className="text-[11px] font-medium uppercase tracking-wider text-muted-foreground">
        {label}
      </label>
      {children}
    </div>
  );
}

/** A text filter that writes to the URL only after the user pauses typing. */
function DebouncedInput({
  id,
  label,
  placeholder,
  icon: Icon,
  value,
  onCommit,
}: {
  id: string;
  label: string;
  placeholder: string;
  icon: React.ComponentType<{ className?: string }>;
  value: string;
  onCommit: (value: string) => void;
}) {
  const [draft, setDraft] = useState(value);
  const [synced, setSynced] = useState(value);
  // The URL changed from elsewhere (Clear filters, Back): show its value.
  if (value !== synced) {
    setSynced(value);
    setDraft(value);
  }

  // The timer must call the latest onCommit: an older one would rebuild the URL from the search
  // params of its own render and undo a filter changed while the timer was pending.
  const commitRef = useRef(onCommit);
  useEffect(() => {
    commitRef.current = onCommit;
  });

  useEffect(() => {
    if (draft.trim() === value) return;
    const timer = setTimeout(() => commitRef.current(draft.trim()), TEXT_DEBOUNCE_MS);
    return () => clearTimeout(timer);
  }, [draft, value]);

  return (
    <Field label={label} htmlFor={id}>
      <div className="relative">
        <Icon className="pointer-events-none absolute left-2.5 top-1/2 h-3.5 w-3.5 -translate-y-1/2 text-muted-foreground" />
        <Input
          id={id}
          value={draft}
          placeholder={placeholder}
          onChange={(e) => setDraft(e.target.value)}
          className="w-48 pl-8"
        />
      </div>
    </Field>
  );
}

function EntryRow({ entry, onDetails }: { entry: AuditLogEntry; onDetails: () => void }) {
  const href = resourceHref(entry);
  const ResourceIcon = entry.resourceType === "ProxyHost" ? RouteIcon : ShieldCheckIcon;
  const name = entry.resourceName ?? entry.resourceId;

  return (
    <TableRow>
      <TableCell className="pl-4 whitespace-nowrap">
        <time
          dateTime={entry.occurredAt}
          title={new Date(entry.occurredAt).toLocaleString()}
          className="text-muted-foreground"
        >
          {formatRelativeTime(entry.occurredAt)}
        </time>
      </TableCell>
      <TableCell className="max-w-48 truncate font-medium">{entry.actorName ?? entry.actorId}</TableCell>
      <TableCell>
        <OperationBadge operation={entry.operation} />
      </TableCell>
      <TableCell className="max-w-72">
        <span className="flex min-w-0 items-center gap-2">
          <ResourceIcon
            className="h-4 w-4 shrink-0 text-primary"
            aria-label={entry.resourceType === "ProxyHost" ? "Proxy host" : "Certificate"}
          />
          {href ? (
            <Link href={href} className="truncate underline-offset-4 hover:text-primary hover:underline">
              {name}
            </Link>
          ) : (
            <span className="truncate">{name}</span>
          )}
        </span>
      </TableCell>
      <TableCell className="pr-4 text-right">
        <Button variant="outline" size="sm" onClick={onDetails}>
          Details
        </Button>
      </TableCell>
    </TableRow>
  );
}

function EmptyState({ filtered }: { filtered: boolean }) {
  return (
    <div className="flex flex-col items-center justify-center gap-4 py-20 text-center">
      <span className="flex h-14 w-14 items-center justify-center rounded-2xl bg-primary/10 text-primary ring-1 ring-primary/20">
        <HistoryIcon className="h-6 w-6" />
      </span>
      <div className="space-y-1">
        <p className="font-medium">No audit entries found</p>
        <p className="text-sm text-muted-foreground">
          {filtered ? "No changes match these filters." : "Changes to proxy hosts and certificates will appear here."}
        </p>
      </div>
    </div>
  );
}

function Footer({
  page,
  pageSize,
  total,
  onPage,
  onPageSize,
}: {
  page: number;
  pageSize: number;
  total: number | null;
  onPage: (page: number) => void;
  onPageSize: (size: number) => void;
}) {
  const first = total ? (page - 1) * pageSize + 1 : 0;
  const last = total ? Math.min(page * pageSize, total) : 0;

  return (
    <div className="flex flex-wrap items-center justify-between gap-3 border-t border-border px-4 py-3 text-sm">
      <span className="text-muted-foreground">
        {total === null ? " " : `Showing ${first}–${last} of ${total}`}
      </span>
      <div className="flex items-center gap-3">
        <label className="flex items-center gap-2 text-muted-foreground">
          Rows
          <select
            aria-label="Rows per page"
            value={pageSize}
            onChange={(e) => onPageSize(Number(e.target.value))}
            className={selectClass}
          >
            {PAGE_SIZES.map((size) => (
              <option key={size} value={size}>
                {size}
              </option>
            ))}
          </select>
        </label>
        <Button variant="outline" size="sm" disabled={page <= 1} onClick={() => onPage(page - 1)}>
          <ChevronLeftIcon className="h-4 w-4" />
          Previous
        </Button>
        <Button
          variant="outline"
          size="sm"
          disabled={total === null || page * pageSize >= total}
          onClick={() => onPage(page + 1)}
        >
          Next
          <ChevronRightIcon className="h-4 w-4" />
        </Button>
      </div>
    </div>
  );
}
