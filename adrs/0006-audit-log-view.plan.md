# Plan: Audit log view (ADR 0006)

**Status:** Implemented — awaiting review

## Goal

An administrator can open **Audit Log** in the UI and see management activity for proxy hosts
and certificates, newest first. Users who aren't administrators don't see it and can't reach its
data, in the UI or in the API. Every change is saved together with its audit entry: if either
fails, both are rolled back and the user sees an error. Each entry shows who made the change,
what changed and when. The list can be filtered by time range, resource type, operation, actor
and resource name. The page size is 25, 50 or 100, and the user moves through pages. Each entry
opens a dialog that shows the state before and after the change.

**Out of scope:**
- Finer-grained roles for the audit log, such as product owner or security. Administrators only
  for now.
- Retention and purging. Entries are kept forever (`AuditOptions.RetentionDays` stays unused).
- Making domain-event publishing atomic with the change (an outbox).
- Auditing the files service, logins, or proxy traffic.
- Exporting entries, and "history" links from the host and certificate detail pages.
- Backfilling actor or resource names on existing rows.

## Tasks

### 1. Generalize the audit entry — [x] done

- `src/ProxyManager.Core/AggregatesModel/AuditLogAggregate/AuditLogEntry.cs`:
  - Add `public enum AuditResourceType { ProxyHost, Certificate }`.
  - Replace `ProxyHostId` with `ResourceType` and `ResourceId`.
  - Add `string? ResourceName` and `string? ActorName`.
  - Update the `Create(...)` signature to take the new fields.
- `IAuditLogRepository`: replace `GetByProxyHostAsync` and `GetAllAsync` with
  `Task<(IReadOnlyList<AuditLogEntry> Items, int TotalCount)> QueryAsync(AuditLogFilter filter, int page, int pageSize, CancellationToken ct)`.
  Add the `AuditLogFilter` record (`From`, `To`, `ResourceType?`, `Operation?`, `Actor?`,
  `Search?`) in the same folder.
- `AuditLogEntryConfiguration`:
  - Map `resource_type` as a string (`HasConversion<string>()`, max length 32).
  - Rename `proxy_host_id` to `resource_id`.
  - Map `resource_name` (max length 256) and `actor_name` (max length 256).
- Add a migration:
  `dotnet ef migrations add GeneralizeAuditLog --project src/ProxyManager.Infrastructure`.
  Hand-edit it to use `RenameColumn` instead of drop-and-add, and add `resource_type` with
  `defaultValue: "ProxyHost"` so existing rows are backfilled.
- `PostgresAuditLogRepository.QueryAsync`:
  - Apply each filter only when it is set.
  - Match `Actor` with `EF.Functions.ILike` on `ActorName` or `ActorId`.
  - Match `Search` with `ILike` on `ResourceName`.
  - Escape `%` and `_` in the user's input.
  - Run `CountAsync` before `Skip`/`Take`, and sort by `OccurredAt` descending.
- Make the same change to `InMemoryAuditLogRepository` and the test fake
  `tests/ProxyManager.API.Tests/Unit/Fakes/FakeAuditLogRepository.cs`. Both match with
  case-insensitive `Contains`.

**Verify:**
- Update `tests/ProxyManager.Core.Tests/Unit/AuditLogEntryTests.cs`.
- Update `InMemoryAuditLogRepositoryTests` to cover each filter, the total count when results span
  more than one page, and newest-first order.
- Extend the integration test `PostgresAuditLogRepositoryTests` to cover the `ILike` actor and
  search filters, a search string containing `%`, and a date range.
- Apply the migration to a database with existing rows. Check that they read back as `ProxyHost`
  with the same `resource_id`.

### 2. Carry the actor's name on commands — [x] done

- Add `src/ProxyManager.API/Endpoints/ClaimsPrincipalExtensions.cs`, following the files
  service's version: `GetActorId()` reads `NameIdentifier`, then `sub`, then `"unknown"`, and
  `GetActorName()` reads `preferred_username`, then `name`, then `Identity.Name`.
- Replace the inline `actorId` lookups in `ProxyHostEndpoints` and `CertificateEndpoints` with
  these helpers.
- Add `string? ActorName` to the commands that carry `ActorId`:
  - `CreateProxyHostCommand`, `UpdateProxyHostCommand`, `DeleteProxyHostCommand`
  - `AssignCertificateCommand`
  - `CreateCertificateCommand`, `UpdateCertificateCommand`, `DeleteCertificateCommand`

**Verify:** the solution builds. Then check that a real Authentik access token carries
`preferred_username`. Decode one in the dev setup, or log the claim once. If the token doesn't
carry it, add the `profile` scope to the API's Authentik provider. Don't switch to a different
claim.

### 3. Save each change and its audit entry in one transaction — [x] done

- Core: add `SeedWork/IUnitOfWork.cs` with
  `Task ExecuteInTransactionAsync(Func<CancellationToken, Task> work, CancellationToken ct)`.
- Infrastructure:
  - `PostgresUnitOfWork(ProxyManagerDbContext db)`: `await using var tx = await
    db.Database.BeginTransactionAsync(ct)`, run `work`, then `tx.CommitAsync(ct)`. An exception
    disposes the transaction uncommitted, which rolls it back. The repositories share the scoped
    `DbContext`, so their `SaveChangesAsync` calls join the transaction.
  - `InMemoryUnitOfWork`: runs `work` and nothing else.
  - Register `PostgresUnitOfWork` in `AddProxyManagerInfrastructure()`.
- API `Program.cs` (through a `ServiceCollectionExtensions` method): add `AddProblemDetails()` and
  `UseExceptionHandler()`, so an unhandled exception returns a 500 problem response. Set its
  detail to "The change was not saved." and don't include exception text.
- Add a `FakeUnitOfWork` test fake that runs the work, and can be told to throw after it, to
  simulate a failed commit.

**Verify:**
- Integration test `PostgresUnitOfWorkTests` (Testcontainers): a proxy host add plus an audit
  append inside the transaction, followed by a thrown exception, leaves neither row in the
  database. Without the exception, both rows are there.
- Unit test: the exception handler returns a 500 problem response with that detail.

### 4. Write audit entries for every mutation — [x] done

- Every handler below injects `IUnitOfWork` and puts its repository write and its
  `auditLog.AppendAsync` inside one `ExecuteInTransactionAsync` call. Validation and lookups stay
  outside it. The domain event is built only after the call returns, so a rollback publishes
  nothing.

- Proxy host handlers (create, update, delete):
  - Pass `AuditResourceType.ProxyHost`, `ResourceName` (the first domain name) and `ActorName`.
  - `CreateProxyHostHandler`: record the serialized DTO as `newState`. It is null today.
- `AssignCertificateHandler`:
  - Inject `IAuditLogRepository`.
  - Serialize the host DTO before and after the assignment, and append an `Updated` entry for the
    `ProxyHost`.
- Certificate handlers (create, update, delete):
  - Inject `IAuditLogRepository`.
  - Append `Created`, `Updated` and `Deleted` entries for the `Certificate`, with the DTO from
    `GetCertificatesHandler.MapToDto` as the before and after state, and `ResourceName = cert.Name`.
  - In `CreateCertificateHandler`, put the certificate add, the Files asset commits and the audit
    append in the transaction, in that order. A failed asset commit then rolls back the
    certificate and its entry, and the uncommitted assets are swept as staged.

**Verify:**
- Extend the existing handler tests in `tests/ProxyManager.API.Tests/Unit/Handlers/`, using
  `FakeAuditLogRepository`:
  - Each certificate handler appends one entry with the right operation, resource type, ID and
    name.
  - `AssignCertificateHandler` appends one `Updated` entry whose new state contains the
    certificate ID.
  - No certificate entry's state contains the passphrase.
  - `CreateProxyHostHandler` now stores the new state.
  - For one proxy host handler and one certificate handler: when `FakeAuditLogRepository` throws
    on append, the handler throws and returns no event. The rollback itself is covered by the
    task 3 integration test.
- Integration test in `ProxyHostEndpointsTests`: make the audit append fail (replace
  `IAuditLogRepository` with a throwing one in the test host), `POST` a host, and check the
  response is a 500 problem and `GET /api/proxyhosts` doesn't contain it.

### 5. `GET /api/audit-log` (administrators only) — [x] done

- Core:
  - Add `Messages/Queries/GetAuditLogQuery.cs`, which carries the filter fields and
    `Page`/`PageSize`.
  - Add `DTOs/AuditLogEntryDto.cs` with `Id`, `OccurredAt`, `ActorId`, `ActorName`, `Operation`,
    `ResourceType`, `ResourceId`, `ResourceName`, `PreviousState` and `NewState`. The enums are
    strings and the state fields are raw JSON strings.
- API:
  - Add `Handlers/GetAuditLogHandler.cs`, which maps the query to an `AuditLogFilter`, calls
    `QueryAsync`, and returns a `PagedResult<AuditLogEntryDto>`.
  - Add an options class bound to `Authorization` with `AdminGroup` (falling back to the UI's
    `ADMIN_GROUP_CLAIM`, then `proxy-admins`), and an `Admin` policy that requires a `groups`
    claim with that value. Register it in a
    `ServiceCollectionExtensions` method.
  - Add `Endpoints/AuditLogEndpoints.cs`, with `MapGroup("/api/audit-log").RequireAuthorization("Admin")`
    and `MapGet("/")`.
  - Document `Authorization__AdminGroup` in `systemd/proxymanager.env.example` as an optional
    override of `ADMIN_GROUP_CLAIM`. The API unit already reads that file through
    `EnvironmentFile=`.
  - The endpoint validates its query string:
    - `page` must be at least 1.
    - `pageSize` must be between 1 and 100. The default is 25.
    - `resourceType` and `operation` must parse, ignoring case.
    - `from` must not be later than `to`.
  - Invalid input returns `TypedResults.Problem` with status 400, matching the existing
    endpoints.
  - Call `app.MapAuditLogEndpoints()` in `Program.cs`.

**Verify:**
- Decode a real Authentik access token in the dev setup and check it carries `groups`. If it
  doesn't, add a scope mapping for groups to the API's Authentik provider. Don't switch to a
  different claim.
- Unit-test `GetAuditLogHandler`: the filters are passed through, the DTO is mapped, and the
  `PagedResult` totals are correct.
- Add `tests/ProxyManager.API.Tests/Integration/AuditLogEndpointsTests.cs`, following
  `ProxyHostEndpointsTests`:
  - An unauthenticated request gets 401.
  - A signed-in user without the admin group gets 403.
  - Creating a host and then a certificate returns both entries, newest first.
  - `resourceType=Certificate` returns only the certificate entry.
  - `pageSize=1` returns `TotalCount = 2`.
  - `pageSize=500` and `from > to` each return 400.

### 6. UI: client, BFF route, module — [x] done

- `src/ProxyManager.UI/types`: add the `AuditLogEntry` type.
- `lib/proxy-manager-client.ts`: add `listAuditLog(session, params)`, which builds the query
  string from the filters that are set.
- `app/api/audit-log/route.ts`:
  - Add a `GET` handler that passes through only the known query parameters and clamps
    `pageSize` to 100, following `app/api/certificates/route.ts`.
  - Return 403 when `!session.isAdmin`, like `app/api/routes/route.ts`.
- `lib/modules.ts`: add `adminOnly?: boolean` to `Module`, and add
  `{ label: "Audit Log", href: "/audit-log", icon: HistoryIcon, enabled: true, adminOnly: true }`.
- `components/SidebarNav.tsx`: take an `isAdmin` prop and hide `adminOnly` modules when it is
  false. `app/(dashboard)/layout.tsx` passes `session.isAdmin`.

**Verify:**
- Add a Jest test under `tests/unit/api/` for the BFF route: parameters are passed through,
  unknown parameters are dropped, `pageSize` is clamped, a non-admin session gets 403, and
  upstream errors map to a problem response.
- Jest test for `SidebarNav`: Audit Log is shown for an admin and hidden otherwise.
- Update `tests/e2e/modules.spec.ts` to expect the new navigation entry.

### 7. UI: audit log page — [x] done

- `app/(dashboard)/audit-log/page.tsx`: redirect a non-admin to `/`, like
  `app/(dashboard)/certificates/new/page.tsx`. Then render the page header (title "Audit Log", with the
  `text-gradient` style used on other pages), plus `AuditLogClient`.
- `app/(dashboard)/audit-log/AuditLogClient.tsx`:
  - **State:** the filters and page are read from and written to the URL search parameters
    (`useSearchParams` plus `router.replace`). Data comes from `/api/audit-log` through
    `lib/api-fetch.ts`.
  - **Filter bar:**
    - A time range preset (last 24 h, 7 days or 30 days, all time, or custom from/to dates).
    - A resource type select and an operation select.
    - Actor and search text inputs, debounced by about 300 ms.
    - A "Clear filters" button.
    - Changing any filter resets to page 1.
  - **Table** (`components/ui/table.tsx`), with these columns:
    - When: relative time, with the exact local time on hover.
    - Actor: `actorName ?? actorId`.
    - Action: an operation badge.
    - Resource: a type icon plus `resourceName ?? resourceId`. The name links to the resource's
      detail page unless the operation is `Deleted`.
    - A "Details" button.
  - **States:** a skeleton while loading, an empty state when no entry matches, and an error
    state for a problem response.
  - **Footer:** "Showing X–Y of N", Previous and Next buttons, and a 25/50/100 page-size select.
- `components/audit-log/AuditLogDetailDialog.tsx`: shows the previous and new state as formatted
  JSON side by side (stacked on narrow screens). Top-level keys that differ are highlighted, and
  a missing side shows "—".
- Style it to match the existing dashboard: dark, vibrant, not stock shadcn grey.

**Verify:**
- Jest component tests for `AuditLogClient`:
  - Changing a filter updates the URL and resets the page.
  - The pagination buttons are disabled at the first and last page.
  - The empty state renders when there are no results.
- Jest component tests for the detail dialog: changed keys are highlighted, and the dialog
  handles a null previous state or new state.
- Add a Playwright spec `tests/e2e/audit-log.spec.ts`: create a route, open Audit Log, see the
  entry, filter by resource type, and open its details.
- Manual check in the browser with `npm run dev` and "Launch It All": edit a host, assign a
  certificate, and delete a certificate. Each change appears with the actor's name, and the
  filters and page size behave as expected. Sign in as a user outside the admin group: Audit Log
  isn't in the navigation, `/audit-log` redirects, and `/api/audit-log` returns 403.
- Manual check: stop PostgreSQL mid-session, edit a host, and check the UI shows the
  "change was not saved" error and the host is unchanged once the database is back.

## Implementation notes

Deviations from the tasks above, and how the checks were run:

- **Problem detail on reads.** The exception handler says "The change was not saved." only for
  writes. A failed `GET`/`HEAD` says "An unexpected error occurred.", because nothing was being
  saved.
- **`ActorName` is an optional trailing parameter** (`= null`) on each command, so existing call
  sites and tests that don't care about it stay unchanged.
- **Shared in-memory query.** `InMemoryAuditLogRepository.Query` is a public static method that the
  test fake `FakeAuditLogRepository` reuses, so the filter logic exists once outside Postgres.
- **Back button.** Filters are written with `router.replace`, as planned, so changing a filter adds
  no history entry. A filtered view still survives reload, a shared link, and Back after
  following a resource link (checked in the browser).
- **Stored state keys are PascalCase** (`"Destination"`), matching the proxy host entries written
  before this change. The details dialog shows them as stored.
- **Certificate assignment has no UI.** The manual check assigned a certificate through
  `PUT /api/proxyhosts/{id}/certificate` and saw the `Updated` entry with `CertificateId` changed.
- **Claims check.** A real Authentik access token (`scripts/get-token.sh`, scopes `openid profile`)
  carries `preferred_username` and a `groups` array. The proxy's browser login requests the same
  `profile` scope. No Authentik change was needed.
- **How the manual checks were run.** "Launch It All" with a real Authentik login wasn't possible
  here. Development's database is the shared lab one, and this migration would break the deployed
  API there. The checks ran instead against a throwaway Postgres, the API configured through
  `Authentication:Schemes:Bearer` with a locally signed JWT, and `next dev` with `DEV_AUTH_*`.
  Playwright drove the browser, with `/manage/api/**` rewritten to `/api/**` as the proxy does.
  Two certificates were seeded with SQL, because the Files service wasn't running.
- **Database down mid-edit (task 7) — checked.** With an edit page open, the throwaway Postgres
  was stopped (`podman stop`) and the host saved from the UI. The form showed "The change was not
  saved." Once the database was back, the host still had its old destination, and the audit log
  still had the same number of entries.
- **Admin group on upgrade.** A first deploy returned 403 to an admin: the site set only
  `ADMIN_GROUP_CLAIM=ypm admins`, and the API fell back to `proxy-admins`. The API now uses
  `ADMIN_GROUP_CLAIM` when `Authorization:AdminGroup` isn't set, so existing env files need no
  change. `systemd/proxymanager/deploy.sh` warns only when an explicit `Authorization__AdminGroup`
  names a different group. The migration renames
  `proxy_host_id`, so the old API image can't run against a migrated database.
- **Pre-existing test issues, not fixed here.**
  - Run in parallel, the API integration tests fail often with Wolverine
    `IndeterminateRoutesException` (30 of 75 on `main`). Serially (`--parallel none`) they all
    pass except `FileAssetClientTests`, whose Files host fails to start here.
  - Some existing e2e specs target fields the forms no longer have, such as `#upstreamUrl`.
    `modules.spec.ts` "navigating to Health Checks page works" fails with a strict-mode selector
    error.
  - `npm run build` fails its type check on four existing unit-test files (`tests/unit/api/routes*.test.ts`,
    `tests/unit/lib/proxy-manager-client.test.ts`), which are unchanged from `main`. The app code
    compiles, and Jest passes.

## Open questions

None. The actor name is the Authentik username (`preferred_username`), as decided on 2026-10-04.
Admin-only access, the transaction requirement and keeping entries forever come from PRD 0006,
as decided on 2026-11-28.
