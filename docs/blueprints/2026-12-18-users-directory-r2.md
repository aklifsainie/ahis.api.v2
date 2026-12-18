# Administrator user directory

**Ready for approval** · ready_for_approval · Revision 2 · 2026-12-18

## Outcome and evidence

Implement the two reads in ../ahis-template-web/docs/users-api-request.md. The portal searches by login and opens a profile by stable ID. AdminIdentityController currently exposes security state and roles by ID. The web proxy parity test adds both missing routes to expected results. AdminIdentityRolesController.Get and GetUserRolesQuery demonstrate paging and user lookup through the custom mediator.

## Confirmed API owner decisions

1. Both endpoints allow bearer-authenticated Superadmins automatically and other bearer users granted the human permission users.directory.read. Either condition suffices. Directory access alone confers no role, security or write authority.
2. Both endpoints cover all non-deleted accounts globally, including self, Superadmins, inactive and administratively disabled users. Apply IsDeleted == false before counting, paging and direct lookup.
3. Only the card and detail fields listed below are approved, including email, thumbnail, phone number and confirmation flags. Do not expose additional profile fields or timestamps.

## Ownership and proposed flow

Identity administration owns both reads. Add GET actions to ahis.template.api/Controllers/v1/AdminIdentityController.cs. Dispatch two queries with RequestAborted through IMediator to handlers in Application Features/IdentityRoleManagementFeatures. Map dedicated Identity DTOs to explicit response models. Extend IIdentityRoleManagementService and IdentityRoleManagementService alongside GetUserRolesAsync and role user paging. Keep EF, Identity normalization and photo processing inside Identity. Preserve cancellation throughout.

## Contract and requested behavior

- GET /api/admin/identity/users requires loginName trimmed to 1–256 characters. Default pageNumber to 1 and pageSize to 20. Reject nonpositive values, sizes over 20 and malformed input. Normalize with Identity and match a literal substring of NormalizedUserName. Verify SQL translation for %, _, brackets and punctuation.
- Apply one shared visibility predicate before matching, counting and lookup. Order by NormalizedUserName then Id. Compute offsets in wide arithmetic and return an empty page for offsets beyond the count. Return 200 with top-level data array, totalCount, pageNumber and pageSize even for empty results. Each card contains userId, username, nullable email and nullable photoBase64.
- GET /api/admin/identity/users/{userId} returns 200 with data containing only userId, displayName (join nonblank FirstName and LastName), phoneNumber, emailConfirmed and phoneNumberConfirmed. Missing values are null. Exclude birth date, credentials, hashes, stamps, tokens, MFA material, recovery codes and image bytes.
- Preserve existing error handling for 400 invalid input, 401 missing or expired bearer, 403 insufficient authority, identical 404 for absent and invisible profiles, and 429 throttling. Ensure no-store including early failures.

## Authorization and persistence

Program.cs currently binds admin reads to Superadmin. HumanPermissionCatalog only defines Country permissions. Add the human permission there and a dedicated bearer policy in Program.cs for these actions only. Verify role claim issuance and catalog consumers. Reject API keys. Apply AdminReadPolicy to both. Leave bootstrap, role and security reads, write policies, step-up proof and session handling unchanged.

IdentityContext and its snapshot already map UserProfilePhoto.Jpeg by user ID. Use no-tracking scalar projections. Fetch photos only for visible page IDs in a bounded batch. Use existing SkiaSharp to produce 96 × 96 JPEG thumbnails, reducing quality to fit 32 KiB decoded. Return raw base64 without a prefix or null if missing, invalid or unable to fit. Leave self-service photos unchanged. No schema, migration, new package, write transaction or mutation audit proposed. Assume the existing photo migration is present in the target environment. Avoid logging search terms, contact fields or image data. Review request logging for query exposure.

## Verification and integration

Add directory handler and SQL Server LocalDB service tests plus real-mediator host coverage. Exercise full and partial names, mixed case, punctuation, whitespace, length and paging boundaries, large offsets, stable nonoverlapping pages, filtered totals, invisible IDs, nullable fields, thumbnail decoding and size, and exact JSON allowlists. Verify bearer and permission combinations, expired tokens, API keys, errors, throttling and cache headers. Recheck role and security writes with missing permissions and missing or invalid actor-bound proof. Update docs/modules/identity-administration.md and authorization and rate-limit guides.

Run from the API root with LocalDB available.

~~~powershell
dotnet test ahis.template.test --no-restore --filter "FullyQualifiedName~Directory|FullyQualifiedName~IdentityPolicy|FullyQualifiedName~RateLimit"
dotnet build AhisApiTemplate.sln --no-restore
dotnet test AhisApiTemplate.sln --no-build --no-restore
~~~

Once both routes ship, remove only the pending reads exception from ../ahis-template-web/tests/proxy.test.ts. Run npm test -- tests/proxy.test.ts from that web checkout and confirm controller parity executes without skipping. Verify portal access matches the approved policy. No deployment or migration application included.

## Remaining risks

Substring scans and JPEG processing can be expensive. Check page query count and latency. Concurrent edits may change totals between requests. Stable ordering guarantees consistent pages for unchanged data.
