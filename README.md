# EShop microservices

An e-commerce platform built from .NET 8 microservices: catalog, basket, ordering with a saga, inventory,
payments (simulated), shipping, tax, coupons, loyalty, reviews, wishlists, returns, email notifications and a staff back office.

## Run it

Requires Docker Desktop.

```powershell
Copy-Item .env.example .env   # then replace every value (passwords, client secret)
docker compose up --build -d
```

| What | URL |
|---|---|
| Shop | http://localhost:6005 |
| API gateway (all APIs, `/{service}-service/...`) | http://localhost:6004 — health of every service at `/health` |
| Seq (logs and traces) | http://localhost:5340 (admin / `SEQ_ADMIN_PASSWORD`) |
| Mailpit (every email the shop sends) | http://localhost:8025 |
| RabbitMQ | http://localhost:15672 |

Demo users (password = `DEMO_USER_PASSWORD` from `.env`): **swn** (customer, 500 loyalty points) and **admin** (staff, sees the Admin menu).
New users register at http://localhost:6005/Account/Register (they get the customer role).

Test data: coupon codes `WELCOME10` and `SAVE50`; a card number ending in `0000` is declined; delivery addresses in
United States / Canada / UK get shipping options and tax.

### Product catalog from DummyJSON

On first start Catalog imports about 194 products from [DummyJSON](https://dummyjson.com), a free product API that
needs no key. Each product brings its name, brand, category, description, price, image gallery and stock level
(Inventory opens a stock record with that quantity). Discounts of 15% or more become a running sale price.

- Refresh any time from **Back office → Products → Import from DummyJSON** (or `POST /catalog-service/products/import`, admin only).
  Re-running updates the same products instead of duplicating them, and keeps staff changes: hidden products,
  hand-scheduled sales and review ratings.
- Turn off the automatic first import with `PRODUCT_FEED_IMPORT_ON_STARTUP=false` in `.env`.
- Images are loaded straight from DummyJSON's CDN.
- Products are grouped into departments → categories (`Services/Catalog/Catalog.Api/Models/CategoryTaxonomy.cs`):
  Electronics, Women, Men, Beauty, Home & Kitchen, Groceries, Sports & Outdoors, Automotive. Feed slugs and older names
  are mapped to clean names ("mens-shirts" → "Men's Shirts"); categories staff invent go to "Other". The shop has a
  Categories menu, department tiles on the home page, and a category tree plus brand, price, rating and sale filters
  (`/catalog-service/products?department=&category=…`, tree at `/catalog-service/categories`).
## Architecture

```
Browser ─► Shopping.Web (MVC, login/register pages) ─► YARP gateway (rate limits) ─► services
                                                                                     │
                                       Identity service issues JWTs;   RabbitMQ (MassTransit) between services
```

| Service | Store | Responsibilities |
|---|---|---|
| Identity | Postgres/EF Core (ASP.NET Core Identity) | Accounts, register/login, roles, access + rotating refresh tokens, lockout |
| Catalog | Postgres/Marten | Products, categories, search/filter/sort, images, variants, scheduled sale prices, ratings |
| Basket | Postgres/Marten + Redis | Baskets (prices always from Catalog), coupon codes, checkout totals (shipping + tax) |
| Discount (gRPC + REST) | SQLite | Per-product discounts, coupon codes and their usage, tax rates |
| Ordering | SQL Server/EF Core | Orders, **order saga**, simulated payment, fulfilment, returns, sales reports |
| Inventory | Postgres/Marten | Stock levels, reservations per order, stock history, low stock |
| Loyalty | Postgres/Marten | Points earned on delivery, tiers, redemption at checkout |
| Shipping | Postgres/Marten | Delivery methods and rates, shipments and tracking |
| Customer | Postgres/Marten | Profiles, saved addresses, wishlists |
| Review | Postgres/Marten | Reviews from verified buyers, moderation |
| Notification | Postgres/Marten + SMTP | Order, shipping, return and welcome emails |

### Order flow (saga in Ordering)

Checkout → stock reserved (Inventory) → loyalty points redeemed (Loyalty, if chosen) → payment → **Paid** →
shipped (staff) → delivered (carrier update or staff) → points earned, reviews unlocked, return window opens.
A failure at any step undoes the earlier ones (release stock, return points, refund); a paid order can be cancelled until it ships.

### Reliability

- **Transactional outbox** everywhere an event is published: EF Core outbox in Ordering, a shared Marten outbox
  (`BuildingBlocks.Marten`) in Basket, Catalog, Customer, Review and Shipping.
- **Inbox / idempotency**: MassTransit EF inbox in Ordering; idempotent consumers elsewhere (keyed by order/return/message id).
- Optimistic concurrency on stock, loyalty accounts and orders; message retries with backoff.
- Retries, timeouts and circuit breakers on every HTTP/gRPC client (`Microsoft.Extensions.Http.Resilience`).

### Security

- The Identity service (ASP.NET Core Identity) registers and signs users in, issuing 15-minute access tokens (JWT, HMAC-SHA256
  with `JWT_SIGNING_KEY`) and 14-day refresh tokens that rotate on every use (reuse revokes the session). Accounts lock for
  15 minutes after 5 failed attempts. Every service validates the JWT (signature, issuer `eshop-identity`, audience `eshop-api`).
  The web app keeps the tokens in an encrypted, HTTP-only cookie.
- Every endpoint requires a signed-in user unless marked public (catalog browsing, shipping quotes, reviews).
- Customers can only read/change their own basket, orders, returns, points, profile and reviews; staff endpoints need the `admin` role.
- Secrets live in `.env` (git-ignored), not in `docker-compose.yml`. The gateway rate-limits per caller.

### Observability

Serilog structured logs and OpenTelemetry traces (HTTP, gRPC, RabbitMQ) go to Seq; Prometheus metrics at `/metrics` on each service;
`/health` on each service and an aggregated `/health` on the gateway.

## Develop

```powershell
dotnet build eshop-microservices.sln
dotnet test eshop-microservices.sln --filter "Category!=Integration"
```

Integration tests (`Tests/Inventory.IntegrationTests`) start Postgres with Testcontainers and need Docker.

### Shop UI (Tailwind CSS)

The shop is styled with Tailwind CSS v4. The source is `WebApps/Shopping.Web/Styles/site.css` (theme tokens plus a few
components: `btn`, `input`, `card`, `badge`, `alert`, `table`); pages use Tailwind utilities, and icons come from the
`<icon name="…" />` tag helper (inline SVG, no icon font). The compiled `wwwroot/css/site.css` is committed, so Docker
builds don't need Node.

```powershell
cd WebApps/Shopping.Web
npm install            # once; after this every dotnet build regenerates site.css
npm run watch:css      # rebuild on save while editing views
```
CI (`.github/workflows/ci.yml`) builds, runs unit and integration tests, fails on high/critical package advisories, and builds all images.

## Before going live

- Serve the shop and gateway over HTTPS; keep `JWT_SIGNING_KEY` in a secret store and rotate it (or move to RSA keys with a JWKS endpoint).
- Add email confirmation and password reset (the Identity service has the hooks; emails would go through the Notification service).
- Replace the simulated payment gateway with a real provider and **stop storing card numbers/CVV** (use the provider's tokens).
- Persist ASP.NET Core data-protection keys for Shopping.Web (shared key ring) so sign-in cookies survive restarts and scale-out.
- Set `ASPNETCORE_ENVIRONMENT=Production` (development seed data then no longer runs) and use a real SMTP relay.
- Stock is tracked per product; variants (colour/size) affect price only.
