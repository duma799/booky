# Booky API

**English** | [Русский](README.ru.md)

A REST API for a bookstore catalogue, built with ASP.NET Core, EF Core and PostgreSQL. The catalogue holds categories, authors, books, stores and prices. Prices are stored per `(BookId, StoreId)` pair, so the same book can cost different amounts in different stores. Sellers sell books in their own store, and reports calculate revenue by store, book, seller and day.

For a detailed look at how the application works, see [Architecture](docs/ARCHITECTURE.md).

## Roles and access

Logging in through `POST /api/auth/login` returns a JWT. Send it in the `Authorization: Bearer <token>` header.

| Role | How to get it | What it can do |
|---|---|---|
| `Viewer` | public registration through `POST /api/auth/register` | read the catalogue |
| `Seller` | created by a `SuperUser` through `POST /api/sellers` | read the catalogue, sell in their own store, view their own store's sales and reports |
| `SuperUser` | created at startup (`admin@booky.local`) | everything except making sales, including managing sellers and viewing reports for all stores |

A seller's token contains a `store_id` claim. A sale takes the seller and their store from the database, so for sales a transfer to another store or a dismissal takes effect immediately. A dismissed seller (`DELETE /api/sellers/{id}`, flag `IsActive = false`) cannot log in. Their sales stay in the history.

Errors are returned as ProblemDetails (RFC 9457) with `traceId` and `correlationId` fields.

## Lists: search, filters and paging

The category, author, book and store lists return one page at a time:

```json
{ "items": [ ... ], "page": 1, "pageSize": 20, "totalCount": 57, "totalPages": 3 }
```

- All lists: `search` (part of the text, case-insensitive), `page` (from 1), `pageSize` (1..100, default 20).
- Books also accept: `categoryId`, `authorId`, `storeId` (sold in that store), `minPrice`, `maxPrice`, `sortBy=id|title`, `descending=true`. Example: `GET /api/books?search=war&storeId=1&maxPrice=3000&sortBy=title&page=2&pageSize=10`.

Controller actions that take at least `Filters:SlowActionMs` (500 ms by default) write a Warning to the log. To check this in Development, call `GET /api/diagnostics/slow?ms=700`.

## Sales and reports

- `POST /api/sales` (Seller): `{ "bookId": 1, "quantity": 2 }`. The price is copied from the book's price in the seller's store at the time of sale. If there is no price, the response is `400`.
- `GET /api/sales?from&to&storeId`, `GET /api/sales/{id}`: a seller sees only their own store, a `SuperUser` sees all stores.
- `GET /api/reports/sales-by-store`, `top-books`, `sales-by-seller`, `revenue-by-day`. Parameters: `from` and `to` in `YYYY-MM-DD` format (the last 30 days by default, one year at most), `storeId`, and `limit` for `top-books` (1..100, default 10). A seller who requests another store gets `403`.

## Running from a fresh clone

You need Docker with Compose, up and running. Run the commands from the repository root.

```sh
docker compose up --build -d
```

No setup is needed: `compose.yaml` contains default values for a local demo. The admin account is `admin@booky.local` with the password `Admin123!`.

To use your own values, copy `.env.example` to `.env` and fill it in **before the first run**. The database password should contain only letters and digits. The admin password needs at least 6 characters, including an uppercase letter, a lowercase letter, a digit and a special character. `BOOKY_JWT_KEY` must be at least 32 characters long, for example the output of `openssl rand -base64 48`. Do not use the default values anywhere except your local machine.

Compose starts PostgreSQL. The API then applies the migrations and creates the roles and the `SuperUser` account from these settings. Running it again with the same email keeps the existing account and its password. The `.env` file is excluded from Git, and PostgreSQL data is kept in a Docker volume.

Once it is running, open [Swagger UI](http://localhost:5080/swagger/index.html) and log in through `POST /api/auth/login` with the admin email and password. Copy the `accessToken` into **Authorize**. Check the API's health at [localhost:5080/health](http://localhost:5080/health), and view the startup log with `docker compose logs api`. To stop everything, use `docker compose down`.

## Running from Rider or the .NET CLI

To run the API directly on your machine, you need the .NET 11 SDK and a PostgreSQL server you can connect to. Set the connection string, admin account and JWT key in the User Secrets of the `src/Booky.Api` project.

```sh
dotnet user-secrets set 'ConnectionStrings:Booky' 'Host=localhost;Database=booky;Username=booky;Password=LOCAL_DB_PASSWORD' --project src/Booky.Api
dotnet user-secrets set 'BookyAdmin:Email' 'admin@booky.local' --project src/Booky.Api
dotnet user-secrets set 'BookyAdmin:Password' 'LOCAL_ADMIN_PASSWORD' --project src/Booky.Api
dotnet user-secrets set 'Jwt:SigningKey' 'LOCAL_JWT_KEY_AT_LEAST_32_CHARACTERS' --project src/Booky.Api
dotnet tool restore
dotnet ef database update --project src/Booky.Api --startup-project src/Booky.Api -- --environment Development
dotnet run --project src/Booky.Api --launch-profile http
```

Replace the placeholders with your own PostgreSQL settings, admin password and JWT key. To run from Rider after applying the migrations, choose the `http` profile.

## Demo data

Leave the API running. With the .NET 11 SDK installed, run this in another terminal from the repository root:

```sh
dotnet run --file scripts/SeedDemo.cs
```

Enter the email and password of your local `SuperUser`. The command adds one book with an author and a category, plus two stores with prices of `2500` and `3000`. Each store gets a seller (`seller.kentron@booky.local` and `seller.arabkir@booky.local`, password `Seller123!` or the value of `BOOKY_DEMO_SELLER_PASSWORD`) with a few sales, so the reports are not empty. The command prints the actual IDs, paths and revenue so you can check them. If you run it again, it uses the existing records and does not duplicate sales.

For a demo, log in through `POST /api/auth/login` and paste the `accessToken` into **Authorize** in Swagger. Call `GET /api/stores/{id}/books` for both stores. Then update one price through `PUT /api/book-prices/{bookId}/{storeId}` and read both prices again. With a `Viewer` token this `PUT` returns `403`; with a `SuperUser` token it returns `204`.

For reports, call `GET /api/reports/sales-by-store` with a `SuperUser` token. If the database contains only demo data, the revenue matches the total of the amounts printed by the command. With a seller's token, the same request shows only their store.

## Postman collection

Import `docs/Booky API.postman_collection.json` (Postman → Import). The source of the same collection, in Postman v3 format, is in `docs/Booky API/`. The default admin password is already set in the `adminPassword` collection variable; change it if you use your own `.env`. Run the folders from top to bottom: Auth → catalogue → Sellers → Sales → Reports → Errors → Cleanup. The created IDs and the seller's token are saved in collection variables.
