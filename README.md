# Renewgrid

[![CI](https://github.com/R03ieN/renewgrid/actions/workflows/ci.yml/badge.svg)](https://github.com/R03ieN/renewgrid/actions/workflows/ci.yml)

An API-first **.NET 11** REST service (`Minimal APIs` + `EF Core 11` + `SQLite WAL`) for tracking recurring subscriptions, automatic price-change history, normalized monthly/annual burn reports, and idempotent renewal reminders.

## Tech Stack

- **Runtime & API:** .NET 11, ASP.NET Core Minimal APIs, `TypedResults`, `AddValidation()`, RFC 9457 `ProblemDetails`, `IExceptionHandler`, OpenAPI 3.2 + **Scalar** UI
- **Persistence:** EF Core 11, SQLite (WAL mode), Fluent API constraints & composite indexes
- **Background Processing:** `BackgroundService` + `PeriodicTimer` + `IDbContextFactory<AppDbContext>`
- **Testing & Delivery:** xUnit + `WebApplicationFactory<Program>` integration tests, GitHub Actions CI, multi-stage Docker

## Data Model

```mermaid
erDiagram
    SUBSCRIPTION ||--o{ PRICE_CHANGE : "tracks history (1:N)"
    SUBSCRIPTION ||--o{ REMINDER_LOG : "logs alerts (1:N)"

    SUBSCRIPTION {
        int Id PK
        string Name
        string Category
        decimal Amount
        string BillingCycle
        date NextRenewalDate
        bool IsActive
    }
    PRICE_CHANGE {
        int Id PK
        int SubscriptionId FK
        decimal OldAmount
        decimal NewAmount
        date EffectiveDate
    }
    REMINDER_LOG {
        int Id PK
        int SubscriptionId FK
        date BillingPeriodDate
        datetime SentAtUtc
        string Channel
    }
```

## API Endpoints (`v1`)

| Method | Endpoint | Description |
| :--- | :--- | :--- |
| `POST` | `/api/v1/subscriptions` | Create a subscription (`201 Created` + `Location` header, validated via DataAnnotations) |
| `GET` | `/api/v1/subscriptions?afterId=&pageSize=20&category=` | Keyset-paginated list with optional case-insensitive category filter |
| `GET` | `/api/v1/subscriptions/{id}` | Fetch a single subscription (`404` ProblemDetails if not found) |
| `PUT` | `/api/v1/subscriptions/{id}` | Update a subscription; atomically records a `PriceChange` when `Amount` changes |
| `DELETE` | `/api/v1/subscriptions/{id}` | Delete a subscription in one SQL statement (`204 No Content`, cascades child rows) |
| `GET` | `/api/v1/subscriptions/{id}/price-history` | Historical price changes for a subscription (newest first) |
| `GET` | `/api/v1/subscriptions/upcoming?days=7` | Active subscriptions renewing within the next `N` days |
| `GET` | `/api/v1/reports/summary` | Normalized monthly & yearly burn totals + spend breakdown by category |
| `GET` | `/openapi/v1.json` & `/scalar` | OpenAPI 3.2 spec and interactive Scalar docs (Development) |

## Key Engineering Decisions

- **Keyset Pagination (`WHERE Id > afterId`):** Uses `Take(pageSize + 1)` to compute `hasMore` and `nextAfterId` in a single indexed query — avoiding `OFFSET` drift and extra `COUNT(*)` calls.
- **Idempotent Background Worker:** `RenewalReminderWorker` uses `IDbContextFactory<AppDbContext>` (avoiding Captive Dependency in a Singleton `BackgroundService`) and a unique index on `(SubscriptionId, BillingPeriodDate)` so container restarts never emit duplicate reminders.
- **SQLite WAL + Directory Mount:** Enables `PRAGMA journal_mode=WAL;` so concurrent API and worker access don't lock each other, and mounts `/app/data` as a directory so `.db`, `-wal`, and `-shm` persist together.
- **Consistent Error Contract:** `AddValidation()`, `AddProblemDetails()`, `UseStatusCodePages()`, and `GlobalExceptionHandler` return RFC 9457 `application/problem+json` across validation errors, missing routes, and unhandled exceptions.

## Getting Started

### Run locally
```bash
dotnet run --project Renewgrid.Api
```
Open interactive API docs at `http://localhost:5245/scalar` (or run requests directly from `Renewgrid.Api/Renewgrid.Api.http`).

### Run integration tests
```bash
dotnet test
```

### Run with Docker
```bash
docker compose up --build
```
The API listens on `http://localhost:8080` with SQLite data persisted in `./data`.