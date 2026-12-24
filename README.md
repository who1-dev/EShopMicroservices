# EShopMicroservices

An e-commerce backend built as .NET 8 microservices behind a YARP API gateway, with an Angular
storefront. Started from a microservices course and then extended with production-style security:
BFF login with Keycloak, per-service JWT validation, server-side pricing, no card data, rate
limiting, and integration tests for the security rules.

## Architecture

```mermaid
flowchart TB
    browser["Browser<br/>Angular storefront"]

    subgraph gateway["YARP API gateway = BFF"]
        bff["/bff/login · /bff/user · /bff/logout"]
        proxy["/catalog-service · /basket-service · /ordering-service"]
    end

    keycloak["Keycloak<br/>identity provider"]
    redis[("Redis<br/>basket cache +<br/>Data Protection keys")]

    catalog["Catalog.API"]
    basket["Basket.API"]
    discount["Discount.Grpc"]
    ordering["Ordering.API"]

    catalogdb[("PostgreSQL<br/>CatalogDb · Marten")]
    basketdb[("PostgreSQL<br/>BasketDb · Marten")]
    discountdb[("SQLite<br/>DiscountDb")]
    orderdb[("SQL Server<br/>OrderDb · EF Core")]
    rabbit{{"RabbitMQ<br/>MassTransit"}}

    browser -- "HttpOnly session cookie + X-CSRF: 1<br/>(never a token)" --> gateway
    bff -- "OIDC code flow + PKCE<br/>(confidential client)" --> keycloak
    gateway -. "session keys" .-> redis
    proxy -- "Bearer access token" --> catalog & basket & ordering

    catalog --> catalogdb
    basket --> basketdb
    basket -. cache .-> redis
    basket -- "prices (HTTP)" --> catalog
    basket -- "discounts (gRPC)" --> discount
    discount --> discountdb
    basket -- "BasketCheckoutEvent" --> rabbit
    rabbit --> ordering
    ordering --> orderdb
```

| Service | Responsibility | Tech |
|---|---|---|
| **YarpApiGateway** | Single entry point; BFF login/logout, token forwarding, CSRF check, rate limiting | YARP, ASP.NET Core cookie + OpenID Connect |
| **Catalog.API** | Products. Public reads, admin-only writes | Minimal APIs (Carter), CQRS (MediatR), Marten on PostgreSQL |
| **Basket.API** | The customer's basket, priced live; checkout | Marten + Redis cache, HTTP client to Catalog (with resilience), gRPC client to Discount |
| **Discount.Grpc** | Coupons by product id | gRPC, EF Core on SQLite |
| **Ordering.API** | Orders. Created from the checkout event; customers see their own | Clean Architecture / DDD, EF Core on SQL Server, MassTransit consumer |
| **BuildingBlocks** | Shared code: CQRS behaviours, exception handling, JWT authentication + claim normalizers, messaging contracts, OpenTelemetry setup | |
| **Keycloak** | Users, passwords, MFA, token signing | OpenID Connect |
| **Aspire dashboard** | Traces, metrics and logs from every service (local development) | OpenTelemetry (OTLP) |

## How login works

The storefront uses the **Backend-for-Frontend (BFF)** pattern: the gateway logs the user in with
Keycloak and keeps the tokens server-side. The browser only ever holds an encrypted HttpOnly cookie.

```
1. Browser ──GET /bff/login──────────────────► Gateway ──302──► Keycloak login page
2. User logs in at Keycloak ──302 + code──────► Gateway /signin-oidc
3. Gateway ──code + client secret (server to server)──► Keycloak ──► id, access, refresh tokens
4. Gateway ──Set-Cookie: eshop.session (HttpOnly, SameSite=Strict, encrypted)──► Browser
5. Browser ──GET /basket-service/basket + cookie + X-CSRF: 1──► Gateway
6. Gateway ──GET /basket + Authorization: Bearer <access token>──► Basket.API (validates the JWT)
```

Each service still validates the JWT itself (issuer, audience, signature, lifetime) and takes the
user from the token, so a service stays safe even if a request reaches it without going through the gateway.
Why this design was chosen over tokens in the SPA or the password grant:
[ADR 001](docs/adr/001-bff-authentication.md).

The same code runs with **Keycloak, Azure Entra ID or AWS Cognito**. The provider is a
configuration setting (`Bff:Provider`, `Authentication:Provider`), and the claim normalizers map
each provider's claims to the same user id, name and roles.

## Threat model

| Threat | What stops it | Where | Proven by |
|---|---|---|---|
| **Token theft through XSS** | No token ever reaches the browser. The session is an `HttpOnly` cookie, and the tokens inside it are encrypted with ASP.NET Core Data Protection. XSS can still act while the page is open, but can't take a token away to replay it. | Gateway BFF | Manual: DevTools never shows a token |
| **CSRF** | Session cookie is `SameSite=Strict`, **and** every API route requires an `X-CSRF: 1` header. A cross-site page can't add a custom header without a CORS preflight, and the gateway has no CORS policy. | Gateway `Program.cs` | `CsrfTests` |
| **Open redirect** (`/bff/login?returnUrl=https://evil.com`) | Only local paths are accepted; `//host`, `/\host` and absolute URLs fall back to `/`. | `BffEndpoints.cs` | `LoginTests` |
| **Logout CSRF** (`<img src="/bff/logout">`) | Logout requires the session's own random `bff_sid` in the URL. | `BffEndpoints.cs` | `LogoutTests` |
| **IDOR** (reading or changing another user's data) | The user id always comes from the validated token (`/basket`, `/orders/me`), never from the URL or body. | Basket, Ordering | Manual (roadmap Stages 0 and 2) |
| **Privilege escalation** | Catalog writes and order management require the `admin` role; customers get 403. | Catalog, Ordering | `ProductWriteAuthorizationTests` |
| **Unauthenticated access** | `basket` and `ordering` routes require a session at the gateway (401, not a redirect), and every service validates the JWT again. | Gateway + services | `AuthorizationTests` |
| **Price tampering** | The client sends only product id, quantity and colour. Prices come from Catalog and Discount, recomputed at checkout; if the total changed since the customer saw it → **409**. | Basket | Manual (roadmap Stage 2.6) |
| **Card data exposure** | The system never collects card data: checkout sends a payment method only, and the order gets a server-generated `SIM-` reference. Nothing card-related is queued, stored or returned. | Basket, Ordering | Manual (roadmap Stage 2.5) |
| **Login brute force** | `login` rate-limit policy (10 per minute per IP) plus Keycloak brute-force detection (account lockout). | Gateway + Keycloak | `LoginRateLimitTests`; lockout tested manually |
| **Abusive traffic / scraping** | Per-user rate limit (100 requests per minute per user, or per IP when anonymous). Partitioned, so one client can't use up everyone's quota. | Gateway | Manual |
| **Secrets in source control** | Passwords and the BFF client secret come from `src/.env` (git-ignored) or `dotnet user-secrets`; Compose fails fast when one is missing. Published ports bind to `127.0.0.1` only. | Compose, config | `git grep` check |

**Known limits.** Rate limiting is not DDoS protection: volumetric attacks must be stopped in front
of the app (Azure Front Door, Cloudflare, AWS Shield). The admin-only `POST /orders` trusts the
prices in its body. That's an accepted risk: it's admin-only and unused by the storefront, and
manual pricing is a real admin feature.

## Running locally

**Prerequisites:** Docker Desktop, the .NET 8 SDK (for the tests and running services outside
Docker), and Node.js + npm (for the storefront).

**1. Secrets.** Copy the example file. Its values match the demo realm, so it works as is for local development:

```bash
cd src
cp .env.example .env
```

**2. Backend.** Start everything (databases, RabbitMQ, Redis, Keycloak, the services and the gateway):

```bash
docker compose up -d --build
```

Keycloak imports the `eshop` realm from `src/keycloak/eshop-realm.json` on first start, including
the `storefront-bff` client and the demo users.

**3. Storefront.** The Angular dev server proxies `/bff`, `/signin-oidc` and every `/*-service` route to the
gateway, so the browser sees one origin:

```bash
cd src/WebApp/storefront
npm install
npm start
```

Open **http://localhost:4200**.

### Demo credentials (local development only)

| Where | Username | Password | Role |
|---|---|---|---|
| Storefront / `eshop` realm | `customer` | `customer` | customer |
| Storefront / `eshop` realm | `storeadmin` | `storeadmin` | admin |
| Keycloak admin console (http://localhost:8080) | `admin` | `KEYCLOAK_ADMIN_PASSWORD` from `src/.env` | Keycloak admin |
| pgAdmin (http://localhost) | `admin@admin.com` | `PGADMIN_PASSWORD` from `src/.env` | |

These accounts exist only in the local Docker setup and must never be used in a deployed environment.

### Ports (all bound to `127.0.0.1`)

| Port | Service |
|---|---|
| 4200 | Angular storefront (`npm start`) |
| 6004 | API gateway |
| 6000 / 6001 / 6002 / 6003 | Catalog / Basket / Discount / Ordering (direct, for debugging) |
| 8080 | Keycloak |
| 15672 | RabbitMQ management UI |
| 80 | pgAdmin |
| 18888 | Aspire dashboard (traces, metrics, logs) |
| 4317 | OTLP endpoint, only for services run outside Docker |

### Running the gateway outside Docker

The gateway needs the BFF client secret. Store it with user-secrets, never in `appsettings.json`:

```bash
cd src/ApiGateways/YarpApiGateway
dotnet user-secrets set "Bff:ClientSecret" "<BFF_CLIENT_SECRET from src/.env>"
```

## Observability

Every service calls `AddEshopObservability()` (`BuildingBlocks.Observability`) first in `Program.cs`.
It sends traces, metrics and logs over OTLP to the **Aspire dashboard** at
<http://localhost:18888>. Each service sets its own `OTEL_SERVICE_NAME` in docker-compose.

One checkout shows up as a single trace: gateway → Basket → Catalog and Discount → RabbitMQ →
Ordering, with each service's logs linked to it. No personal data goes into telemetry: the
pipeline logs only the command type, and the OIDC `code` is redacted.

The dashboard runs without a login screen, so it is bound to `127.0.0.1` and is for local use only.

![One checkout traced across gateway, Basket, Catalog, Discount, RabbitMQ and Ordering](docs/images/observability/03-trace-checkout.png)

Full walkthrough with screenshots: [docs/observability.md](docs/observability.md).

## Tests

Integration tests start the real gateway and Catalog pipelines in memory with
`WebApplicationFactory`. They need no Docker, Keycloak or databases.

```bash
cd src
dotnet test Tests/YarpApiGateway.Tests   # CSRF, 401 vs redirect, open redirect, logout, login rate limit
dotnet test Tests/Catalog.API.Tests      # admin-only product writes (401 / 403)
```

The identity provider is replaced by a fixed test configuration, and the signed-in user by a
test authentication handler. Everything else (cookie handler, CSRF middleware, authorization
policies, rate limiter, YARP routing) is the production code.

## Repository layout

```
src/
├── ApiGateways/YarpApiGateway/   gateway + BFF (Bff/)
├── BuildingBlocks/               shared CQRS, exceptions, authentication, messaging, contracts
├── Services/                     Catalog, Basket, Discount, Ordering
├── Tests/                        integration tests
├── WebApp/storefront/            Angular storefront
├── keycloak/eshop-realm.json     demo realm (imported on first start)
└── docker-compose*.yml
docs/
└── adr/                          architecture decision records
```

## License

GPL-3.0. See [LICENSE](LICENSE).
