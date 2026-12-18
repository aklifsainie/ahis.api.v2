# Upload a private profile photo across AHIS API and Web

**Ready for approval** · ready_for_approval · Revision 1 · 2026-12-17

The requested outcome is an integrated profile photo upload. Approval covers the proposed API and web changes below, including generating an Identity migration. Applying it, deploying, pushing and committing are separate actions.

## Evidence and ownership

AccountController.UpdateProfile dispatches through the custom mediator to AccountFeatures and IAccountService. AccountService updates Identity profile fields and configuration state. Keep photo writes independent so they cannot mark setup complete, change security stamps or revoke sessions. IdentityContext owns ApplicationUser. No image field was found.

In ahis-template-web, the Profile page and Shell load account/me separately. Shell renders an initial. The catch-all API proxy reads text and sends JSON. src/lib/api.ts handles renewal and unwraps data. Keep account/me and the existing text form unchanged.

## Proposed contract and safeguards

Use the same path through the web proxy and directly on the API. Require an authenticated user bearer for both actions. Resolve only the current eligible user from trusted claims. Accept no target ID, URL or filename. Deny anonymous, API-key-only and inactive or deleted accounts. Return private, no-store responses.

- GET /api/account/profile-photo returns 200 with data containing photoBase64 (null when absent, otherwise a JPEG string without a data URL prefix).
- PUT /api/account/profile-photo accepts application/json with one imageBase64 string containing standard Base64 of JPEG or PNG bytes. Return 200 with the same data shape as GET, containing the saved image. Apply AuthenticatedSecurityPolicy to writes. Preserve 429 and Retry-After.
- Limit decoded input to 2 MiB and the JSON request to 3 MiB. Bound the request before buffering at both layers including chunked requests. Use 413 for excess size, 415 for wrong transport type, 400 with field errors for malformed data or invalid images, 401/403 for access failures and sanitized server errors. JSON adds about one third in transfer size but retains the existing session and retry flow.
- Add a maintained compatible SkiaSharp release and matching runtime assets for supported hosts in Identity. Verify package advisories and runtime support before use. Inspect format and dimensions before full decode. Allow only complete single-frame JPEG and PNG up to 4096 per side and 12 megapixels. Reject invalid or truncated images. Bound simultaneous decoding. Apply orientation, center-crop, scale to 256 by 256, flatten transparency on white and encode a fresh JPEG without metadata. Cap output at 256 KiB. Never persist originals or log bodies, image bytes or credentials.

## Implementation and storage

1. In API Controllers/v1/AccountController.cs add actions, AccountFeatures query and command handlers, response DTO and validation. Delegate through IAccountService and AccountService to an isolated image processor. Use cancellation where supported. Keep image processing outside database transactions.
2. Add an optional one-to-one UserProfilePhoto table in IdentityContext with user ID as primary and foreign key, cascade on hard delete, bounded JPEG payload enforced in service and a UTC update time. Generate and inspect the Identity migration and snapshot. Existing users need no backfill. Use an atomic insert or replacement, handling concurrent first writes without duplicate rows. Last successful write wins. Failed validation or persistence preserves the old image. Soft deletion denies reads and retains the row under the account lifecycle. Identity writes do not rely on the application audit interceptor. Record only actor, operation and outcome in existing structured logging.
3. In web src/lib/server/routes.ts allow only the two specified pairs. In src/app/api/[...path]/route.ts enforce the photo limits and media type before reading text. Preserve existing origin checks, server-only credentials, renewal and error filtering. Read installed Next.js route guidance first.
4. Add a shared dashboard photo provider in src/components/shell.tsx and a photo control in src/app/(dashboard)/profile/page.tsx with styles in src/app/globals.css. Fetch once per signed-in shell, retain initial fallback, and discard stale loads after upload or sign-out. Use an accessible file input, size/type feedback, local preview, cancel and explicit upload with progress state. Disable duplicate submissions. Update both views from the saved response immediately. Keep the previous image on failure, announce errors and clear temporary preview resources. Never put images in browser storage. Reload from API on next visit.

## Acceptance and verification

- Extend AccountFeature and RateLimitTests with valid formats, orientation, stripped metadata, malformed and oversized input, anonymous access, user isolation, throttling, replacement, concurrent writes, persistence failure and unchanged profile/security state.
- Extend tests/proxy.test.ts, tests/api.test.ts and scripts/smoke.mjs for route restrictions, origin denial, bounded bodies, refresh retry, fallback, preview/cancel, replacement, error recovery and reload. Verify real API and web together with two isolated test accounts against an authorized migrated test database. A mocked smoke run alone does not establish integration.
- Run dotnet restore AhisApiTemplate.sln, dotnet build AhisApiTemplate.sln --no-restore and dotnet test AhisApiTemplate.sln --no-build --no-restore. In web run npm run lint, npm run typecheck, npm test, npm run build and npm run smoke. Report unavailable checks.
- Update Account module, API contract and rate-limit docs, web README and endpoint inventory. Sequence schema availability before API and API before web. Roll back web then API, retaining the table to preserve photos.

## Assumptions and operational risks

Private self-service upload and replacement only. No public URLs, admin editing, photo removal or interactive cropping. Database backups include normalized photos. Monitor storage and decoder memory. Revisit approval if the dependency, persistence model or contract must change. The web checkout is present but missing from the local Ideaverse registry. Reconcile its verified mapping before automated web handoff.