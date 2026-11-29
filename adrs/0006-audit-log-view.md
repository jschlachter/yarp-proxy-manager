# ADR 0006: Audit log view

**Status:** Accepted

## Context

Administrators need a page where they can see what changed in the application, who changed it,
and when. Only administrators (the existing admin group, `proxy-admins` by default) may view it.
Finer-grained roles, such as product owner or security, can come later. Every change must have
its audit entry: if either the change or the entry fails to save, both are rolled back and the
user is told. Entries are kept indefinitely; there is no retention policy for now. The
requirements are in [PRD 0006: Audit log view](../prds/0006-audit-log-view.md).

An `audit_log_entries` table already exists (`AuditLogEntry`, `IAuditLogRepository`), but it has
these gaps:

- **Only proxy hosts are recorded.** The create, update and delete handlers for proxy hosts append
  entries. Certificate create, update and delete, and certificate assignment
  (`AssignCertificateHandler`), record nothing. The table is keyed by `proxy_host_id`, so it can't
  hold any other kind of resource.
- **The change and its entry aren't atomic.** Each repository call runs its own `SaveChangesAsync`,
  so the change is saved before the entry is appended. If the append fails, the change stays and
  the error surfaces as a bare 500 with no problem details.
- **The actor is unreadable.** `ActorId` is the OIDC `sub`, which is an opaque Authentik ID.
- **Deleted resources are hard to identify.** The only description of a deleted resource is inside
  the `previous_state` JSON. A `Created` entry stores no state at all (`newState: null`).
- **Nothing reads the entries.** No endpoint returns them. `GetAllAsync` and `GetByProxyHostAsync`
  support paging but return no total count and have no filters beyond a date range.
- **The API has no notion of an administrator.** Admin checks happen only in the UI's BFF routes
  (`session.isAdmin`, from `X-Auth-Groups`). The proxy forwards `/api/**` straight to the API with
  the user's access token, so any signed-in user could call an API endpoint the BFF hides.

## Decision

1. **Store entries for any resource.** Replace `ProxyHostId` with `ResourceType` (`ProxyHost` or
   `Certificate`, stored as a string) and `ResourceId`. Add `ResourceName`, captured when the entry
   is written: the first domain name for a host, or the name for a certificate. Add `ActorName`,
   taken from the token's `preferred_username` claim, falling back to `name`. One migration renames
   the column and backfills `resource_type = 'ProxyHost'`. Existing rows keep a null `ActorName`
   and `ResourceName`.
2. **Audit certificate changes as well.** Certificate create, update and delete each write an
   entry. Certificate assignment writes an `Updated` entry for the proxy host, with its state
   before and after. `Created` entries now store the new state. The stored state is always the
   resource's DTO, so certificate passphrases are never recorded.
3. **Save each change and its entry in one database transaction.** Add an `IUnitOfWork` in Core
   with `ExecuteInTransactionAsync(Func<CancellationToken, Task> work, CancellationToken ct)`. The
   Postgres implementation opens a transaction on the scoped `ProxyManagerDbContext`, runs the
   work (the repositories' own `SaveChangesAsync` calls join it), and commits only if the work
   completes; any exception rolls it back. The in-memory implementation just runs the work. Every
   mutating handler wraps its repository write and audit append in it. The handler throws on
   failure, so Wolverine never publishes its domain event. The API adds `AddProblemDetails()` and
   `UseExceptionHandler()`, so an unexpected failure returns a 500 problem response saying the
   change wasn't saved, and the UI shows it like any other error.
4. **An admin-only, filtered query.** Add an `Admin` authorization policy to the API that requires
   a `groups` claim containing `Authorization:AdminGroup`. When that isn't set, the API uses the
   UI's `ADMIN_GROUP_CLAIM`, which the API container reads from the same env file, and then
   `proxy-admins`. `GET /api/audit-log` requires that policy. It takes
   these filters: `from`/`to` (applied to `OccurredAt`), `resourceType`, `operation`, `actor`
   (case-insensitive substring match on actor name or ID), `search` (case-insensitive substring
   match on resource name), and `page`/`pageSize` (default 25, max 100). It returns a
   `PagedResult<AuditLogEntryDto>` sorted newest first. The endpoint dispatches a Wolverine
   `GetAuditLogQuery`, like the other endpoints. One `IAuditLogRepository.QueryAsync` replaces
   `GetAllAsync` and `GetByProxyHostAsync`.
5. **An admin-only "Audit Log" UI module.** It has a filter bar, a page-size selector, a results
   table with pagination, and a details dialog that shows the previous and new state side by side.
   The filters are kept in the URL query string, so a filtered view can be shared or bookmarked and
   the browser's Back button works. The navigation entry, the page and the BFF route are shown to
   or served for administrators only, using the existing `session.isAdmin`.

## Alternatives

- **Build the view over the existing proxy-host entries only.** This is the simplest option that
  could work: add an endpoint and a page, and change no schema. It was rejected because
  certificate activity, including assignment changes that alter live TLS, would stay invisible.
  The table is still small, so generalizing it now costs little.
- **Save once per handler instead of opening a transaction.** Repositories would only stage
  changes, and the handler would call `SaveChangesAsync` once. This is atomic without an explicit
  transaction, but it changes every repository's contract and every caller, including the hosted
  services. Wrapping the existing calls in a transaction gets the same guarantee with a smaller
  change.
- **Wolverine's EF Core transactional middleware and outbox.** This would also make event
  publishing atomic with the change, which the PRD doesn't ask for. It adds a package, outbox
  tables and new failure modes. Rejected as more than the requirement needs.
- **Check for administrators in the BFF only,** as the other admin actions do today. Rejected
  because `/api/**` is reachable through the proxy with any signed-in user's token, and the PRD
  says the audit data itself is admin-only.
- **Resolve actor names at read time** through Authentik's API. This adds an outbound dependency
  and credentials to a read path. Storing the name when the entry is written is simpler, and it
  also shows who the actor was at that moment.
- **Write audit entries from a Wolverine handler that subscribes to the domain events.** The
  events don't carry the actor or the previous state, and the entry couldn't share the change's
  transaction.
- **Full-text search over the state JSON.** This is more than "basic filtering" needs. A substring
  match on the resource name covers finding a host or a certificate.

## Consequences

- Entries written before this change show the raw `sub` as the actor and have no resource name.
  The UI falls back to the resource ID for them.
- Every command now carries `ActorName`, so endpoints share one claims helper.
- The API's admin check depends on the access token carrying a `groups` claim. If Authentik
  doesn't include it today, its provider needs a scope mapping that does.
- One setting, `ADMIN_GROUP_CLAIM`, names the admin group for both the UI and the API.
  `Authorization:AdminGroup` can still override it for the API, and `deploy.sh` warns when an
  override names a different group.
- Calls to the Files service can't join the database transaction. When a certificate is created,
  its assets are committed in the Files service before the transaction commits. If the database
  commit then fails, the assets are left committed to a certificate that doesn't exist. This needs
  a database failure in a narrow window, and the leftover files cause no harm.
- Domain events are still published after the transaction commits, not in it. If publishing fails,
  the change and its entry are saved, but the proxy or the Files service may not hear about it
  until the next reload. This is unchanged from today.
- The API returns the stored state JSON in list rows. At 100 rows per page this payload is
  acceptable, and the details dialog needs no second request.
- Entries are kept forever. `AuditOptions.RetentionDays` and `PurgeOlderThanAsync` stay unused.
