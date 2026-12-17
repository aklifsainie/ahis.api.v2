# Clear recovery codes during administrative MFA reset

**Ready for approval** · 2026-12-17

The LocalDB regression AdminCredentialChangesRevokeTargetSessions fails with two outstanding recovery codes. AccountService.ResetAdminUserMfaAsync currently checks the count without clearing it. The October controls plan requires invalidation.

Inside the existing Identity transaction after a successful key reset, use UserManager.GenerateNewTwoFactorRecoveryCodesAsync(target, 0) as in ResetAuthenticatorAsync. Require a successful result and zero remaining codes before proceeding. Fail and roll back on any error. Keep the current Superadmin, step-up, target eligibility, session invalidation, audit and notification path. No new endpoint, schema, dependency or deployment is needed.

Run the regression against disposable LocalDB to verify disabled MFA, zero codes and revoked sessions. Run the focused policy and concurrency tests, then build and test the solution. Record evidence in the runbook. Reverting the fix restores the failure for accounts with outstanding codes. Removed codes cannot be recovered and users must set up MFA again.
