# API rate limits

The host reads positive integer requests per minute from the RateLimits section at startup. Set these in appsettings.Development.json for Development, appsettings.Production.json for Production or environment variables such as RateLimits__AdminRead. Restart the API to apply changes. The settings files are ignored by Git. ApiRateLimits.cs supplies the defaults below when a key is absent. Base appsettings.json values apply to every environment unless overridden.

| Key | Development | Other environments | Shared by |
| --- | ---: | ---: | --- |
| AdminRead | 120 | 5 | API client and key listings, directory search, profile, security-state, role and permission GETs per actor |
| AdminWrite | 30 | 5 | Identity and API client mutations per actor |
| AuditRead | 60 | 5 | Both audit queries per actor |
| AccountSecurity | 10 | 5 | Security summary, sessions, re-authentication and protected account operations per actor |
| CountryRead | 120 | 10 | Country GETs per human user |
| CountryWrite | 30 | 10 | Country writes per human user |
| AnonymousAuth | 10 | 5 | Login, verification, registration, confirmation and password setup per IP |
| Recovery | 5 | 5 | Password and account recovery per IP |
| Refresh | 10 | 10 | Refresh and logout per IP |
| Passkey | 5 | 5 | Passkey operations per IP and user or anonymous identity |

Each row has its own quota. Splitting the former shared quota increases aggregate capacity even where individual limits remain unchanged. A privileged write can also require a separate re-authentication request. PUT /api/account/profile-photo shares AccountSecurity. GET /api/account/profile-photo, me and update-profile have no endpoint rate-limit policy. API-key Country requests share the provisioned client quota across all keys and verbs, independent of human limits.

Country uses four 15-second sliding segments. All other windows are fixed at one minute. Each API process maintains its own counters and queues no requests. IP-based quotas may be shared behind a BFF. A rejected request returns HTTP 429 with the existing JSON message and Retry-After in whole seconds. The delay is the limiter estimate rounded up, or 60 seconds if unavailable. Avoid automatically replaying mutations.
