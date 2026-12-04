# EnterpriseMentoring

An enterprise-style .NET 8 Warehouse Management System (WMS) backend built through realistic feature tickets, code reviews, and architectural progressions. The project focuses on domain correctness, concurrency control, caching resilience, and isolated automated testing using ASP.NET Core Web API, Entity Framework Core, SQL Server, and Redis (`IDistributedCache`).

---

## Architecture & Patterns

* **ASP.NET Core Web API:** Controllers stay focused on HTTP status mapping and request/response handling.
* **Service Layer & `Result<T>` Pattern:** Business validation and domain outcomes (success, failure, not found, conflict) are encapsulated in `Result<T>` rather than relying on exceptions for expected domain rules.
* **Entity Framework Core & Unit of Work Semantics:** Multi-entity mutations (such as updating product stock and writing a `StockAdjustmentLog`) are staged in memory and persisted in a single `SaveChangesAsync()` call for atomicity.
* **Optimistic Concurrency Control & Retry Loop:** Concurrent stock updates use a concurrency token (`[ConcurrencyCheck]` / `[Timestamp]`), catching `DbUpdateConcurrencyException`, clearing the change tracker, re-fetching fresh state, and retrying with backoff before returning `409 Conflict`.
* **Decorator Pattern (`CachedProductService`):** Wraps `IProductService` to separate cache-aside reads, cache writes, and version/epoch cache invalidation from core EF Core business logic.
* **Graceful Cache Degradation:** Cache reads, writes, and invalidations wrap `IDistributedCache` calls in `try/catch` blocks (preserving `OperationCanceledException`) so Redis outages log a warning and fall back to SQL Server instead of failing requests.

---

## Key Capabilities & Progression

1. **Product Catalog & Stock Adjustments (Junior Tier):**
   * Paginated product queries (`GetAllAsync`) with normalized query parameters and SQL-side execution.
   * Stock increases and stock adjustments (`AdjustStockAsync`) with negative-stock validation and delta audit logging (`QuantityAdjusted = request.Quantity`).
2. **Concurrent Stock Protection (Intermediate I):**
   * Detects conflicting writes across simultaneous warehouse requests and retries automatically up to a configured limit (`maxRetries`), falling back to `409 Conflict` on sustained contention.
3. **Distributed Caching & Invalidation (Intermediate II):**
   * Implements cache-aside reads/writes with versioned list keys (`wms:v1:products:list:v={version}:...`) and bumps the cache version key (`wms:v1:products:version`) after successful stock mutations.

---

## Testing Strategy

* **Test Isolation with SQLite In-Memory:** Tests open isolated `SqliteConnection("DataSource=:memory:")` instances and use separate `DbContext` instances when simulating concurrent requests or verifying final persisted state.
* **Mocked Distributed Cache for Resilience:** `IDistributedCache` is mocked with `Moq` to test cache read failures, cache write failures, and cache invalidation failures alongside real EF Core persistence.

---

## Project Structure

* `WarehouseManagement.Api` — Controllers, `ApplicationDbContext`, domain entities (`Product`, `StockAdjustmentLog`), DTOs, `Result<T>`, `ProductService`, and `CachedProductService`.
* `WarehouseManagement.Tests` — xUnit test suite covering stock adjustments, pagination/search, optimistic concurrency retries, and `CachedProductService` fallback behavior.

---

## Running Tests

```bash
dotnet restore
dotnet build
dotnet test
```
