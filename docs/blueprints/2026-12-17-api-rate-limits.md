# Configurable API rate limits, 2026-12-17
**Ready for approval**. Reviewed against the requested rate table and all controller attributes. User authorized implementing that table in this session.

## Outcome and ownership
The API host currently shares five permits across 37 actions. Keep ASP.NET Core middleware after authorization. Separate admin GETs, admin mutations (including API clients), audit queries and account security. Country keeps its API-key quota across verbs and splits bearer reads from writes. Preserve existing caller keys, windows, no queue and process-local counters.

## Decisions and contract
Development permits per minute are 10 anonymous authentication, 5 recovery, 10 account security, 120 admin reads, 30 admin writes, 120 Country reads, 30 Country writes, 10 refresh/logout and 60 audit. Retain 5 for passkeys. No new restrictions on the two unmetered profile endpoints. Production uses conservative prior per-policy values with independent budgets, configurable separately. Splitting budgets increases aggregate capacity. Return Retry-After seconds on 429 while retaining the JSON message. No authorization, proof, service, schema, integration or dependency changes.

## Implementation and checks
Edit API host registration, controller policy metadata and appsettings. Document partitioning and settings. Test middleware in memory for separate quotas, rejected requests and shared client limits. Verify existing API host tests, build and run the solution. No migration or deployment. Risks include BFF IP sharing, per-instance counters and restart to load settings. No open blockers.
