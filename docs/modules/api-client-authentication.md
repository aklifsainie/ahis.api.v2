# API-client Authentication Module

## Ownership and flow

The module owns API clients, generated API keys, permission claims, validation, revocation, rotation, and deactivation. Administration follows `ApiClientController -> IApiClientService -> ApplicationDbContext`. Runtime authentication follows `X-API-Key -> ApiKeyAuthenticationHandler -> IApiKeyValidator -> ApplicationDbContext -> claims principal`.

## Observed behavior

- Raw keys are returned only at creation; storage uses a SHA-256 hash and non-secret prefix.
- Client IDs and permissions are normalized; permissions are deduplicated and unique per client.
- Validation requires an active, non-revoked, unexpired key and active client, and fails generically.
- Client deactivation revokes active keys; repeat key revocation is idempotent.

## Directory reads

GET /api/apiclient lists active and inactive clients by name then GUID. Optional search matches literal substrings of name or client ID ignoring case, with a 128-character limit after trimming. GET /api/apiclient/{apiClientId:guid}/keys uses the database GUID and returns newest keys first, then GUID ascending. Missing clients return 404. Revoked takes precedence over Expired (expiry at or before server UTC now), then Active. Client inactivity independently prevents authentication.

Both reads use AdminReadPolicy and no-store. Responses contain data, totalCount, pageNumber (default 1) and pageSize (default 20, maximum 100). Pages beyond the end are empty. Key metadata exposes only id, keyName, keyPrefix, expiresAt and status.

## Authorization, auditing, and rate limits

API-client administration requires a bearer-authenticated `Superadmin`. API keys cannot administer clients. Mutations additionally verify current membership and an actor-bound `X-Step-Up-Proof` and write redacted `AuditLog` rows in the same application transaction. The direct controller-service path remains a local variation, not the default pattern.

Country traffic uses the client's persisted `RateLimitPerMinute` as a per-instance, per-client sliding-window quota shared by that client's keys. Invalid stored limits fail key authentication. `LastUsedAt` is best-effort telemetry, updated at most once per minute, and a tracking write failure does not reject a valid key. IdentityPolicyTest covers HTTP denial for anonymous users, ordinary bearer users and API keys on both reads and all four mutations. The host uses a test API-key validator.

These are observed implementation facts. See the local `AGENTS.md` and [security guidance](../architecture/authentication-authorization.md).
