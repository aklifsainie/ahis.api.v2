# Endpoint authorization matrix

Each row describes one HTTP method and route in the [API controllers](../../ahis.template.api/Controllers). Start with **Who can call** and read the permission column for alternative ways to qualify. Route parameters include their ASP.NET constraints. Development Swagger middleware is outside this controller inventory.

- **Public** means no sign-in required to reach the action. `None` relies on the current absence of a fallback requirement. `AllowAnonymous` explicitly permits anonymous requests. Credentials, challenges, rate limits and business checks can still prevent success.
- **Any bearer** includes users with no roles. `Authorize` uses the default Bearer scheme. `Authorize (Bearer)` selects it explicitly. Other authorization names are policies defined in [Program.cs](../../ahis.template.api/Program.cs). Role checks here are inside policies.
- **Permission** lists exact codes. A dash means no permission grant is evaluated. Human permissions come from assigned roles. A custom role named Administrator has no special access by name. Country accepts either a listed bearer role, a bearer with the listed permission, or an API key with that permission. Bearer takes precedence when both are supplied. Read and write are independent.
- **Step-up** means a current proof bound to the caller, obtained through account re-authentication. Administrative writes use `X-Step-Up-Proof`. Notes highlight selected checks, not every request field or business rule.

## [CountryController](../../ahis.template.api/Controllers/v1/CountryController.cs)

| Method | Route | Authorization | Who can call | Permission | Additional checks or notes |
| --- | --- | --- | --- | --- | --- |
| `GET` | `/api/v1/country` | `CountryReadPolicy` | Bearer Superadmin, or permitted bearer or key | `country.read` | — |
| `GET` | `/api/v1/country/{id:int}` | `CountryReadPolicy` | Bearer Superadmin, or permitted bearer or key | `country.read` | — |
| `POST` | `/api/v1/country` | `CountryWritePolicy` | Bearer Superadmin, or permitted bearer or key | `country.write` | — |
| `PUT` | `/api/v1/country/{id:int}` | `CountryWritePolicy` | Bearer Superadmin, or permitted bearer or key | `country.write` | — |
| `DELETE` | `/api/v1/country/{id:int}` | `CountryWritePolicy` | Bearer Superadmin, or permitted bearer or key | `country.write` | — |

## [AccountController](../../ahis.template.api/Controllers/v1/AccountController.cs)

| Method | Route | Authorization | Who can call | Permission | Additional checks or notes |
| --- | --- | --- | --- | --- | --- |
| `GET` | `/api/Account/profile-photo` | `Authorize (Bearer)` | Any bearer | — | — |
| `PUT` | `/api/Account/profile-photo` | `Authorize (Bearer)` | Any bearer | — | — |
| `POST` | `/api/Account/register` | `None` | Public | — | — |
| `POST` | `/api/Account/recovery/start` | `AllowAnonymous` | Public | — | — |
| `POST` | `/api/Account/recovery/complete` | `AllowAnonymous` | Public | — | — |
| `POST` | `/api/Account/confirm-email` | `None` | Public | — | Email confirmation token |
| `POST` | `/api/Account/set-password` | `None` | Public | — | — |
| `POST` | `/api/Account/update-profile` | `Authorize` | Any bearer | — | — |
| `POST` | `/api/Account/generate-authenticator-setup` | `Authorize` | Any bearer | — | — |
| `POST` | `/api/Account/enable-2fa` | `Authorize` | Any bearer | — | — |
| `POST` | `/api/Account/disable-2fa` | `Authorize` | Any bearer | — | — |
| `POST` | `/api/Account/change-password` | `Authorize` | Any bearer | — | — |
| `POST` | `/api/Account/re-authenticate` | `Authorize` | Any bearer | — | Issues step-up proof |
| `POST` | `/api/Account/sessions/revoke-all` | `Authorize` | Any bearer | — | Step-up |
| `DELETE` | `/api/Account/sessions/{sessionId:guid}` | `Authorize` | Any bearer | — | Step-up for another session |
| `GET` | `/api/Account/sessions` | `Authorize` | Any bearer | — | — |
| `GET` | `/api/Account/security-summary` | `Authorize` | Any bearer | — | — |
| `POST` | `/api/Account/2fa/recovery-codes/regenerate` | `Authorize` | Any bearer | — | Step-up and enabled MFA |
| `POST` | `/api/Account/2fa/reset-authenticator` | `Authorize` | Any bearer | — | Step-up |
| `POST` | `/api/Account/change-email/request` | `Authorize` | Any bearer | — | Step-up |
| `POST` | `/api/Account/change-email/confirm` | `AllowAnonymous` | Public | — | Email change token |
| `POST` | `/api/Account/deactivate` | `Authorize` | Any bearer | — | Step-up |
| `POST` | `/api/Account/resend-confirmation-email` | `None` | Public | — | — |
| `GET` | `/api/Account/me` | `Authorize` | Any bearer | — | — |
| `POST` | `/api/Account/passkeys/registration-options` | `Authorize` | Any bearer | — | — |
| `POST` | `/api/Account/passkeys/registration-complete` | `Authorize` | Any bearer | — | Step-up |
| `GET` | `/api/Account/passkeys` | `Authorize` | Any bearer | — | — |
| `DELETE` | `/api/Account/passkeys/{credentialId:guid}` | `Authorize` | Any bearer | — | Step-up. Last passkey also requires alternative recovery and password or recovery-code verification. |

## [AuthenticationController](../../ahis.template.api/Controllers/v1/AuthenticationController.cs)

| Method | Route | Authorization | Who can call | Permission | Additional checks or notes |
| --- | --- | --- | --- | --- | --- |
| `POST` | `/api/Authentication/passkeys/options` | `AllowAnonymous` | Public | — | — |
| `POST` | `/api/Authentication/passkeys/complete` | `AllowAnonymous` | Public | — | Passkey assertion |
| `POST` | `/api/Authentication/login` | `None` | Public | — | — |
| `POST` | `/api/Authentication/verify-2fa` | `None` | Public | — | Second-factor challenge |
| `POST` | `/api/Authentication/logout` | `None` | Public | — | Uses refresh cookie |
| `POST` | `/api/Authentication/forgot-password` | `None` | Public | — | — |
| `POST` | `/api/Authentication/reset-password` | `None` | Public | — | Reset token |
| `POST` | `/api/Authentication/refresh-token` | `None` | Public | — | Refresh cookie |

## [AdminIdentityController](../../ahis.template.api/Controllers/v1/AdminIdentityController.cs)

| Method | Route | Authorization | Who can call | Permission | Additional checks or notes |
| --- | --- | --- | --- | --- | --- |
| `GET` | `/api/admin/identity/users` | `IdentityDirectoryReadPolicy` | Bearer Superadmin or permitted bearer | `users.directory.read` | — |
| `GET` | `/api/admin/identity/users/{userId}` | `IdentityDirectoryReadPolicy` | Bearer Superadmin or permitted bearer | `users.directory.read` | — |
| `GET` | `/api/admin/identity/users/{userId}/security-state` | `IdentityAdminSecurityReadPolicy` | Bearer Superadmin | — | — |
| `POST` | `/api/admin/identity/users/{userId}/revoke-sessions` | `IdentityAdminSessionRevocationPolicy` | Bearer Superadmin | — | Step-up |
| `POST` | `/api/admin/identity/users/{userId}/unlock` | `IdentityAdminUserUnlockPolicy` | Bearer Superadmin | — | Step-up |
| `POST` | `/api/admin/identity/users/{userId}/disable` | `IdentityAdminUserAccessPolicy` | Bearer Superadmin | — | Step-up |
| `POST` | `/api/admin/identity/users/{userId}/enable` | `IdentityAdminUserAccessPolicy` | Bearer Superadmin | — | Step-up |
| `POST` | `/api/admin/identity/users/{userId}/reset-mfa` | `IdentityAdminUserAccessPolicy` | Bearer Superadmin | — | Step-up |
| `POST` | `/api/admin/identity/users/{userId}/require-password-reset` | `IdentityAdminUserAccessPolicy` | Bearer Superadmin | — | Step-up |
| `GET` | `/api/admin/identity/users/{userId}/roles` | `IdentityRoleReadPolicy` | Bearer Superadmin | — | — |
| `PUT` | `/api/admin/identity/users/{userId}/roles` | `IdentityRoleAssignmentPolicy` | Bearer Superadmin | — | Step-up |

## [AdminIdentityRolesController](../../ahis.template.api/Controllers/v1/AdminIdentityRolesController.cs)

| Method | Route | Authorization | Who can call | Permission | Additional checks or notes |
| --- | --- | --- | --- | --- | --- |
| `GET` | `/api/admin/identity/roles` | `IdentityRoleReadPolicy` | Bearer Superadmin | — | — |
| `GET` | `/api/admin/identity/roles/{roleId}` | `IdentityRoleReadPolicy` | Bearer Superadmin | — | — |
| `GET` | `/api/admin/identity/roles/{roleId}/permissions` | `IdentityRoleReadPolicy` | Bearer Superadmin | — | — |
| `POST` | `/api/admin/identity/roles` | `IdentityRoleManagementPolicy` | Bearer Superadmin | — | Step-up |
| `PUT` | `/api/admin/identity/roles/{roleId}` | `IdentityRoleManagementPolicy` | Bearer Superadmin | — | Step-up and If-Match |
| `DELETE` | `/api/admin/identity/roles/{roleId}` | `IdentityRoleManagementPolicy` | Bearer Superadmin | — | Step-up |
| `PUT` | `/api/admin/identity/roles/{roleId}/permissions` | `IdentityRoleManagementPolicy` | Bearer Superadmin | — | Step-up and If-Match |
| `GET` | `/api/admin/identity/roles/{roleId}/users` | `IdentityRoleReadPolicy` | Bearer Superadmin | — | — |

## [AdminIdentityPermissionsController](../../ahis.template.api/Controllers/v1/AdminIdentityPermissionsController.cs)

| Method | Route | Authorization | Who can call | Permission | Additional checks or notes |
| --- | --- | --- | --- | --- | --- |
| `GET` | `/api/admin/identity/permissions` | `IdentityRoleReadPolicy` | Bearer Superadmin | — | — |

## [ApiClientController](../../ahis.template.api/Controllers/v1/ApiClientController.cs)

| Method | Route | Authorization | Who can call | Permission | Additional checks or notes |
| --- | --- | --- | --- | --- | --- |
| `GET` | `/api/apiclient` | `ApiClientAdminPolicy` | Bearer Superadmin | — | AdminReadPolicy, no-store |
| `GET` | `/api/apiclient/{apiClientId:guid}/keys` | `ApiClientAdminPolicy` | Bearer Superadmin | — | AdminReadPolicy, no-store |
| `POST` | `/api/apiclient` | `ApiClientAdminPolicy` | Bearer Superadmin | — | Step-up |
| `POST` | `/api/apiclient/{apiClientId:guid}/keys` | `ApiClientAdminPolicy` | Bearer Superadmin | — | Step-up |
| `POST` | `/api/apiclient/{apiClientId:guid}/keys/{keyId:guid}/revoke` | `ApiClientAdminPolicy` | Bearer Superadmin | — | Step-up |
| `POST` | `/api/apiclient/{apiClientId:guid}/deactivate` | `ApiClientAdminPolicy` | Bearer Superadmin | — | Step-up |

## [AuditLogController](../../ahis.template.api/Controllers/AuditLogController.cs)

| Method | Route | Authorization | Who can call | Permission | Additional checks or notes |
| --- | --- | --- | --- | --- | --- |
| `GET` | `/api/auditlog` | `AuditReadPolicy` | Bearer Superadmin | — | — |
| `GET` | `/api/auditlog/entity/{entityName}/{entityId}` | `AuditReadPolicy` | Bearer Superadmin | — | — |

## Keeping this matrix current

Follow the [endpoint workflow](endpoint-development-flow.md). Run from the repository root with the source checkout available.

```powershell
dotnet test .\ahis.template.test\ahis.template.test.csproj --filter FullyQualifiedName~EndpointMatrixTest
```

The test compares the first three columns against MVC discovery, including inherited controller requirements. Keep the backticks and one row per method and route. Review caller, permission and proof details manually against policy definitions, the [human permission catalog](../../ahis.template.domain/Security/HumanPermissionCatalog.cs) and services. The test cannot detect changes inside a policy or service. Extend coverage if routing moves outside MVC.
