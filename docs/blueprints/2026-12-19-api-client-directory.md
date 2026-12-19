# API client directory and key metadata

**Ready for approval** · 2026-12-19 · Revision 1

## Outcome and confirmed requirements

Implement both reads in the sibling web project's `docs/api-clients-api-request.md` so administrators can select existing clients and inspect keys. Keep all four POST contracts and their one-time secret handling unchanged. Approval covers API code, tests, documentation and removal of the two web test exceptions. Deployment and portal rollout require separate authorization.

## Observed ownership and proposed flow

The endpoint matrix currently lists four POSTs. In `ahis.template.api/Controllers/v1/ApiClientController.cs`, controller metadata applies ApiClientAdminPolicy and AdminWritePolicy. Each POST also calls the Identity administration service for actor and proof checks. Program.cs authenticates and authorizes before rate limiting.

Add two query-only actions to this controller. Extend Application's `Interfaces/Services/IApiClientService.cs` and Infrastructure's `Services/ApiClientService.cs` with cancellable page reads against ApplicationDbContext. Follow this module's direct calls. Keep EF queries inside Infrastructure. Add dedicated read models under Domain's `Models/ViewModels/ApiKeyAuthenticationVM` and reuse a compatible page envelope if available.

## Authorization and security

Inherit ApiClientAdminPolicy on both actions, requiring a Superadmin bearer principal. Do not call the POST proof helper on GET. Move AdminWritePolicy explicitly to each POST and apply AdminReadPolicy to each GET, following existing administrative reads. Preserve shared per-actor quotas and verify effective endpoint metadata. Leave policy definitions, Identity services, API-key authentication and validator unchanged.

Set Cache-Control to no-store for these GETs, including early failures via narrowly scoped response handling in API Program.cs before authorization. Preserve existing challenges, forbidden responses and limiter JSON with Retry-After. Missing, expired or API-key-only credentials receive 401, ordinary bearer users 403 and throttled requests 429. Never select key hashes or serialize entities, proofs, credentials, contact details or mutation responses.

## Public contract and behavior

Both GETs accept no body. Return JSON 200 with exactly `data`, `totalCount`, `pageNumber`, `pageSize`. Default omitted integer pageNumber to 1 and pageSize to 20. Reject malformed values, pageNumber below 1 or size outside 1 through 100 with 400 and a message object. Handle binding locally to avoid changing other endpoints. Count filtered rows before paging. Compute offsets in 64 bits and return an empty array with actual count and requested paging when beyond the end.

* `GET /api/apiclient` includes active and inactive clients. Trim search, reject more than 128 characters with 400 and ignore empty search. Use parameterized SQL Server LIKE with explicit case-insensitive comparison and escape the escape character, %, _ and opening bracket. Match a literal substring in ClientName or ClientId. Order by ClientName then database Id ascending. Project only `id` (GUID), `clientId` (display), `clientName`, `isActive`, `permissions` (PermissionCode strings, empty array if none) and `rateLimitPerMinute`.
* `GET /api/apiclient/{apiClientId:guid}/keys` returns 404 for a route mismatch or absent client. Check existence by database GUID including inactive clients. Scope count and rows to that GUID. Existing clients without keys return an empty page. Order by CreatedAt descending then Id ascending. Return only `id`, `keyName`, stored `keyPrefix`, `expiresAt` (UTC ISO or null) and `status`. Use one TimeProvider UTC instant per request. Revoked takes precedence when RevokedAt is present or the key is inactive, then Expired when expiry is at or before now, otherwise Active. Client inactivity independently blocks authentication.

## Persistence, assumptions and risks

Use AsNoTracking and server-side projection with cancellation. No SaveChanges, audit writes, usage updates, explicit transaction, schema change, migration, dependency or production configuration change. Separate count and page reads may observe concurrent changes. Substring searches may scan clients.

The service sets IsActive false and RevokedAt together on revocation and deactivation. Treating an inactive key without a timestamp as revoked follows the validator's rejection rule. Interpret SQL timestamps without Kind as UTC in line with existing comparisons. Apply the search limit after trimming. These are proposed interpretations for approval. No unresolved blockers.

## Tests and documentation

* Add SQL Server LocalDB service tests in ahis.template.test for both search fields, mixed case, whitespace, wildcards, length boundaries, duplicate names and timestamps, permissions, zero results, large offsets and page counts. Exercise issue, revoke, deactivation, cross-client isolation, missing and keyless clients, nullable expiry, exact clock boundaries and revoked precedence. Verify reads leave persistent state unchanged.
* Extend IdentityPolicyTest and rate-limit coverage for both routes, successful proof-free reads, denied credentials, invalid GUIDs and paging, no-store, shared read throttling and Retry-After. Assert exact serialized property sets and safe values. Verify all POST proof and quota protections remain effective.
* Update docs/architecture/endpoint-matrix.md with both GETs and recheck all POST rows. Update rate-limits.md, authentication-authorization.md, docs/modules/api-client-authentication.md and the feature AGENTS.md to distinguish reads from mutations. Review root guidance for consistency.
* After both actions exist remove the pending list, warning and filter in ../ahis-template-web/tests/proxy.test.ts and compare all routes directly. Both API routes must be deployed before portal rollout.

## Verification after approval

Run from the API root and report matrix review and test results separately.

```powershell
dotnet restore .\AhisApiTemplate.sln
dotnet build .\AhisApiTemplate.sln --no-restore
dotnet test .\AhisApiTemplate.sln --no-build --no-restore --filter "FullyQualifiedName~EndpointMatrixTest|FullyQualifiedName~ApiClient|FullyQualifiedName~IdentityPolicyTest|FullyQualifiedName~RateLimitTests"
npm --prefix ../ahis-template-web test -- tests/proxy.test.ts
dotnet test .\AhisApiTemplate.sln --no-build --no-restore
```