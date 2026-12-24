# Observability: one checkout, traced end to end

Screenshots from the local **Aspire dashboard** (<http://localhost:18888>) taken on 2026-12-23,
while logged in to the storefront as `customer`. Setup details: [opentelemetry-guide.md](opentelemetry-guide.md).

Every service calls `AddEshopObservability()` (`BuildingBlocks.Observability`) and sends traces,
metrics and logs over OTLP to the dashboard. The trace context travels in HTTP headers, gRPC
metadata and RabbitMQ message headers, so one user action becomes one trace across all services.

> The red "Telemetry endpoint is unsecured" banner is expected locally: the dashboard runs with
> `DOTNET_DASHBOARD_UNSECURED_ALLOW_ANONYMOUS=true` and is bound to `127.0.0.1` only.

## 1. Browsing the store

![Traces list while browsing](images/observability/01-traces-browsing.png)

Each row is one request from the browser. Every trace starts at `yarp-gateway` (the BFF), then
fans out: `/bff/user` and `/bff/login` stay in the gateway, `/catalog-service/...` reaches
`catalog-api`, and `/basket-service/...` reaches `basket-api`, which calls `catalog-api` (live
prices) and `discount-grpc` (coupons).

## 2. One catalog request

![Trace detail: GET /products](images/observability/02-trace-catalog-products.png)

`GET /catalog-service/{**catch-all}` → the YARP proxy hop → `GET /products` in `catalog-api` →
the PostgreSQL query against `CatalogDb` (Npgsql instrumentation). Four spans, two services, 9 ms.

## 3. The checkout session

![Traces list during checkout](images/observability/04-traces-checkout-session.png)

Adding items to the basket (`POST` then `GET /basket-service/...`), and then the checkout itself:
the `POST /basket-service/...` trace at 9:31:42 is the only one that touches **five** services,
including `ordering-api`.

## 4. The checkout trace (the important one)

![Trace detail: checkout across five services](images/observability/03-trace-checkout.png)

One trace, **12 spans, 5 services, depth 6, 1.12 s**:

| Span | Service | What it shows |
|---|---|---|
| `POST /basket-service/{**catch-all}` | yarp-gateway | Browser request, cookie session turned into a bearer token |
| `POST /basket/checkout` | basket-api | The checkout endpoint |
| `GET /products/{id}` → `DATA postgresql CatalogDb` | catalog-api | Basket re-prices the items from Catalog before checkout |
| `POST /discount.DiscountProtoService/GetDiscount` | discount-grpc | Discount lookup over gRPC |
| `DATA postgresql BasketDb` | basket-api | The basket is deleted after a successful checkout |
| `MSG rabbitmq send ...BasketCheckoutEvent` | basket-api | Integration event published through MassTransit |
| `basket-checkout-event-handler receive` / `process` | ordering-api | The consumer picks up the event and creates the order |

The RabbitMQ hop is the interesting part: the order is created **asynchronously**, yet it still
appears in the same trace because MassTransit carries the trace context in the message headers.
That is also why the consumer spans run past the end of the HTTP request.

## 5. The storefront side

| Right after checkout | After refresh |
|---|---|
| ![Order placed message](images/observability/05-storefront-order-placed.png) | ![Order listed](images/observability/06-storefront-order-listed.png) |

The UI tells the user the order is created in the background. After a refresh it appears with
its server-side price and the simulated payment reference (`SIM-...`), never card data.

## 6. Loading "My orders"

![Trace detail: GET /orders/me](images/observability/07-trace-orders-me.png)

`GET /ordering-service/...` → `GET /orders/me` in `ordering-api`. The two short
`GET keycloak:8080` spans are the JWT bearer handler fetching Keycloak's OpenID configuration and
signing keys, which happens on the first authenticated request; later requests validate the token
from the cached keys without calling Keycloak.

## What this proves

- Trace context propagates across HTTP (YARP), gRPC (Discount) and RabbitMQ (MassTransit).
- Database calls (PostgreSQL via Marten) show up as child spans of the request that caused them.
- The asynchronous order creation is visible and timed, not a black box.
- No personal data in span names: the user is identified only by the token, not logged.
