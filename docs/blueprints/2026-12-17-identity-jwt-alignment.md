# Align Identity JWT validation dependencies

**Ready for approval** · 2026-12-17

## Evidence and scope

The restored test graph combines System.IdentityModel.Tokens.Jwt 7.1.2 with Microsoft.IdentityModel.Tokens and JsonWebTokens 8.2.0. AccountSecurityProofService issues a step-up proof that fails its own validation in AccountSecurityProofServiceTest with an eligible user. Seven focused HTTP and concurrency cases also failed. Mixed versions are a suspected cause.

## Change

Pin System.IdentityModel.Tokens.Jwt at 8.2.0 in ahis.template.identity.csproj alongside JsonWebTokens. Identity owns proof generation and validation. Preserve issuer, audience, lifetime, signing, actor, session and security version checks. Scope excludes any changes to endpoint contracts, policies, stored data, migrations, audit, configuration or deployment.

## Verification and rollback

Restore AhisApiTemplate.sln and inspect the resolved graph. Run the proof test, IdentityPolicyTest and IdentityConcurrencyTest with disposable LocalDB, then build and test the solution. Require valid proofs to succeed and wrong-user proofs to fail. Check bearer permission results and the final Superadmin invariant. A runtime token parsing change could reject existing tokens. Revert the package pin and restore if incompatible. Record results in the security runbook and investigate residual failures separately.
