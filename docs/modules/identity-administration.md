# Identity Administration Module

## Ownership and boundaries

Identity Administration owns the human role catalog, custom-role lifecycle, permitted human-role claims, direct user-role assignment, and the one-time first-Superadmin bootstrap. Its Application entry point is `Features/IdentityRoleManagementFeatures`; its state and service boundary are in `ahis.template.identity`. It does not own API-client permissions, which remain separate API-key claims.

## Representative flows

Administrative controllers dispatch custom mediator requests to `IdentityRoleManagementHandler`, which delegates role, permission, and membership work to `IIdentityRoleManagementService`. That service uses `RoleManager`, `UserManager`, and `IdentityContext`; it owns protected-role checks, validation against `HumanPermissionCatalog`, optimistic concurrency, transactions, and invalidation of affected users' token/session state. The handler records best-effort redacted audit events only after material successful changes.

At API startup, `IIdentityRoleBootstrapService` ensures `Superadmin` exists and may assign the first Superadmin only when its configured target and durable bootstrap state pass the service's checks. The bootstrap state belongs to `IdentityContext`; its migration must be generated and applied through the approved migration/deployment process, never as routine verification.

## Observed implementation invariants

- Role, permission and security-state reads use bearer-only Superadmin policies and a separate admin read rate limit. Role, permission, and user-role mutations additionally require the admin write rate limit and a current actor-bound `X-Step-Up-Proof`.
- Only `Superadmin` is protected. `User` is a custom role. Startup leaves it absent after a rename or deletion. Permission changes are restricted to the server-owned human permission catalog; API-client permission values are not interchangeable.
- Role rename and permission replacement use ETags. Material permission or membership changes invalidate affected users' credential/session state; no-op changes do not.
- Role-management mutations reject or fail according to the Identity service's current authorization, restriction, protected-role, and concurrency checks. These are observed implementation facts, not owner-confirmed product requirements.
- User-role replacement acquires the transaction-owned SQL Server `sp_getapplock` resource `ahis:effective-superadmin` before reading target membership or the effective-admin count. It rechecks the actor's current eligible Superadmin membership after acquiring the lock and refuses removal of the final effective Superadmin.
- Administrative `disable` and `enable` dispatch through the custom mediator to `IAccountService`. Both require the bearer Superadmin policy, admin write rate limit, and actor-bound step-up proof. Disable writes an `AdministrativeSecurityHold`; enable closes only that hold. Both invalidate target security/session state within the transaction and make fixed-action best-effort audit and generic notification attempts after commit.
- Administrative disable and self-deactivation share the effective-Superadmin application lock with direct role replacement. SQL Server is required for this cross-writer coordination; lock acquisition failure fails closed.

## Required inspection and tests

Read the local `AGENTS.md`, `AdminIdentityController`, `AdminIdentityRolesController`, `AdminIdentityPermissionsController`, `IdentityRoleManagementRequests.cs`, `IdentityRoleManagementService`, `IdentityRoleBootstrapService`, `HumanPermissionCatalog`, `Program.cs`, `IdentityContext`, and the relevant migration/snapshot before planning a change.

`IdentityRoleManagementHandlerTest`, `IdentityRoleManagementServiceTest`, `IdentityPolicyTest`, and `IdentityConcurrencyTest` are representative coverage. The latter service/policy/concurrency paths use SQL Server LocalDB; follow the [testing strategy](../architecture/testing-strategy.md) and report unavailable prerequisites rather than substituting a database update.

## User directory

Bearer Superadmins and human role holders with `users.directory.read` can search and open any non-deleted account, including inactive or disabled accounts. DirectoryQueryHandler delegates both reads to IdentityRoleManagementService. Responses use no-store and share the admin read limit.

- GET `/api/admin/identity/users?loginName=alex&pageNumber=1&pageSize=20` matches a literal normalized login substring (1–256 characters after trimming). Results sort by normalized login then ID. Page numbers start at 1 and size defaults to 20 with a maximum of 20. The response contains data, totalCount before paging, pageNumber and pageSize. Each card contains userId, username, email and photoBase64 (raw 96 × 96 JPEG up to 32 KiB or null).
- GET `/api/admin/identity/users/{userId}` returns data containing userId, displayName, phoneNumber, emailConfirmed and phoneNumberConfirmed. Missing and deleted accounts both return 404.
