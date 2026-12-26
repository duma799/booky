# Booky API

[English](README.md) | **Русский**

REST API книжного каталога на ASP.NET Core, EF Core и PostgreSQL. В каталоге есть категории, авторы, книги, магазины и цены. Цены хранятся по паре `(BookId, StoreId)`, поэтому у одной книги могут быть разные цены в разных магазинах. Продавцы продают книги в своём магазине, а отчёты считают выручку по магазинам, книгам, продавцам и дням.

## Роли и доступ

Вход через `POST /api/auth/login` возвращает JWT. Токен передаётся в заголовке `Authorization: Bearer <token>`.

| Роль | Как получить | Что может |
|---|---|---|
| `Viewer` | публичная регистрация `POST /api/auth/register` | читать каталог |
| `Seller` | создаёт `SuperUser` через `POST /api/sellers` | читать каталог, продавать в своём магазине, смотреть продажи и отчёты своего магазина |
| `SuperUser` | создаётся при запуске (`admin@booky.local`) | всё, включая продавцов и отчёты по всем магазинам |

В токене продавца есть claim `store_id`. Продажа берёт продавца и его магазин из базы, поэтому перевод в другой магазин и увольнение действуют сразу. Уволенный продавец (`DELETE /api/sellers/{id}`, флаг `IsActive = false`) не может войти. Его продажи остаются в истории.

Ошибки приходят в формате ProblemDetails (RFC 9457) с полями `traceId` и `correlationId`.

## Списки: поиск, фильтры, пагинация

Списки категорий, авторов, книг и магазинов возвращают страницу:

```json
{ "items": [ ... ], "page": 1, "pageSize": 20, "totalCount": 57, "totalPages": 3 }
```

- У всех: `search` (часть текста, без учёта регистра), `page` (с 1), `pageSize` (1..100, по умолчанию 20).
- У книг ещё: `categoryId`, `authorId`, `storeId` (продаётся в магазине), `minPrice`, `maxPrice`, `sortBy=id|title`, `descending=true`. Пример: `GET /api/books?search=война&storeId=1&maxPrice=3000&sortBy=title&page=2&pageSize=10`.

Методы контроллеров, которые выполняются дольше `Filters:SlowActionMs` (по умолчанию 500 мс), пишут Warning в лог. Проверка в Development: `GET /api/diagnostics/slow?ms=700`.

## Продажи и отчёты

- `POST /api/sales` (Seller): `{ "bookId": 1, "quantity": 2 }`. Цена копируется из цены книги в магазине продавца в момент продажи. Если цены нет, ответ `400`.
- `GET /api/sales?from&to&storeId`, `GET /api/sales/{id}`: продавец видит только свой магазин, `SuperUser` видит все.
- `GET /api/reports/sales-by-store`, `top-books`, `sales-by-seller`, `revenue-by-day`. Параметры: `from` и `to` в формате `YYYY-MM-DD` (по умолчанию последние 30 дней, период не больше года), `storeId`, `limit` для `top-books` (1..100, по умолчанию 10). Запрос продавца по чужому магазину возвращает `403`.

## Запуск после клонирования

Понадобится запущенный Docker с Compose. Выполняйте команды из корня репозитория.

```sh
docker compose up --build -d
```

Настраивать ничего не нужно: в `compose.yaml` есть значения по умолчанию для локального показа. Админ: `admin@booky.local`, пароль `Admin123!`.

Чтобы задать свои значения, скопируйте `.env.example` в `.env` и заполните его **до первого запуска**. Пароль базы состоит из букв и цифр. В пароле администратора минимум 6 символов: заглавная и строчная буквы, цифра и спецсимвол. `BOOKY_JWT_KEY` не короче 32 символов, например `openssl rand -base64 48`. Вне локальной машины значения по умолчанию использовать нельзя.

Compose запустит PostgreSQL, а API применит миграции, создаст роли и учётную запись `SuperUser` по этим настройкам. Повторный запуск с тем же email сохраняет существующую учётную запись и её пароль. Файл `.env` исключён из Git, данные PostgreSQL сохраняются в Docker-томе.

После запуска откройте [Swagger UI](http://localhost:5080/swagger/index.html) и войдите через `POST /api/auth/login` с email и паролем администратора. Скопируйте `accessToken` в **Authorize**. Состояние API проверяется по [localhost:5080/health](http://localhost:5080/health), а журнал запуска доступен через `docker compose logs api`. Для остановки используйте `docker compose down`.

## Запуск из Rider или через .NET CLI

Для запуска API на хосте используйте .NET 11 SDK и доступный PostgreSQL. Задайте строку подключения, параметры администратора и ключ JWT в User Secrets проекта `src/Booky.Api`.

```sh
dotnet user-secrets set 'ConnectionStrings:Booky' 'Host=localhost;Database=booky;Username=booky;Password=LOCAL_DB_PASSWORD' --project src/Booky.Api
dotnet user-secrets set 'BookyAdmin:Email' 'admin@booky.local' --project src/Booky.Api
dotnet user-secrets set 'BookyAdmin:Password' 'LOCAL_ADMIN_PASSWORD' --project src/Booky.Api
dotnet user-secrets set 'Jwt:SigningKey' 'LOCAL_JWT_KEY_AT_LEAST_32_CHARACTERS' --project src/Booky.Api
dotnet tool restore
dotnet ef database update --project src/Booky.Api --startup-project src/Booky.Api -- --environment Development
dotnet run --project src/Booky.Api --launch-profile http
```

Подставьте параметры своего PostgreSQL, пароль администратора и ключ JWT (не короче 32 символов). Для запуска из Rider после миграций выберите профиль `http`.

## Демонстрационные данные

Оставьте API запущенным. При наличии .NET 11 SDK выполните в другом терминале из корня репозитория:

```sh
dotnet run --file scripts/SeedDemo.cs
```

Введите email и пароль локального `SuperUser`. Команда добавит одну книгу с автором и категорией, два магазина и цены `2500` и `3000`. В каждом магазине появится продавец (`seller.kentron@booky.local` и `seller.arabkir@booky.local`, пароль `Seller123!` или значение `BOOKY_DEMO_SELLER_PASSWORD`) с несколькими продажами, чтобы отчёты не были пустыми. Команда напечатает фактические ID, пути и выручку для проверки. При повторном запуске она использует существующие записи и не дублирует продажи.

Для показа войдите через `POST /api/auth/login` и вставьте `accessToken` в **Authorize** в Swagger. Выполните `GET /api/stores/{id}/books` для обоих магазинов. Затем обновите одну цену через `PUT /api/book-prices/{bookId}/{storeId}` и снова прочитайте обе цены. С токеном `Viewer` этот `PUT` вернёт `403`, с токеном `SuperUser` — `204`.

Для отчётов выполните `GET /api/reports/sales-by-store` с токеном `SuperUser`. Выручка совпадёт с суммой, которую напечатала команда. С токеном продавца тот же запрос покажет только его магазин.

## Коллекция Postman

Импортируйте `docs/Booky API.postman_collection.json` (Postman → Import). Исходники той же коллекции в формате Postman v3 лежат в `docs/Booky API/`. Пароль администратора по умолчанию уже записан в переменной коллекции `adminPassword`, при своём `.env` поменяйте её. Выполните папки сверху вниз: Auth → каталог → Sellers → Sales → Reports → Errors → Cleanup. Созданные ID и токен продавца сохраняются в переменные коллекции.

