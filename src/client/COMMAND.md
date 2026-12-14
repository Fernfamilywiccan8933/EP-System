# Procurement Command frontend

The shared shell uses the same workspace permissions as Home. Search matches authorized page names in the active language. There is no API for full-text tender search. The mobile menu includes language selection, and the organization link opens the existing picker.

## Dashboard data

- Government workspaces load the first page of tenders ordered by creation. Supplier workspaces load the first page of eligible tenders ordered by publication. The endpoints return up to 25 items and a next-page flag. When another page exists, the dashboard identifies the sample size. An aggregate endpoint would be needed for efficient all-page totals.
- Segments represent records on that page. Government users see Draft and Published. Supplier users see Open and Closed based on the deadline and the browser clock. Selecting a metric opens the corresponding server-filtered catalog.
- The timeline shows up to five upcoming published deadlines from that page. Each bar runs from the current time to the deadline, scaled to the last displayed deadline. The register shows up to six records. Open the catalog for full results.
- The activity stream uses the first five platform audit events only with platform audit read access. That endpoint covers government entity and cross-entity grant changes. Procurement-specific events and actor display names would need additional data. The audit table retains the original action identifiers.
- The list API has no evaluation or award states, bid counts, categories or human-readable reference numbers. Unavailable metrics are marked accordingly. The register abbreviates the tender ID and the detail page displays it in full.

## Review

Follow the [local setup instructions](../../README.md). In this folder run `npm ci` and `npm run dev`. Sign in with an existing account and choose an organization. Compare government and supplier views with the same language selected. Use the header language buttons or mobile menu to check RTL. Use `npm run typecheck`, `npm run lint`, `npm test` and `npm run build` for frontend checks.
