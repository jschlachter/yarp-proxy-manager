# PRD 0006: Audit log view

**Status:** Approved · **Last updated:** 2026-11-28 14:16

**Related:** [ADR 0006: Audit log view](../adrs/0006-audit-log-view.md) ·
[Implementation plan](../adrs/0006-audit-log-view.plan.md)

## Problem

People who manage the proxy have no way to see what changed, who changed it, or when. When a site
breaks or a certificate stops being served, the only way to find out whether someone edited the
host, swapped its certificate or deleted something is to ask around. Some activity is recorded
behind the scenes for proxy hosts, but nobody can view it, the person responsible shows up as an
opaque ID, and certificate changes aren't recorded at all, even though reassigning a certificate
changes live TLS for a site.

## Goals

- Administrators can open an **Audit Log** page and see every change to proxy hosts and
  certificates, newest first.
  - **Why:** when something breaks, the first question is "what changed recently?", and today
    nothing answers it.
  - **Success looks like:** creating, editing or deleting a host or certificate, or assigning a
    certificate to a host, each produces exactly one entry that appears on the page. A signed-in
    user who isn't an administrator sees no Audit Log entry in the navigation and can't reach
    the page or its data.
- Every recorded change has an audit entry, without exception.
  - **Why:** a log with gaps can't be trusted to answer "what changed?", so the people relying
    on it would still have to ask around.
  - **Success looks like:** if the change or its audit entry fails to save, neither is kept, the
    resource is left as it was, and the user sees an error saying the change wasn't made.
- Each entry says who made the change in a form a person recognises, what resource it touched and
  what kind of change it was.
  - **Why:** an Authentik user ID or a bare resource ID doesn't tell anyone who to talk to or
    which site was affected, especially once the resource is deleted.
  - **Success looks like:** new entries show the actor's Authentik username and the resource's
    name (a host's first domain, a certificate's name), including for deleted resources.
- Users can narrow the list down and see the detail of a single change.
  - **Why:** the log grows with every edit, and finding "who touched `example.com` last week"
    shouldn't mean scrolling through everything.
  - **Success looks like:** the list can be filtered by time range, resource type, operation,
    actor and resource name; it pages at 25, 50 or 100 entries; a filtered view survives a page
    reload, a shared link and the Back button; and opening an entry shows its state before and
    after the change side by side.

## Scope

**In scope**

- Recording create, update and delete for proxy hosts and certificates, and certificate
  assignment as a change to the host.
- Recording the actor's username and the resource's name at the time of the change.
- Recording the resource's state before and after each change, including on create.
- Saving a change and its audit entry together: both succeed or both are rolled back, and the
  user is told when a change fails.
- An **Audit Log** entry in the UI navigation, visible only to administrators (the existing
  administrator group). The audit data is likewise available to administrators only.
- Keeping entries indefinitely. There is no retention policy for now.
- Filtering, page-size choice, pagination and a before/after detail view.
- Must use the existing Authentik sign-in; no new identity source.
- Secrets, such as certificate passphrases, must never appear in an entry.

**Out of scope**

- Finer-grained roles for viewing the audit log, such as product owner or security. These come
  later; for now it's administrators only.
- A retention policy and automatic purging of old entries.
- Auditing the files service, sign-ins or proxied traffic.
- Exporting entries, and "history" links from the host and certificate pages.
- Filling in usernames and resource names on entries recorded before this change. Those show the
  raw IDs.
- Searching inside the recorded state, beyond matching the resource name.

## Open questions

None.
