# Booky API: architecture and stack

**English** | [Русский](ARCHITECTURE.ru.md)

An overview of the whole project: what it consists of, how it starts, what happens to a request, and how data, security, errors and logs work.

---

## 1. What this application is

Booky is a REST API for the book catalogue of a chain of stores.

- **Catalogue:** categories, authors, books and stores. The same book can have a **different price in each store**.
- **Users and roles:** a Viewer reads the catalogue, a Seller sells in their own store, and a SuperUser manages everything.
- **Sales:** a seller records a sale, and the price is fixed at the time of sale.
- **Reports:** revenue by store, book, seller and day.

There is no client (website or app). The API is tested through Swagger UI, Postman or the `.http` file.

---

## 2. Stack

| Technology | Version | Purpose | Where in the project |
|---|---|---|---|
| **.NET / C#** | .NET 11 | platform and language | all code, `Booky.Api.csproj` (`net11.0`) |
| **ASP.NET Core** | 11 | web framework: HTTP, routing, controllers, DI, middleware | `Program.cs`, `Controllers/` |
| **Entity Framework Core** | 11 | ORM: C# classes ↔ tables, LINQ → SQL, migrations | `Data/`, `Entities/`, `Migrations/` |
| **Npgsql EF Core provider** | 11 | EF provider for PostgreSQL | `UseNpgsql(...)` in `Program.cs` |
| **PostgreSQL** | 17 | relational database | `db` container in `compose.yaml` |
| **ASP.NET Core Identity** | 11 | users, password hashes, roles, lockout after failed logins | `IdentityDbContext`, `UserManager`, `SignInManager` |
| **JWT Bearer** | 11 | issuing and validating our own JWTs | `Auth/JwtTokenService.cs`, `AddJwtBearer()` |
| **FluentValidation** | 12 | request validation rules in separate classes | `Validation/` |
| **Serilog** | 11 (AspNetCore) | structured logs to the console and a JSON file | `Program.cs`, `appsettings.json` |
| **Microsoft.AspNetCore.OpenApi** | 11 | generates the API description (`/openapi/v1.json`) | `AddOpenApi`, `OpenApi/BearerOpenApi.cs` |
| **Swashbuckle SwaggerUI** | 11 | web page for manual requests (`/swagger`) | `UseSwaggerUI` |
| **Docker + Compose** | — | runs the API and database with one command | `compose.yaml`, `src/Booky.Api/Dockerfile` |
| **dotnet-ef** | 11 | CLI for migrations | `dotnet-tools.json` |
| **Postman** | — | request collection for checking the API | `docs/Booky API/`, `docs/Booky API.postman_collection.json` |

Why these choices:
- **PostgreSQL** rather than SQLite: a real server database with foreign keys, transactions and error codes (23503, 23505) that the error handling relies on.
- **Our own JWT** rather than Identity's built-in `AddBearerToken`: this was the mentor's request. The built-in token is opaque; ours is a standard JWT with our own claims (`role`, `store_id`) that can be inspected on jwt.io.
- **FluentValidation** rather than `[Required]` attributes: the rules live in one place, are easy to read and test, and can be complex (ranges, dependent fields).
- **Serilog**: structured logs store values as separate, searchable fields.

---

## 3. Repository structure

```
booky/
├── Booky.slnx                    ← solution (new XML format), one project
├── compose.yaml                  ← Docker Compose: db and api services
├── .env.example                  ← template for secrets (.env itself is in .gitignore)
├── dotnet-tools.json             ← local dotnet-ef tool
├── README.md                     ← how to run and check the project
├── README.ru.md                  ← the same in Russian
├── scripts/
│   └── SeedDemo.cs               ← demo data through the HTTP API (dotnet run --file)
├── docs/
│   ├── ARCHITECTURE.md           ← this file
│   ├── ARCHITECTURE.ru.md        ← the same in Russian
│   ├── Booky API/                ← Postman collection (v3, YAML)
│   └── Booky API.postman_collection.json  ← the same collection (v2.1, JSON) for import
└── src/Booky.Api/                ← the application itself
```

## 4. Structure of `src/Booky.Api`

```
src/Booky.Api/
├── Program.cs              ← entry point: service registration + request pipeline
├── appsettings.json        ← settings (Serilog, Filters, Jwt)
├── appsettings.Development.json ← overrides for Development (SQL in the logs)
├── Dockerfile              ← image build
├── Booky.Api.http          ← requests you can run from the IDE
│
├── Controllers/            ← HTTP layer: accept requests, return responses
├── Services/               ← business logic outside HTTP (currently ReportService)
├── DTO/                    ← request and response shapes (what the client sees)
├── Entities/               ← database table classes
├── Data/                   ← BookyDbContext: database access and model configuration
├── Migrations/             ← history of database schema changes
├── Validation/             ← FluentValidation validators + the filter that runs them
├── Filters/                ← ActionTimingFilter (measures action time) and its settings
├── Paging/                 ← ToPagedResponseAsync and a safe search pattern
├── Auth/                   ← roles, claims, policies, JWT, StoreAccessHandler, admin creation
├── Errors/                 ← custom exceptions + the global handler
├── Middleware/             ← CorrelationIdMiddleware
└── OpenApi/                ← the Authorize button in Swagger
```

### Layers and dependencies

```
         ┌──────────────────────────────┐
HTTP ──► │ Controllers                  │  accept DTOs, check access, return DTOs
         └──────┬───────────────┬───────┘
                │               │
                ▼               ▼
         ┌────────────┐   ┌────────────┐
         │ Services   │   │ Auth       │  ReportService / policies, StoreAccessHandler, JwtTokenService
         └─────┬──────┘   └────────────┘
               ▼
         ┌──────────────────────────────┐
         │ Data (BookyDbContext)        │  EF Core: LINQ → SQL
         │ Entities                     │
         └──────────────┬───────────────┘
                        ▼
                   PostgreSQL
```

Some parts work for every request without touching the controllers: `Middleware/`, `Errors/` (the handler), `Validation/` (the filter) and logging.

Most controllers use `BookyDbContext` directly. That is fine for CRUD, where a separate layer would add nothing. A service was introduced where the logic grew larger (reports).

### Entities and DTOs: why there are two sets of classes

| | Entity (`Entities/`) | DTO (`DTO/`) |
|---|---|---|
| What it is | a table row | the shape of a request or response |
| Who sees it | only the server and database | the client |
| Example | `Seller` with `UserId`, `User`, `Store` | `SellerResponse` with `Email` and no internal references |

Why they are separate:
- the client cannot set extra fields (such as `Id` or `IsActive` on creation);
- tables can change without breaking the API, and the other way round;
- navigation properties (`Book.Category.Books...`) do not end up in JSON as an endless loop;
- internal data (the password hash in `IdentityUser`) does not leak.

Requests are named `Create...Request` and `Update...Request`; responses are named `...Response`. Request bodies and responses are `record` types, while query parameters (`PageQuery`, `BookQuery`, `ReportQuery`) are classes.

---

## 5. Running with Docker Compose

```
            ┌──────────────── docker compose (project booky) ─────────────────┐
            │                                                                 │
browser /   │   ┌─────────────────────┐            ┌─────────────────────┐    │
Postman ────┼──►│ api                 │──────────► │ db                  │    │
127.0.0.1:  │   │ ASP.NET Core :8080  │ Host=db    │ postgres:17 :5432   │    │
5080        │   │ image: Dockerfile   │            │ volume pgdata       │    │
            │   └─────────────────────┘            └─────────────────────┘    │
            │        depends_on: db healthy (pg_isready)                      │
            └─────────────────────────────────────────────────────────────────┘
```

- **`db`** is the official PostgreSQL 17 image. The data lives in the `pgdata` Docker volume and survives restarts. No port is exposed: only `api` connects to the database, over the internal network, using the name `db`.
- **The healthcheck** runs `pg_isready` every 3 seconds. `api` starts only when the database is **ready to accept connections**, not merely running.
- **`api`** is built from `src/Booky.Api/Dockerfile`. Its port mapping is `127.0.0.1:5080 → 8080`, so it is reachable only from this machine.
- **Secrets** come from `.env` through `${BOOKY_...}`. The `:-` syntax supplies a default value for a local demo if a variable is not set. Do not use these defaults outside your local machine.
- Variables such as `ConnectionStrings__Booky` set `ConnectionStrings:Booky`: in environment variables, a double underscore stands for `:` in ASP.NET configuration.

### Dockerfile: a two-stage build

```dockerfile
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build      ← stage 1: full SDK, compilation
COPY Booky.Api.csproj ./
RUN dotnet restore                                   ← packages in their own layer (cache)
COPY . ./
RUN dotnet publish --no-restore -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:11.0            ← stage 2: runtime only
COPY --from=build --chown=app:app /app ./
RUN mkdir logs && chown app:app logs
USER $APP_UID                                        ← not root
ENTRYPOINT ["dotnet", "Booky.Api.dll"]
```

- **Two stages:** the final image contains only the runtime and the compiled application, without the SDK or source code. The image is smaller and safer.
- **`.csproj` is copied separately**, before the rest of the code: if only the code changed, Docker takes `dotnet restore` from the cache.
- **`USER $APP_UID`:** the application does not run as root. If the API is compromised, the attacker has limited permissions.

### What happens at startup

```
1. Serilog bootstrap logger            ← logs even an error while reading configuration
2. Read configuration                  ← appsettings.json → appsettings.Development.json → environment variables
3. Register services in DI             ← builder.Services.Add...
4. Build the middleware pipeline       ← app.Use...
5. Database:ApplyMigrations = true     ← MigrateAsync: apply new migrations
6. IdentityBootstrap                   ← create the Viewer/Seller/SuperUser roles and the admin from settings
7. app.RunAsync()                      ← ValidateOnStart checks the options, then listen on port 8080
   on any startup error → Log.Fatal + exit
```

If the JWT key is missing or shorter than 32 characters, the application does not start.

`IdentityBootstrap` is idempotent: roles are created only if they do not exist, and the admin only if that email is not registered yet. If the email belongs to a user **without** the SuperUser role, the application does not start: otherwise someone could become an admin by registering that email in advance.

---

## 6. `Program.cs`: two halves

`Program.cs` consists of **service registration** (what the application can do) and the **pipeline** (the order in which a request is processed).

### Service registration (DI)

| Registration | What it provides |
|---|---|
| `AddSerilog(...)` | Serilog instead of the default logger; settings from `appsettings.json` |
| `AddOptions<ActionTimingOptions>()` | the slow action threshold, checked at startup |
| `AddControllers(...)` | controllers + the global `ActionTimingFilter` and `RequestValidationFilter` |
| `AddProblemDetails(...)` | error responses in ProblemDetails format, each with a `correlationId` |
| `AddExceptionHandler<GlobalExceptionHandler>()` | our exception handler |
| `AddValidatorsFromAssemblyContaining<...>()` | finds and registers all validators automatically |
| `AddDbContext<BookyDbContext>(UseNpgsql(...))` | the database context, scoped |
| `AddOptions<JwtOptions>().ValidateDataAnnotations().ValidateOnStart()` | JWT settings, checked at startup |
| `AddSingleton<JwtTokenService>()` | issues tokens |
| `AddAuthentication().AddJwtBearer()` + `TokenValidationParameters` | validates incoming tokens |
| `AddIdentityCore<IdentityUser>().AddRoles().AddEntityFrameworkStores().AddSignInManager()` | users and roles in our database |
| `AddAuthorizationBuilder().AddBookyPolicies()` | the CatalogRead/CatalogWrite/Sell/Reports policies |
| `AddSingleton<IAuthorizationHandler, StoreAccessHandler>()` | checks access to a specific store |
| `AddScoped<ReportService>()` | the report service |
| `AddOpenApi(...)` | the API description + the Bearer scheme |

### Service lifetimes

| Lifetime | How long it lives | Examples in the project | Why |
|---|---|---|---|
| **Singleton** | one instance for the whole application | `JwtTokenService`, `StoreAccessHandler` | they have no per-request state, so there is no reason to recreate them |
| **Scoped** | one instance per HTTP request | `BookyDbContext`, `UserManager`, `ReportService`, FluentValidation validators | `DbContext` tracks the entities of one request and is not thread-safe |
| **Transient** | a new instance every time it is requested from DI | not registered explicitly in the project | — |

The rule: a service must not depend on a service with a shorter lifetime (a singleton cannot hold a scoped `DbContext`).

When a seller is created, one transaction covers both the Identity tables and our own table, because `UserManager` and the controller receive **the same** scoped `BookyDbContext` within a request.

### Middleware pipeline: the order matters

```csharp
app.UseMiddleware<CorrelationIdMiddleware>();   // 1
app.UseSerilogRequestLogging(...);              // 2
app.UseExceptionHandler();                      // 3
app.UseStatusCodePages();                       // 4
app.MapOpenApi(); app.UseSwaggerUI(...);        // 5 (Development only)
app.UseHttpsRedirection();                      // 6
app.UseAuthentication();                        // 7
app.UseAuthorization();                         // 8
app.MapControllers();                           // 9
```

Middleware is nested like a Russian doll: the request travels from top to bottom, and the response travels back up through the same layers.

| # | What it does | Why it is here |
|---|---|---|
| 1 | CorrelationId: takes it from the `X-Correlation-Id` header or generates one, then adds it to `LogContext` and the response header | first, so that **all** logs of a request have the ID, even errors |
| 2 | Serilog writes one line per request: method, path, status, time, UserId | outside the error handler, so it sees the final status, including 500 |
| 3 | catches any exception thrown below and calls `GlobalExceptionHandler` | above everything that may throw |
| 4 | adds a ProblemDetails body to empty 401/403/404 responses | so that all errors have the same format |
| 5 | `/openapi/v1.json` and `/swagger` | Development only: the API schema is not exposed in production |
| 6 | redirects to HTTPS | standard; the container serves only HTTP, and this does not get in the way locally |
| 7 | reads the JWT from `Authorization: Bearer`, checks its signature and expiry, fills in `User` | before authorization: first "who are you" |
| 8 | checks `[Authorize]` and policies | after authentication: then "what are you allowed to do" |
| 9 | finds the controller by route and calls the action | at the very end |

---

## 7. The full life of a request

Example: a seller sends `POST /api/sales` with `{"bookId": 1, "quantity": 2}`.

```
Client
  │ POST /api/sales  Authorization: Bearer eyJ...
  ▼
[1] CorrelationIdMiddleware ── id = 3f2a..., LogContext.Push
[2] SerilogRequestLogging   ── starts the timer
[3] ExceptionHandler        ── try { ... }
[7] Authentication          ── signature ok, not expired → User: sub, role=Seller, store_id=4
[8] Authorization           ── [Authorize(Policy = Sell)] → Seller role? yes
[9] Routing → SalesController.Create
      │
      ├─ Model binding: JSON → CreateSaleRequest(BookId: 1, Quantity: 2)
      ├─ RequestValidationFilter → CreateSaleRequestValidator: BookId > 0, Quantity 1..1000 → ok
      │      (error → 400 ValidationProblemDetails, the action is not called)
      │
      ├─ Seller from the database by UserId → active? store 4   (inactive → 403)
      ├─ BookPrices.FindAsync(1, 4) → 2700                      (no price → BusinessRuleException → 400)
      ├─ new Sale { UnitPrice = 2700, StoreId = 4, SoldAt = UtcNow }
      ├─ SaveChangesAsync → INSERT INTO "Sales" ...
      ├─ logger.LogInformation("Sale {SaleId}: seller {SellerId} sold ...")
      └─ 201 Created + SaleResponse + Location header: /api/sales/7
  ▲
[3] no exceptions
[2] log: "HTTP POST /api/sales responded 201 in 12.3 ms"  (+ CorrelationId, UserId)
[1] X-Correlation-Id header: 3f2a...
  │
Client
```

If an exception is thrown somewhere inside, it travels up to [3]. `GlobalExceptionHandler` determines the status, writes a log entry and returns ProblemDetails. See section 10 for details.

---

## 8. Data model

### Relationships

```
Category 1 ──< Book >──< Author                (book–author: many to many, AuthorBook table)
                 │
                 1
                 │
Book 1 ──< BookPrice >── 1 Store               (price: key (BookId, StoreId))

IdentityUser 1 ── 1 Seller >── 1 Store         (a seller works in one store)

Seller 1 ──< Sale
Store  1 ──< Sale                              (a sale references a seller, a store and a book)
Book   1 ──< Sale

notation:  1 ──< "one to many",  >──< "many to many"
```

Entity fields:

| Entity | Fields |
|---|---|
| `Category` | Id, Name |
| `Author` | Id, FirstName, LastName, Bio |
| `Book` | Id, Title, Description, ISBN, CategoryId, Authors |
| `Store` | Id, Name, Address |
| `BookPrice` | BookId + StoreId (composite key), Price |
| `Seller` | Id, UserId (unique), StoreId, FirstName, LastName, IsActive, HiredAt |
| `Sale` | Id, SellerId, StoreId, BookId, Quantity, UnitPrice `numeric(10,2)`, SoldAt |

The same as a list:

| Relationship | Type | On delete | Meaning |
|---|---|---|---|
| Category → Book | 1 : many | **Restrict** | a category that has books cannot be deleted (409) |
| Author ↔ Book | many : many | cascades only in the `AuthorBook` join table | a book can have several authors, and an author several books |
| Book + Store → BookPrice | composite key `(BookId, StoreId)` | **Cascade** | one price per book–store pair; a duplicate → 409 |
| IdentityUser → Seller | 1 : 1, unique `UserId` | **Restrict** | the login account and the seller's business data are separate |
| Store → Seller | 1 : many | **Restrict** | a store that has sellers cannot be deleted (409) |
| Seller / Store / Book → Sale | 1 : many | **Restrict** | sales are history and must not be lost through a cascade |

### Identity tables
`IdentityDbContext<IdentityUser>` adds the standard tables: `AspNetUsers` (email, password hash, failed login counter, lockout), `AspNetRoles`, `AspNetUserRoles` and supporting tables. Passwords are stored only as **hashes**, not as readable text.

### Key decisions in the model

- **The price is separate from the book** (`BookPrice`): a book has different prices in different stores.
- **`Sale.UnitPrice` is a snapshot of the price:** changing a price does not rewrite sales history.
- **`Sale.StoreId` is stored separately** even though `Seller.StoreId` exists: a seller may be transferred, but the sale stays with its store.
- **Sellers are soft-deleted** (`IsActive = false`): sales reference them, so the record stays, but a dismissed seller cannot log in or sell.
- **`decimal` for money**, with sale prices stored as `numeric(10,2)`: this avoids the binary rounding errors of `double`.
- **Time is in UTC** (`timestamptz`): the same regardless of the server's time zone.
- **Indexes** on `Sales(StoreId, SoldAt)` and `Sales(SellerId, SoldAt)`: they support queries such as "a store's sales for a period" in `/api/sales` and the reports.

### Migrations

A migration is a C# file containing a schema change (`Up` applies it, `Down` reverts it). EF creates it by comparing the model in the code with the `BookyDbContextModelSnapshot.cs` snapshot.

| Migration | What it did |
|---|---|
| `InitialCreate` | the catalogue: categories, authors, books, stores, prices |
| `RestrictCategoryDelete` | prevents deleting a category that has books |
| `AddIdentitySchema` | the Identity tables |
| `AddSellersAndSales` | sellers and sales, relationships, indexes |

To create one: `dotnet ef migrations add Name --project src/Booky.Api --startup-project src/Booky.Api`.
To apply them: in Docker this happens automatically at startup (`Database:ApplyMigrations`); locally, use `dotnet ef database update`.

---

## 9. Authentication and authorization

**Authentication** is "who are you" (checking the token). **Authorization** is "what are you allowed to do" (roles, policies, store).

### Getting a token

```
POST /api/auth/register  {email, password}  → 201, a user with the Viewer role
POST /api/auth/login     {email, password}  → 200 { accessToken, tokenType: "Bearer", expiresIn: 3600 }
```

Login (`AuthController.Login`):
1. Find the user by email. Not found → 401 "Invalid email or password."
2. `CheckPasswordSignInAsync(..., lockoutOnFailure: true)`: a wrong password increases a counter; after 5 failures the account is locked for a while → also 401.
3. For the Seller role, load the `Seller` record from the database. Inactive → 401. Otherwise take its `StoreId`.
4. `JwtTokenService.Create` signs the token.

The response is **the same** for an unknown email, a wrong password, a locked account and a dismissed seller. This makes it harder to discover registered emails (user enumeration). The failed attempt is recorded in the log.

### Inside the JWT

```
header.payload.signature

payload:
{
  "sub": "8b1c...",               ← UserId (BookyClaims.UserId)
  "email": "seller@booky.local",
  "role": "Seller",               ← there may be several
  "store_id": 4,                  ← sellers only
  "iss": "booky-api", "aud": "booky-clients",
  "exp": ...                      ← lifetime: 60 minutes
}
signature = HMAC-SHA256(header.payload, BOOKY_JWT_KEY)
```

- The token is **signed but not encrypted**: its payload can be read on jwt.io. It cannot be forged, because a valid signature requires the key.
- Every request checks the signature, issuer, audience, algorithm (HS256 only) and expiry (with a 30-second tolerance).
- `MapInboundClaims = false`: claims keep their short names (`sub`, `role`) instead of being turned into long Microsoft URIs.
- The token is **stateless**: the server does not store it and cannot revoke it. That is why a sale checks the seller in the database.

### Roles and policies

| Policy | Roles | Where |
|---|---|---|
| `CatalogRead` | Viewer, Seller, SuperUser | reading the catalogue |
| `CatalogWrite` | SuperUser | changing the catalogue, managing sellers |
| `Sell` | Seller | `POST /api/sales` |
| `Reports` | SuperUser, Seller | reading sales and reports |

Controllers refer to a **policy** (`[Authorize(Policy = BookyPolicies.Sell)]`), not to roles. If a rule changes ("a Manager role can also see reports"), the role list is updated once in `BookyPolicies` rather than in every controller.

### Access to a specific store (resource-based)

The attribute knows only the role and runs before the action. Which store was requested is known only inside the action. So the action calls:

```csharp
authorizationService.AuthorizeAsync(User, storeId, new StoreAccessRequirement())
```

`StoreAccessHandler`: a SuperUser has access to every store; a Seller only if the `store_id` in the token matches the requested store; otherwise access is denied → `Forbid()` → 403.

### 401 and 403

| Status | When |
|---|---|
| **401** Unauthorized | no token, a damaged or expired token, or a failed login |
| **403** Forbidden | the token is valid but access is not allowed: a Viewer writes to the catalogue, a seller looks at another store |

---

## 10. Error handling

### Custom exceptions

```
Exception
└── AppException (abstract)       ← holds StatusCode and Title
    ├── NotFoundException         404 Resource not found
    ├── ConflictException         409 Conflict
    ├── BusinessRuleException     400 Business rule violated
    └── UnauthorizedException     401 Unauthorized access
```

A controller writes `throw new NotFoundException("Book with ID 999 not found.")` instead of building the response by hand. Each exception **knows its own status**, so the handler does not need code for every type. Adding a new exception does not require changing the handler (the Open/Closed principle).

### The path of an error

```
throw in a controller
   ↓ travels up through the middleware
UseExceptionHandler catches it
   ↓
GlobalExceptionHandler.Describe(exception):
   AppException                         → its StatusCode
   DbUpdateConcurrencyException         → 409
   Postgres 23505 (unique) / 23503 (FK) → 409 + a clear message from ConstraintMessages
   NpgsqlException.IsTransient          → 503 (the database is temporarily unavailable)
   BadHttpRequestException              → its status
   anything else                        → 500, details hidden
   ↓
log: 4xx → Warning (client error), 5xx → Error with a stack trace (server error)
   ↓
ProblemDetails → to the client
```

### Response format (ProblemDetails, RFC 9457)

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.5",
  "title": "Resource not found",
  "status": 404,
  "detail": "Book with ID 999 not found.",
  "instance": "/api/books/999",
  "traceId": "00-4bf9...-01",
  "correlationId": "e069b161203b462bbadf28be81b9b13d"
}
```

- Validation errors are returned as `ValidationProblemDetails` with an `errors: { "Field": ["message"] }` field.
- On a 500, the client sees only "An unexpected error occurred. Use traceId...". The stack trace is available only in the logs (and in the `exception` field in Development).
- The `correlationId` in the response matches the ID in the logs, so you can use it to find every log line for that request.

### Database errors → 409
Delete restrictions (`Restrict`) and uniqueness are enforced by **the database itself**. EF receives the Postgres error, and the handler uses the constraint name (`FK_Sales_Books_BookId`) to find a clear message: "The book has sales and cannot be deleted." This avoids the race where another request adds a record between the check and the save.

---

## 11. Logging (Serilog)

```
[18:35:32 INF] 14ac28cc61cd4d9d8ab079d1e8affd53 Booky.Api.Controllers.SalesController: Sale 7: seller 5 sold 2 of book 1 in store 4
  time    level  CorrelationId                  SourceContext (category)           message
```

- **Destinations:** the console (visible in `docker compose logs api`) and the file `logs/booky-YYYYMMDD.log` in compact JSON format, with a new file every day and 7 files kept.
- **Levels:** Information by default; ASP.NET Core and EF noise is limited to Warning. EF's SQL log is enabled in Development (`Microsoft.EntityFrameworkCore.Database.Command: Information`).
- **`ILogger<T>`** comes from DI; `T` (for example `SalesController`) becomes the log category, `SourceContext`.
- **Templates, not interpolation:** `LogInformation("Sale {SaleId}", sale.Id)` stores `SaleId` as a separate, searchable field. `$"Sale {sale.Id}"` would produce plain text.
- **One line per request** from `UseSerilogRequestLogging`, enriched with the `UserId` from the token.
- **CorrelationId** is on every line logged during a request, through `LogContext` (enabled by `Enrich.FromLogContext()`).
- **The bootstrap logger** writes to the console before configuration is read, so startup errors are not lost.

---

## 12. Search, paging and custom MVC filters

**The lists** of books, authors, stores and categories accept `search`, `page` and `pageSize` (1..100); books also have filters and sorting. The response:

```json
{ "items": [ ... ], "page": 1, "pageSize": 20, "totalCount": 57, "totalPages": 3 }
```

They all follow the same pattern: `AsQueryable()` → a `Where` for each filter provided → `OrderBy` ending with a unique key → projection to a DTO → `ToPagedResponseAsync` (SQL `COUNT(*)` + `LIMIT/OFFSET`). Search uses `ILIKE '%...%'` with `%` and `_` escaped. This is all custom code, without OData or similar libraries.

**MVC filters** are code that runs before and after a controller action, inside MVC (unlike middleware, they know the controller, action and arguments). Both of ours are global:

| Filter | What it does |
|---|---|
| `ActionTimingFilter` | times the action; at `Filters:SlowActionMs` (500 ms) or more → a Warning, "Slow action ... took N ms" |
| `RequestValidationFilter` | runs FluentValidation on the arguments; errors → 400 |

## 12a. Validation

There are two levels:

1. **Model binding** (ASP.NET): the JSON or query value could not be converted to the type (`"abc"` to `int`, or an invalid `DateOnly`) → an error in ModelState.
2. **FluentValidation:** rules for the contents of the request.

```csharp
public sealed class CreateSaleRequestValidator : AbstractValidator<CreateSaleRequest>
{
    public CreateSaleRequestValidator()
    {
        RuleFor(request => request.BookId).GreaterThan(0);
        RuleFor(request => request.Quantity).InclusiveBetween(1, 1000)
            .WithMessage("Quantity must be between 1 and 1000.");
    }
}
```

They are run by **`RequestValidationFilter`**, a global action filter. Before each controller action, it looks for an `IValidator<ArgumentType>` in DI for each argument, validates it and adds any errors to ModelState. If there are errors, it returns 400 immediately and the action is not called. The controllers contain no code that calls validators.

What validators do **not** check: anything that needs the database (whether a store or a price exists). The controller does that, because request validators should not query the database.

---

## 13. Endpoints

| Method and path | Policy | What it does |
|---|---|---|
| `GET /health` | — | checks that the API is alive |
| `POST /api/auth/register` | — | registration (Viewer role) |
| `POST /api/auth/login` | — | login, issues a JWT |
| `GET /api/categories`, `/{id}` | CatalogRead | categories; the list accepts `search`, `page`, `pageSize` |
| `POST/PUT/DELETE /api/categories...` | CatalogWrite | changing categories |
| `GET/POST/PUT/DELETE /api/authors...` | Read / Write | authors |
| `GET/POST/PUT/DELETE /api/books...` | Read / Write | books (with `authorIds`); the list accepts `search`, `categoryId`, `authorId`, `storeId`, `minPrice`, `maxPrice`, `sortBy`, `descending`, `page`, `pageSize` |
| `GET/POST/PUT/DELETE /api/stores...` | Read / Write | stores |
| `GET /api/stores/{id}/books` | CatalogRead | a store's books with prices |
| `GET/POST/PUT/DELETE /api/book-prices...` | Read / Write | prices, key `/{bookId}/{storeId}` |
| `GET/POST/PUT/DELETE /api/sellers...` | CatalogWrite | sellers; DELETE = deactivation |
| `POST /api/sales` | Sell | records a sale |
| `GET /api/sales`, `/{id}` | Reports | sales (a seller sees only their own store) |
| `GET /api/reports/sales-by-store` | Reports | revenue by store |
| `GET /api/reports/top-books` | Reports | top books |
| `GET /api/reports/sales-by-seller` | Reports | revenue by seller |
| `GET /api/reports/revenue-by-day` | Reports | revenue by day |
| `GET /api/diagnostics/error` | — | a test 500, Development only |
| `GET /api/diagnostics/slow?ms=700` | — | a slow action for checking `ActionTimingFilter`, Development only |
| `/swagger`, `/openapi/v1.json` | — | documentation, Development only |

REST conventions in the project: `POST` that creates a catalogue item, seller or sale → 201 + a `Location` header (`CreatedAtAction`), `PUT` and `DELETE` → 204 with no body, `GET` → 200; routes are plural and in kebab-case (`book-prices`); `{id:int}` is a route constraint, so `/api/books/abc` returns 404.

The project deliberately has no `[ProducesResponseType]` attributes. They only describe possible responses for Swagger/OpenAPI and do not affect how the API behaves. Without them, Swagger shows only a 200 response with no schema for most actions; errors are still returned as ProblemDetails.

---

## 14. Configuration and secrets

ASP.NET builds the configuration from several sources, each overriding the previous one:

```
appsettings.json → appsettings.{Environment}.json → User Secrets (Development only, local) → environment variables
```

| Setting | Where it is set |
|---|---|
| Serilog, `Jwt:Issuer/Audience/LifetimeMinutes` | `appsettings.json` (not secret, in Git) |
| `ConnectionStrings:Booky` | Docker: from `.env` through compose; locally: User Secrets |
| `BookyAdmin:Email/Password` | the same |
| `Jwt:SigningKey` | Docker: `.env` → `BOOKY_JWT_KEY`; locally: User Secrets |

- **`.env` is in `.gitignore`**; Git contains only the `.env.example` template, with no passwords or keys. The demo defaults in `compose.yaml` are for local use only.
- **Options pattern:** the `Jwt` section is bound to the `JwtOptions` class, which has `[Required]` and `[MinLength(32)]` attributes. `ValidateOnStart` checks them at startup, so with a bad key the application does not start, rather than failing later at the first login.
- **`ASPNETCORE_ENVIRONMENT=Development`** in compose enables Swagger, the `exception` field in 500 responses and SQL logs. Use `Production` in production.

---

## 15. Development tools

| Tool | How to use it |
|---|---|
| Swagger UI | `http://localhost:5080/swagger` → `POST /api/auth/login` → copy the `accessToken` into **Authorize** |
| Postman | import `docs/Booky API.postman_collection.json`, admin password in the `adminPassword` variable, run the folders from top to bottom |
| `.http` file | `src/Booky.Api/Booky.Api.http`: send requests directly from Rider or VS Code |
| SeedDemo | `dotnet run --file scripts/SeedDemo.cs`: demo catalogue, sellers, sales |
| Logs | `docker compose logs api -f` |
| Migrations | `dotnet ef migrations add ...` (the tool is in `dotnet-tools.json`; run `dotnet tool restore`) |
| Build | `dotnet build Booky.slnx` |

Main commands:

```sh
docker compose up --build -d     # build and start
docker compose ps                # container status
docker compose logs api -f       # API logs
docker compose down              # stop (data stays in the volume)
docker compose down -v           # stop and delete the database
```

---

## 16. What the project does not have

| Missing | Why / what would come next |
|---|---|
| Automated tests | not part of the assignment, and there was not enough time. Next step: integration tests with `WebApplicationFactory` + Testcontainers and a real Postgres |
| Paging for sellers and sales | there are few sellers, and sales have their own date and store filters; it can be added with the same `ToPagedResponseAsync` |
| Keyset paging and full-text search | offset paging and `ILIKE` are enough for this catalogue; for large volumes, cursors and a `pg_trgm` / `tsvector` index |
| Refresh tokens and token revocation | the access token lives for 60 minutes; critical operations (sales) are checked against the database |
| Interfaces for services | there is only one implementation; they would be needed for tests with mocks |
| HTTPS inside the container | this is a local learning project; in production, a reverse proxy usually terminates TLS |
| Backdated sales | the server sets `SoldAt`, so the client cannot fake the time of a sale |

---

## 17. Glossary

| Term | In plain words |
|---|---|
| **DI (dependency injection)** | a class does not create its dependencies; it receives them from a container through its constructor |
| **Middleware** | a layer that requests and responses pass through |
| **Action filter** | code that runs before or after a controller action and knows the controller and arguments |
| **Entity** | a class that corresponds to a table |
| **DTO** | a class describing the shape of an API request or response |
| **ORM** | a library that translates work with objects into SQL (EF Core) |
| **`IQueryable`** | a description of a query that EF turns into SQL when it runs |
| **Migration** | a file containing a database schema change |
| **Foreign key (FK)** | a reference from one table to a row in another |
| **Restrict / Cascade** | when a parent is deleted: forbid it / delete its children too |
| **Soft delete** | marking a record as inactive instead of deleting it |
| **Transaction** | a group of changes that is "all or nothing" |
| **JWT** | a signed token containing data about the user |
| **Claim** | one statement in a token: `role = Seller`, `store_id = 4` |
| **Policy** | a named access rule (`Sell`, `Reports`) |
| **ProblemDetails** | the standard JSON error format (RFC 9457) |
| **CorrelationId** | a request ID shared by all of its logs |
| **Idempotency** | running something again gives the same result, without duplicates |
| **Scoped / Singleton / Transient** | service lifetime: per request / per application / per resolution |
