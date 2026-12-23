[![Enterprise Order Fullfillment CI Pipeline](https://github.com/srsadek/Enterprise-Order-Fulfillment-/actions/workflows/ci.yml/badge.svg)](https://github.com/srsadek/Enterprise-Order-Fulfillment-/actions/workflows/ci.yml)

# Enterprise Order Fulfillment — Event-Driven .NET & GCP Quality Engineering Showcase

A self-contained, event-driven `.NET 11` microservices system demonstrating **distributed order fulfillment choreography**, **transactional data consistency**, and **reproducible local cloud emulation** using **Google Cloud Pub/Sub** and **Cloud Spanner**—designed to run 100% locally via Docker Compose with zero cloud credentials.

---

## Why This Project Exists (SDET & Quality Engineering Focus)

Modern backend systems are asynchronous, eventual-consistency pipelines where traditional UI or single-service unit tests miss the hardest production bugs: duplicate message delivery, poison payloads, partial inventory commits, and cross-service trace loss.

This repository is built as an **SDET & Distributed Systems Engineering showcase** to demonstrate how to architect, containerize, and validate event-driven microservices end-to-end:

- **Asynchronous Event Choreography:** Multi-service pub/sub workflow across `OrderIngest.Api`, `OrderProcessor.Worker`, and `InventoryReservation.Worker` over GCP Pub/Sub.
- **Strong Transactional Consistency & Relational Interleaving:** Cloud Spanner interleaved parent-child schema (`Orders` → `OrderItems` with `ON DELETE CASCADE`) and atomic read-write transactions for inventory deduction and audit logging.
- **Failure-Mode & Reliability Patterns:**
  - **Idempotent Consumers:** Duplicate `OrderSubmittedEvent` and `OrderConfirmedEvent` deliveries are detected and safely ignored without duplicate rows or double-deducted inventory.
  - **Dead-Letter Queue (DLQ) Isolation:** Malformed JSON or invalid order payloads are routed to `orders-dlq` (`OrderRejectedEvent`) so poison messages never block the processing pipeline.
  - **All-or-Nothing Inventory Contention Handling:** Multi-item orders check all SKUs/regions atomically—either reserving every item (`INVENTORY_RESERVED`) or recording `FAILED_INSUFFICIENT_STOCK` and marking the order `BACKORDERED`.
  - **End-to-End Traceability:** `X-Correlation-ID` propagates from HTTP ingestion through Pub/Sub message attributes into Spanner `Orders` and `InventoryReservations` records.
- **Zero-Cloud, Deterministic Environment Provisioning:** `EmulatorProvisioner` automatically bootstraps Pub/Sub topics/subscriptions, Cloud Spanner instance/database/DDL, and deterministic seed stock on startup—enabling one-command local verification and CI readiness.
- **Security-Conscious Containerization:** Multi-stage `.NET 11` Dockerfiles running under non-root UIDs (`USER $APP_UID` / `USER app`), aligned with strict container security policies (e.g., OpenShift non-root constraints).

---

## Architecture & Event Flow

```mermaid
flowchart LR
    Client([Client / HTTP]) -->|POST /api/orders| API[OrderIngest.Api<br/>:5000 -> :8080]
    API -->|OrderSubmittedEvent| T1[(Pub/Sub:<br/>orders-submitted)]
    T1 -->|orders-submitted-processor-sub| OP[OrderProcessor.Worker]
    OP -->|Write Orders + OrderItems<br/>Status: ORDER_CREATED| DB[(Cloud Spanner<br/>orders-spanner-db)]
    OP -->|Invalid / Malformed| DLQ[(Pub/Sub:<br/>orders-dlq)]
    OP -->|OrderConfirmedEvent| T2[(Pub/Sub:<br/>orders-confirmed)]
    T2 -->|orders-confirmed-inventory-sub| IR[InventoryReservation.Worker]
    IR -->|Atomic Stock Check & Reserve<br/>INVENTORY_RESERVED / BACKORDERED| DB
```

### Order Lifecycle States
1. **`ACCEPTED`** — `OrderIngest.Api` validates the request, assigns `OrderId` (`ORD-...`) and `CorrelationId`, computes an 8% tax + totals, publishes `OrderSubmittedEvent`, and returns `202 Accepted`.
2. **`ORDER_CREATED`** — `OrderProcessor.Worker` persists the parent `Orders` row and interleaved `OrderItems` rows inside a Spanner transaction, then publishes `OrderConfirmedEvent` (or routes invalid/malformed payloads to `orders-dlq` as `OrderRejectedEvent`).
3. **`INVENTORY_RESERVED`** or **`BACKORDERED`** — `InventoryReservation.Worker` checks `InventoryStock` for every line item in an all-or-nothing Spanner transaction:
   - Sufficient stock across all items: decrements `AvailableQuantity`, increments `ReservedQuantity`, writes `RESERVED` rows to `InventoryReservations`, and updates `Orders.Status` to `INVENTORY_RESERVED`.
   - Any missing SKU/region or shortfall: writes a `FAILED_INSUFFICIENT_STOCK` audit row to `InventoryReservations` and updates `Orders.Status` to `BACKORDERED`.

---

## Solution Components

Solution file: [`EnterpriseOrderFulfillment.slnx`](EnterpriseOrderFulfillment.slnx)

| Component | Type | Responsibility |
| :--- | :--- | :--- |
| **`src/Shared.Contracts`** | Class Library | Shared request DTOs (`CreateOrderRequest`, `AddressDto`, `OrderItemRequestDto`), event contracts (`OrderSubmittedEvent`, `OrderConfirmedEvent`, `OrderRejectedEvent`), and GCP resource constants (`GcpTopology`). |
| **`src/Shared.Data`** | Class Library | Cloud Spanner execution wrapper (`ISpannerDbExecutor`, `SpannerDbExecutor`) and DI registration (`AddSpannerExecutor`) configured for `EmulatorDetection.EmulatorOnly`. |
| **`src/EmulatorProvisioner`** | Console App (one-shot) | Provisions Pub/Sub topics/subscriptions (`PubSubProvisioner`), creates the Spanner instance, database, and DDL tables (`SpannerSchemaProvisioner`), and seeds initial `InventoryStock` rows (`InventorySeeder`). |
| **`src/OrderIngest.Api`** | ASP.NET Core Minimal API | Exposes `GET /health`, `POST /api/orders`, and `GET /api/orders/{orderId}`. Validates and enriches orders, publishes `OrderSubmittedEvent` to `orders-submitted`, and queries order/reservation state from Spanner. |
| **`src/OrderProcessor.Worker`** | .NET Worker Service | Subscribes to `orders-submitted-processor-sub`. Performs idempotent order persistence (`Orders` + interleaved `OrderItems`), routes invalid messages to `orders-dlq`, and publishes `OrderConfirmedEvent`. |
| **`src/InventoryReservation.Worker`** | .NET Worker Service | Subscribes to `orders-confirmed-inventory-sub`. Performs idempotent, all-or-nothing inventory deduction and writes audit records to `InventoryReservations`. |
| **`tests/OrderFulfillment.UnitTests`** | xUnit Test Project | Fast unit test suite covering order validation, tax/total enrichment calculations, and GCP topology configuration. |

---

## GCP Emulator Topology

Configured in `GcpTopology` with default project ID `local-enterprise-project`:

- **Pub/Sub Emulator (`:8085`)**
  - `orders-submitted` → `orders-submitted-processor-sub`
  - `orders-confirmed` → `orders-confirmed-inventory-sub`
  - `orders-dlq` → `orders-dlq-audit-sub`
- **Cloud Spanner Emulator (`:9010` gRPC, `:9020` REST)**
  - Instance: `fulfillment-instance` | Database: `orders-spanner-db`
  - Tables: `Orders`, `OrderItems` (`INTERLEAVE IN PARENT Orders ON DELETE CASCADE`), `InventoryStock`, `InventoryReservations`
- **Seeded `InventoryStock` SKUs** (from `InventorySeeder`):
  - `SKU-FLASH-001` (`US-EAST`) — `50` available
  - `SKU-FLASH-002` (`US-WEST`) — `25` available
  - `SKU-FLASH-003` (`US-CENTRAL`) — `100` available

---

## Prerequisites

- [Docker Desktop](https://www.docker.com/products/docker-desktop/) (with Docker Compose v2) — **only requirement for containerized execution**
- [.NET 11 SDK](https://dotnet.microsoft.com/) (optional, only needed if building/running services directly on the host)

---

## Quickstart (Docker Compose — Recommended)

1. **Clone the repository and navigate to the solution root:**
   ```bash
   git clone <your-repo-url>
   cd enterprise-order-fulfillment
   ```

2. **Start emulators, provisioner, API, and workers:**
   ```bash
   docker compose up --build
   ```
   Wait until `emulator-provisioner` exits cleanly (`Provisioning complete!`) and `order-ingest-api`, `order-processor-worker`, and `inventory-reservation-worker` are listening.

3. **Verify the API health endpoint:**
   ```bash
   curl http://localhost:5000/health
   ```

4. **Submit a sample order (Happy Path -> `INVENTORY_RESERVED`):**
   ```bash
   curl -i -X POST http://localhost:5000/api/orders \
     -H "Content-Type: application/json" \
     -H "X-Correlation-ID: demo-happy-001" \
     -d '{
       "customerId": "CUST-9001",
       "customerEmail": "procurement@enterprise.io",
       "customerTier": "ENTERPRISE",
       "paymentMethod": "WIRE_TRANSFER",
       "currency": "USD",
       "address": {
         "street": "100 Cloud Way",
         "city": "New York",
         "state": "NY",
         "postalCode": "10001",
         "country": "USA"
       },
       "items": [
         {
           "sku": "SKU-FLASH-001",
           "productName": "Limited Edition Mechanical Keyboard",
           "quantity": 2,
           "unitPrice": 150.00,
           "preferredWarehouseRegion": "US-EAST"
         }
       ]
     }'
   ```
   You should receive `202 Accepted` with an `orderId` (e.g., `ORD-...`) and see logs across `order-ingest-api`, `order-processor-worker`, and `inventory-reservation-worker` confirming persistence and inventory reservation.

5. **Query the persisted order & inventory reservation status:**
   ```bash
   curl http://localhost:5000/api/orders/<orderId>
   ```
   You can also run the preconfigured requests directly in [`src/OrderIngest.Api/smoke-tests.http`](src/OrderIngest.Api/smoke-tests.http).

6. **Test a backorder path (`BACKORDERED`):**
   Request more than the seeded quantity (e.g., `"quantity": 999` for `SKU-FLASH-001` in `US-EAST`) and query `GET /api/orders/<orderId>` to inspect `status: "BACKORDERED"` and the `FAILED_INSUFFICIENT_STOCK` reservation record.

7. **Stop and clean up containers:**
   ```bash
   docker compose down
   ```

---

## Running Locally from IDE / .NET CLI (Optional)

If you want to debug the `.NET` services directly on your host while running the emulators in Docker:

1. **Start only the emulators:**
   ```bash
   docker compose up -d pubsub-emulator spanner-emulator
   ```

2. **Provision Pub/Sub, Spanner schema, and seed inventory:**
   ```bash
   dotnet run --project src/EmulatorProvisioner/EmulatorProvisioner.csproj
   ```

3. **Start the API and both workers** (in separate terminals, or via Visual Studio using the multi-project profile in `EnterpriseOrderFulfillment.slnLaunch.user`):
   ```bash
   dotnet run --project src/OrderIngest.Api/OrderIngest.Api.csproj
   dotnet run --project src/OrderProcessor.Worker/OrderProcessor.Worker.csproj
   dotnet run --project src/InventoryReservation.Worker/InventoryReservation.Worker.csproj
   ```
   Each project's `Properties/launchSettings.json` sets `GCP_PROJECT_ID=local-enterprise-project`, `PUBSUB_EMULATOR_HOST=localhost:8085`, and `SPANNER_EMULATOR_HOST=localhost:9010`.

---

## Running Unit Tests

Run the unit test suite with the .NET CLI:

```bash
dotnet test EnterpriseOrderFulfillment.slnx
```

---

## Environment Variables

| Variable | Docker Compose Value | Local Host Value | Purpose |
| :--- | :--- | :--- | :--- |
| `GCP_PROJECT_ID` | `local-enterprise-project` | `local-enterprise-project` | Target GCP project ID for emulators |
| `PUBSUB_EMULATOR_HOST` | `pubsub-emulator:8085` | `localhost:8085` | Pub/Sub emulator gRPC endpoint |
| `SPANNER_EMULATOR_HOST` | `spanner-emulator:9010` | `localhost:9010` | Cloud Spanner emulator gRPC endpoint |
| `ASPNETCORE_URLS` | `http://+:8080` | `http://localhost:5000` | Listening URL for `OrderIngest.Api` |

---

## Planned Enhancements (Roadmap)

- **Reqnroll BDD E2E Test Suite (`tests/OrderFulfillment.Specs`):** Automated black-box verification using deterministic polling (no arbitrary delays) covering happy-path choreography, duplicate event idempotency, DLQ routing, and inventory contention.
- **CI Pipeline (`.github/workflows`):** Automated containerized build and E2E test execution on pull requests.
