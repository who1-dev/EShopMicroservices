# ADR 001: Browser authentication through a BFF in the API gateway

- **Status:** Accepted, implemented (gateway: `5f3119b`, `cb30fa7`; storefront: `44b009e`; tests: `22222c8`)
- **Date:** 2026-12-02
- **Deciders:** project owner

## Context

The Angular storefront needs users to log in, and the backend services (Catalog, Basket, Ordering)
need to know who is calling them and with which roles. Users and passwords live in Keycloak
(OpenID Connect). Later deployments must also work with Azure Entra ID and AWS Cognito.

Each service already validates JWT access tokens itself (`BuildingBlocks.Authentication`) and takes
the user id from the token, never from the request body or URL. The open question was **how the
browser gets authenticated and how a token reaches the services**.

Forces:

- An access token stored where JavaScript can read it can be stolen by a single XSS bug, and then
  replayed from anywhere until it expires. Bearer tokens are not bound to the browser that got them.
- The login should happen on the identity provider's own page, so MFA, SSO, brute-force
  protection and password policies come from the provider, not from this app.
- The services should not change: they keep validating bearer tokens.
- Switching identity provider should be a configuration change.
- It is a small team / single developer: whatever is chosen has to be simple to run.

## Options considered

### Option 0: Resource Owner Password grant (`grant_type=password`)

The SPA (or a `POST /login` endpoint on the gateway) sends the username and password to Keycloak.

- The app sees the raw password, and the provider's login page is skipped: no MFA, SSO or
  lockout screens.
- The grant is removed in OAuth 2.1 and discouraged by the OAuth security BCP.
- Moving it behind a gateway endpoint is the same grant with the password passing through one more
  server.

**Rejected.** It was only ever used for early API testing.

### Option A: The SPA is a public OIDC client (Authorization Code + PKCE)

Login is done properly on Keycloak's page, but the access and refresh tokens end up in browser
JavaScript memory or storage.

- XSS → token theft. Content Security Policy and Angular's escaping reduce XSS, but one bug in any
  dependency is enough.
- A public client has no secret, so refresh tokens in the browser need extra protection
  (rotation, short lifetimes).
- CORS has to be configured between the SPA origin and every API.

**Rejected** for this app, which handles orders and customer data.

### Option B: Backend-for-Frontend (BFF) in the YARP gateway (**chosen**)

The gateway is a **confidential** OIDC client (`storefront-bff`, with a client secret).

1. The browser navigates to `/bff/login`. The gateway redirects to Keycloak (Authorization Code + PKCE).
2. Keycloak redirects back to `/signin-oidc` with a code. The gateway exchanges it server to
   server, using its client secret.
3. The tokens are stored inside an **encrypted, HttpOnly, `SameSite=Strict` cookie**
   (`eshop.session`). JavaScript never sees a token.
4. On each API call, the gateway decrypts the cookie and forwards the call with
   `Authorization: Bearer <access token>`. The services are unchanged.

### Option C: A separate authentication microservice

**Rejected for now.** The expensive work (passwords, token signing, sessions) is already
Keycloak's, which is its own service. The BFF's work is cheap and stateless (the session is the
cookie; Data Protection keys are shared in Redis), so it scales out with the gateway. A separate
service would add a network hop without adding capacity. Revisit when a second kind of client
(admin app, mobile app) needs its own BFF.

## Decision

Use **Option B**: the BFF pattern, implemented in the existing YARP gateway with ASP.NET Core's
cookie and OpenID Connect handlers. The IETF draft *OAuth 2.0 for Browser-Based Applications*
describes this as the most secure of its browser architectures.

## Consequences

### Good

- **No tokens in the browser.** An XSS bug can still make requests while the page is open, but it
  can't steal a token to replay later from somewhere else.
- **Login on the provider's page,** so MFA, SSO and brute-force detection (enabled in the realm) apply.
- **Services unchanged:** they still validate JWTs (issuer, audience, signature, lifetime) and take the
  user from the token.
- **One origin:** the browser only talks to the gateway (through the Angular dev proxy locally), so
  there is no CORS to configure.
- **Provider-agnostic:** `Bff:Provider` and `Authentication:Provider` select Keycloak, Entra ID or
  Cognito; the claim normalizers map each provider's claims to `eshop.sub` / `eshop.name` / `eshop.role`.

### Costs, and how each one is paid

Cookies are sent automatically, which brings back risks that bearer tokens didn't have.

| New risk | Mitigation | Proven by |
|---|---|---|
| CSRF | `SameSite=Strict` cookie, plus a required `X-CSRF: 1` header on every API route. A cross-site page can't add a custom header without a CORS preflight, and the gateway has no CORS policy. | `CsrfTests` |
| Open redirect through `/bff/login?returnUrl=` | Only local paths (`/x`) are accepted; `//host`, `/\host` and absolute URLs fall back to `/`. | `LoginTests` |
| Logout CSRF (`<img src="/bff/logout">`) | Logout requires the session's own random `bff_sid`, which another site can't know. | `LogoutTests` |
| Access tokens expire every 5 minutes | Silent refresh in the cookie's `OnValidatePrincipal`, 60 seconds before expiry. | Manual (B10) |
| A gateway restart or a second instance can't read existing cookies | Data Protection keys are stored in Redis. | Manual (B10) |
| An API call without a session gets a 302 to an HTML login page | `OnRedirectToLogin` / `OnRedirectToAccessDenied` return 401 / 403. | `AuthorizationTests` |
| Login brute force | `login` rate-limit policy (10 per minute per IP) plus Keycloak brute-force detection. | `LoginRateLimitTests` |

### Other trade-offs accepted

- **The gateway holds a client secret.** It's kept out of git (`src/.env` in Docker,
  `dotnet user-secrets` locally) and moves to Key Vault / Secrets Manager in the cloud.
- **The gateway is now security-critical code.** Pipeline order matters
  (authentication → rate limiter → CSRF check → authorization → proxy). The integration tests
  exist mainly to protect that order.
- **Hand-written BFF instead of Duende.BFF.** Duende.BFF is the production-grade library, but it
  needs a commercial licence for most commercial use. The hand-written version is about 250 lines
  and taught the mechanics, which was a goal of the project.
- **Session lifetime:** the cookie slides for up to 8 hours, but it is rejected as soon as a
  refresh fails (Keycloak session ended or revoked).

## Related

- `src/ApiGateways/YarpApiGateway/Bff/`: `BffAuthenticationExtensions.cs`, `BffEndpoints.cs`, `TokenRefresh.cs`
- `src/ApiGateways/YarpApiGateway/Program.cs`: token forwarding, CSRF check, rate limits
- `src/Tests/YarpApiGateway.Tests/`: integration tests for the mitigations above
