# Booky API: устройство приложения и стек

[English](ARCHITECTURE.md) | **Русский**

Обзор всего проекта целиком: из чего он состоит, как запускается, что происходит с запросом, как устроены данные, безопасность, ошибки и логи.

---

## 1. Что это за приложение

Booky — REST API книжного каталога сети магазинов.

- **Каталог:** категории, авторы, книги, магазины. У одной книги может быть **разная цена в разных магазинах**.
- **Пользователи и роли:** Viewer читает каталог, Seller продаёт в своём магазине, SuperUser управляет всем.
- **Продажи:** продавец оформляет продажу, цена фиксируется на момент продажи.
- **Отчёты:** выручка по магазинам, книгам, продавцам и дням.

Клиента (сайта или приложения) нет. API проверяют через Swagger UI, Postman или `.http`-файл.

---

## 2. Стек

| Технология | Версия | Зачем | Где в проекте |
|---|---|---|---|
| **.NET / C#** | .NET 11 | платформа и язык | весь код, `Booky.Api.csproj` (`net11.0`) |
| **ASP.NET Core** | 11 | веб-фреймворк: HTTP, маршрутизация, контроллеры, DI, middleware | `Program.cs`, `Controllers/` |
| **Entity Framework Core** | 11 | ORM: C#-классы ↔ таблицы, LINQ → SQL, миграции | `Data/`, `Entities/`, `Migrations/` |
| **Npgsql EF Core provider** | 11 | драйвер EF для PostgreSQL | `UseNpgsql(...)` в `Program.cs` |
| **PostgreSQL** | 17 | реляционная база данных | контейнер `db` в `compose.yaml` |
| **ASP.NET Core Identity** | 11 | пользователи, хеши паролей, роли, блокировка после неудачных входов | `IdentityDbContext`, `UserManager`, `SignInManager` |
| **JWT Bearer** | 11 | своя выдача и проверка JWT-токенов | `Auth/JwtTokenService.cs`, `AddJwtBearer()` |
| **FluentValidation** | 12 | правила валидации запросов отдельными классами | `Validation/` |
| **Serilog** | 11 (AspNetCore) | структурные логи в консоль и JSON-файл | `Program.cs`, `appsettings.json` |
| **Microsoft.AspNetCore.OpenApi** | 11 | генерирует описание API (`/openapi/v1.json`) | `AddOpenApi`, `OpenApi/BearerOpenApi.cs` |
| **Swashbuckle SwaggerUI** | 11 | веб-страница для ручных запросов (`/swagger`) | `UseSwaggerUI` |
| **Docker + Compose** | — | запуск API и базы одной командой | `compose.yaml`, `src/Booky.Api/Dockerfile` |
| **dotnet-ef** | 11 | CLI для миграций | `dotnet-tools.json` |
| **Postman** | — | коллекция запросов для проверки ментором | `docs/Booky API/`, `docs/Booky API.postman_collection.json` |

Почему так:
- **PostgreSQL**, а не SQLite: настоящая серверная база с внешними ключами, транзакциями и кодами ошибок (23503, 23505), на которые опирается обработка ошибок.
- **Свой JWT**, а не встроенный `AddBearerToken` из Identity: это попросил ментор. Встроенный токен непрозрачный, свой — стандартный JWT с нашими claims (`role`, `store_id`), его видно на jwt.io.
- **FluentValidation**, а не атрибуты `[Required]`: правила в одном месте, их легко читать и тестировать, можно делать сложные правила (диапазоны, зависимые поля).
- **Serilog**: структурные логи — значения пишутся отдельными полями, по ним можно искать.

---

## 3. Структура репозитория

```
booky/
├── Booky.slnx                    ← solution (новый XML-формат), один проект
├── compose.yaml                  ← Docker Compose: сервисы db и api
├── .env.example                  ← шаблон секретов (сам .env в .gitignore)
├── dotnet-tools.json             ← локальный инструмент dotnet-ef
├── README.md                     ← как запустить и проверить (на английском)
├── README.ru.md                  ← то же на русском
├── scripts/
│   └── SeedDemo.cs               ← демо-данные через HTTP API (dotnet run --file)
├── docs/
│   ├── ARCHITECTURE.md           ← этот документ на английском
│   ├── ARCHITECTURE.ru.md        ← этот файл
│   ├── Booky API/                ← коллекция Postman (v3, YAML)
│   └── Booky API.postman_collection.json  ← та же коллекция (v2.1, JSON) для импорта
└── src/Booky.Api/                ← само приложение
```

## 4. Структура проекта `src/Booky.Api`

```
src/Booky.Api/
├── Program.cs              ← точка входа: регистрация сервисов + конвейер запросов
├── appsettings.json        ← настройки (Serilog, Jwt)
├── appsettings.Development.json ← переопределения для Development (SQL в логах)
├── Dockerfile              ← сборка образа
├── Booky.Api.http          ← запросы прямо из IDE
│
├── Controllers/            ← HTTP-слой: принимают запросы, возвращают ответы
├── Services/               ← бизнес-логика вне HTTP (сейчас: ReportService)
├── DTO/                    ← формы запросов и ответов (что видит клиент)
├── Entities/               ← классы таблиц базы данных
├── Data/                   ← BookyDbContext: связь с базой, настройка модели
├── Migrations/             ← история изменений схемы базы
├── Validation/             ← валидаторы FluentValidation + фильтр, который их запускает
├── Filters/                ← ActionTimingFilter (замер времени методов) и его настройки
├── Paging/                 ← ToPagedResponseAsync и безопасный шаблон поиска
├── Auth/                   ← роли, claims, политики, JWT, StoreAccessHandler, создание админа
├── Errors/                 ← свои исключения + глобальный обработчик
├── Middleware/             ← CorrelationIdMiddleware
└── OpenApi/                ← кнопка Authorize в Swagger
```

### Слои и кто от кого зависит

```
         ┌──────────────────────────────┐
HTTP ──► │ Controllers                  │  принимают DTO, проверяют доступ, возвращают DTO
         └──────┬───────────────┬───────┘
                │               │
                ▼               ▼
         ┌────────────┐   ┌────────────┐
         │ Services   │   │ Auth       │  ReportService / политики, StoreAccessHandler, JwtTokenService
         └─────┬──────┘   └────────────┘
               ▼
         ┌──────────────────────────────┐
         │ Data (BookyDbContext)        │  EF Core: LINQ → SQL
         │ Entities                     │
         └──────────────┬───────────────┘
                        ▼
                   PostgreSQL
```

Сквозные вещи, которые работают для всех запросов, не трогая контроллеры: `Middleware/`, `Errors/` (обработчик), `Validation/` (фильтр), логирование.

Большинство контроллеров работают с `BookyDbContext` напрямую — для CRUD это нормально, отдельный слой там ничего не добавил бы. Сервис появился там, где логика стала большой (отчёты).

### Entity vs DTO — почему два набора классов

| | Entity (`Entities/`) | DTO (`DTO/`) |
|---|---|---|
| Что это | строка таблицы | форма запроса или ответа |
| Кто видит | только сервер и база | клиент |
| Пример | `Seller` с `UserId`, `User`, `Store` | `SellerResponse` с `Email`, без внутренних ссылок |

Зачем разделять:
- клиент не может прислать лишние поля (например, `Id` или `IsActive` при создании);
- можно менять таблицы, не ломая API, и наоборот;
- навигационные свойства (`Book.Category.Books...`) не уходят в JSON бесконечным циклом;
- не утекают внутренние данные (хеш пароля из `IdentityUser`).

Запросы — `Create...Request`, `Update...Request`; ответы — `...Response`. Все DTO — `record`.

---

## 5. Запуск: Docker Compose

```
            ┌───────────────── docker compose (проект booky) ─────────────────┐
            │                                                                 │
браузер /   │   ┌─────────────────────┐            ┌─────────────────────┐    │
Postman ────┼──►│ api                 │──────────► │ db                  │    │
127.0.0.1:  │   │ ASP.NET Core :8080  │ Host=db    │ postgres:17 :5432   │    │
5080        │   │ образ из Dockerfile │            │ том pgdata          │    │
            │   └─────────────────────┘            └─────────────────────┘    │
            │        depends_on: db healthy (pg_isready)                      │
            └─────────────────────────────────────────────────────────────────┘
```

- **`db`** — официальный образ PostgreSQL 17. Данные лежат в Docker-томе `pgdata` и переживают перезапуск. Порт наружу не открыт: к базе ходит только `api` по внутренней сети по имени `db`.
- **Healthcheck** `pg_isready` каждые 3 секунды. `api` стартует только когда база **готова принимать подключения**, а не просто запущена.
- **`api`** — собирается из `src/Booky.Api/Dockerfile`. Порт `127.0.0.1:5080 → 8080`: доступен только с этой машины.
- **Секреты** приходят из `.env` через `${BOOKY_...}`. Синтаксис `:-` подставляет значение по умолчанию для локального показа, если переменная не задана. Вне локальной машины эти значения использовать нельзя.
- Переменные вида `ConnectionStrings__Booky` — это настройка `ConnectionStrings:Booky`: двойное подчёркивание в переменных окружения заменяет `:` в конфигурации ASP.NET.

### Dockerfile: двухэтапная сборка

```dockerfile
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build      ← этап 1: полный SDK, компиляция
COPY Booky.Api.csproj ./
RUN dotnet restore                                   ← пакеты отдельным слоем (кэш)
COPY . ./
RUN dotnet publish --no-restore -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:11.0            ← этап 2: только runtime
COPY --from=build --chown=app:app /app ./
RUN mkdir logs && chown app:app logs
USER $APP_UID                                        ← не root
ENTRYPOINT ["dotnet", "Booky.Api.dll"]
```

- **Двухэтапная сборка:** в итоговый образ попадает только runtime и скомпилированное приложение, без SDK и исходников. Образ меньше и безопаснее.
- **`.csproj` копируется отдельно** до остального кода: если поменялся только код, Docker берёт `dotnet restore` из кэша.
- **`USER $APP_UID`:** приложение работает не от root. Если API взломают, у атакующего будут минимальные права.

### Что происходит при старте приложения

```
1. Bootstrap-логгер Serilog            ← чтобы залогировать даже ошибку чтения конфигурации
2. Чтение конфигурации                 ← appsettings.json → appsettings.Development.json → переменные окружения
3. Регистрация сервисов в DI           ← builder.Services.Add...
4. ValidateOnStart для JwtOptions      ← нет ключа или он короче 32 символов → приложение не стартует
5. Сборка конвейера middleware         ← app.Use...
6. Database:ApplyMigrations = true     ← MigrateAsync: применить новые миграции
7. IdentityBootstrap                   ← создать роли Viewer/Seller/SuperUser и админа из .env
8. app.RunAsync()                      ← слушать порт 8080
   при любой ошибке старта → Log.Fatal + выход
```

`IdentityBootstrap` идемпотентен: роли создаются, только если их нет; админ — только если такого email ещё нет. Если email занят пользователем **без** роли SuperUser, приложение не стартует: иначе можно было бы получить админа, зарегистрировавшись заранее.

---

## 6. `Program.cs`: две половины

`Program.cs` делится на **регистрацию сервисов** (что приложение умеет) и **конвейер** (порядок обработки запроса).

### Регистрация сервисов (DI)

| Регистрация | Что даёт |
|---|---|
| `AddSerilog(...)` | Serilog вместо стандартного логгера; настройки из `appsettings.json` |
| `AddControllers(o => o.Filters.Add<RequestValidationFilter>())` | контроллеры + глобальный фильтр валидации |
| `AddProblemDetails(...)` | ответы-ошибки в формате ProblemDetails, плюс `correlationId` в каждом |
| `AddExceptionHandler<GlobalExceptionHandler>()` | наш обработчик исключений |
| `AddValidatorsFromAssemblyContaining<...>()` | находит и регистрирует все валидаторы автоматически |
| `AddDbContext<BookyDbContext>(UseNpgsql(...))` | контекст базы, scoped |
| `AddOptions<JwtOptions>().ValidateDataAnnotations().ValidateOnStart()` | настройки JWT с проверкой при старте |
| `AddSingleton<JwtTokenService>()` | выдача токенов |
| `AddAuthentication().AddJwtBearer()` + `TokenValidationParameters` | проверка входящих токенов |
| `AddIdentityCore<IdentityUser>().AddRoles().AddEntityFrameworkStores().AddSignInManager()` | пользователи и роли в нашей базе |
| `AddAuthorizationBuilder().AddBookyPolicies()` | политики CatalogRead/CatalogWrite/Sell/Reports |
| `AddSingleton<IAuthorizationHandler, StoreAccessHandler>()` | проверка доступа к конкретному магазину |
| `AddScoped<ReportService>()` | сервис отчётов |
| `AddOpenApi(...)` | описание API + схема Bearer |

### Время жизни сервисов (lifetime)

| Lifetime | Сколько живёт | Примеры в проекте | Почему |
|---|---|---|---|
| **Singleton** | одна копия на всё приложение | `JwtTokenService`, `StoreAccessHandler` | без состояния, не зависят от запроса — нет смысла создавать заново |
| **Scoped** | одна копия на HTTP-запрос | `BookyDbContext`, `UserManager`, `ReportService`, валидаторы FluentValidation | `DbContext` хранит отслеживаемые сущности одного запроса и не потокобезопасен |
| **Transient** | новая копия при каждом обращении к DI | в проекте не используется | — |

Правило: сервис не должен зависеть от сервиса с более коротким lifetime (singleton не может держать scoped `DbContext`).

Транзакции при создании продавца работают для таблиц Identity и для нашей таблицы сразу, потому что `UserManager` и контроллер получают **один и тот же** scoped `BookyDbContext` в рамках запроса.

### Конвейер middleware — порядок важен

```csharp
app.UseMiddleware<CorrelationIdMiddleware>();   // 1
app.UseSerilogRequestLogging(...);              // 2
app.UseExceptionHandler();                      // 3
app.UseStatusCodePages();                       // 4
app.MapOpenApi(); app.UseSwaggerUI(...);        // 5 (только Development)
app.UseHttpsRedirection();                      // 6
app.UseAuthentication();                        // 7
app.UseAuthorization();                         // 8
app.MapControllers();                           // 9
```

Middleware вложены как матрёшка: запрос идёт сверху вниз, ответ — снизу вверх через те же слои.

| # | Что делает | Почему здесь |
|---|---|---|
| 1 | CorrelationId: берёт из заголовка `X-Correlation-Id` или генерирует, кладёт в `LogContext` и в заголовок ответа | самый первый, чтобы id был у **всех** логов запроса, даже у ошибок |
| 2 | Serilog пишет одну строку на запрос: метод, путь, статус, время, UserId | снаружи обработчика ошибок — видит итоговый статус, в том числе 500 |
| 3 | ловит любое исключение ниже и вызывает `GlobalExceptionHandler` | выше всего, где могут возникнуть исключения |
| 4 | пустым ответам 401/403/404 добавляет тело ProblemDetails | чтобы все ошибки были в одном формате |
| 5 | `/openapi/v1.json` и `/swagger` | только в Development: в продакшене схему API не светим |
| 6 | перенаправление на HTTPS | стандарт; в контейнере работает только HTTP, локально не мешает |
| 7 | читает JWT из `Authorization: Bearer`, проверяет подпись и срок, заполняет `User` | до авторизации: сначала «кто ты» |
| 8 | проверяет `[Authorize]` и политики | после аутентификации: потом «что тебе можно» |
| 9 | находит контроллер по маршруту и вызывает метод | в самом конце |

---

## 7. Жизненный цикл запроса целиком

Пример: продавец делает `POST /api/sales` с `{"bookId": 1, "quantity": 2}`.

```
Клиент
  │ POST /api/sales  Authorization: Bearer eyJ...
  ▼
[1] CorrelationIdMiddleware ── id = 3f2a..., LogContext.Push
[2] SerilogRequestLogging   ── засекает время
[3] ExceptionHandler        ── try { ... }
[7] Authentication          ── подпись ок, срок ок → User: sub, role=Seller, store_id=4
[8] Authorization           ── [Authorize(Policy = Sell)] → роль Seller? да
[9] Routing → SalesController.Create
      │
      ├─ Model binding: JSON → CreateSaleRequest(BookId: 1, Quantity: 2)
      ├─ RequestValidationFilter → CreateSaleRequestValidator: BookId > 0, Quantity 1..1000 → ок
      │      (ошибка → 400 ValidationProblemDetails, метод не вызывается)
      │
      ├─ Seller из базы по UserId → активен? магазин 4      (неактивен → 403)
      ├─ BookPrices.FindAsync(1, 4) → 2700                   (нет цены → BusinessRuleException → 400)
      ├─ new Sale { UnitPrice = 2700, StoreId = 4, SoldAt = UtcNow }
      ├─ SaveChangesAsync → INSERT INTO "Sales" ...
      ├─ logger.LogInformation("Sale {SaleId}: seller {SellerId} sold ...")
      └─ 201 Created + SaleResponse + заголовок Location: /api/sales/7
  ▲
[3] исключений нет
[2] лог: "HTTP POST /api/sales responded 201 in 12.3 ms"  (+ CorrelationId, UserId)
[1] заголовок X-Correlation-Id: 3f2a...
  │
Клиент
```

Если где-то внутри брошено исключение, оно поднимается до [3]. `GlobalExceptionHandler` определяет статус, пишет лог и возвращает ProblemDetails. Подробно — в разделе 10.

---

## 8. Модель данных

### Схема связей

```
Category 1 ──< Book >──< Author                (книга–автор: много ко многим, таблица AuthorBook)
                 │
                 1
                 │
Book 1 ──< BookPrice >── 1 Store               (цена: ключ (BookId, StoreId))

IdentityUser 1 ── 1 Seller >── 1 Store         (продавец работает в одном магазине)

Seller 1 ──< Sale
Store  1 ──< Sale                              (продажа ссылается на продавца, магазин и книгу)
Book   1 ──< Sale

обозначения:  1 ──< «один ко многим»,  >──< «много ко многим»
```

Поля сущностей:

| Сущность | Поля |
|---|---|
| `Category` | Id, Name |
| `Author` | Id, FirstName, LastName, Bio |
| `Book` | Id, Title, Description, ISBN, CategoryId, Authors |
| `Store` | Id, Name, Address |
| `BookPrice` | BookId + StoreId (составной ключ), Price |
| `Seller` | Id, UserId (уникальный), StoreId, FirstName, LastName, IsActive, HiredAt |
| `Sale` | Id, SellerId, StoreId, BookId, Quantity, UnitPrice `numeric(10,2)`, SoldAt |

Проще списком:

| Связь | Тип | При удалении | Смысл |
|---|---|---|---|
| Category → Book | 1 : много | **Restrict** | нельзя удалить категорию, в которой есть книги (409) |
| Author ↔ Book | много : много | каскад только в таблице связей `AuthorBook` | у книги несколько авторов, у автора несколько книг |
| Book + Store → BookPrice | составной ключ `(BookId, StoreId)` | — | одна цена на пару «книга–магазин»; повтор → 409 |
| IdentityUser → Seller | 1 : 1, уникальный `UserId` | **Restrict** | аккаунт входа отдельно, бизнес-данные продавца отдельно |
| Store → Seller | 1 : много | **Restrict** | нельзя удалить магазин с продавцами (409) |
| Seller / Store / Book → Sale | 1 : много | **Restrict** | продажи — история, их нельзя потерять каскадом |

### Таблицы Identity
`IdentityDbContext<IdentityUser>` добавляет стандартные таблицы: `AspNetUsers` (email, хеш пароля, счётчик неудачных входов, блокировка), `AspNetRoles`, `AspNetUserRoles` и служебные. Пароли хранятся только в виде **хеша** — восстановить пароль из базы нельзя.

### Важные решения в модели

- **Цена отдельно от книги** (`BookPrice`): у книги разные цены в разных магазинах.
- **`Sale.UnitPrice` — снимок цены:** смена цены не переписывает историю продаж.
- **`Sale.StoreId` хранится отдельно**, хотя есть `Seller.StoreId`: продавца могут перевести, а продажа остаётся в своём магазине.
- **Soft delete продавца** (`IsActive = false`): удалить нельзя (на него ссылаются продажи), но уволенный не может войти и продавать.
- **`decimal` для денег**, `numeric(10,2)` в базе: никаких ошибок округления, как у `double`.
- **Время в UTC** (`timestamptz`): одинаково независимо от часового пояса сервера.
- **Индексы** `Sales(StoreId, SoldAt)` и `Sales(SellerId, SoldAt)`: быстрые выборки «продажи магазина за период» для `/api/sales` и отчётов.

### Миграции

Миграция — C#-файл с изменением схемы (`Up` — применить, `Down` — откатить). EF создаёт её, сравнивая модель в коде со снимком `BookyDbContextModelSnapshot.cs`.

| Миграция | Что сделала |
|---|---|
| `InitialCreate` | каталог: категории, авторы, книги, магазины, цены |
| `RestrictCategoryDelete` | запрет удаления категории с книгами |
| `AddIdentitySchema` | таблицы Identity |
| `AddSellersAndSales` | продавцы и продажи, связи, индексы |

Создать: `dotnet ef migrations add Имя --project src/Booky.Api --startup-project src/Booky.Api`.
Применение: в Docker автоматически при старте (`Database:ApplyMigrations`), локально — `dotnet ef database update`.

---

## 9. Аутентификация и авторизация

**Аутентификация** — «кто ты» (проверка токена). **Авторизация** — «что тебе можно» (роли, политики, магазин).

### Как получить токен

```
POST /api/auth/register  {email, password}  → 201, пользователь с ролью Viewer
POST /api/auth/login     {email, password}  → 200 { accessToken, tokenType: "Bearer", expiresIn: 3600 }
```

Вход (`AuthController.Login`):
1. Ищем пользователя по email. Нет → 401 «Invalid email or password.»
2. `CheckPasswordSignInAsync(..., lockoutOnFailure: true)`: неверный пароль увеличивает счётчик; после 5 неудач аккаунт блокируется на время → тоже 401.
3. Если роль Seller: запись `Seller` из базы. Неактивен → 401. Иначе берём `StoreId`.
4. `JwtTokenService.Create` подписывает токен.

На «нет email», «неверный пароль», «заблокирован» и «уволен» ответ **одинаковый** — защита от перебора email (user enumeration). Настоящая причина пишется в лог.

### Что внутри JWT

```
header.payload.signature

payload:
{
  "sub": "8b1c...",               ← UserId (BookyClaims.UserId)
  "email": "seller@booky.local",
  "role": "Seller",               ← может быть несколько
  "store_id": 4,                  ← только у продавца
  "iss": "booky-api", "aud": "booky-clients",
  "exp": ...                      ← срок: 60 минут
}
signature = HMAC-SHA256(header.payload, BOOKY_JWT_KEY)
```

- Токен **подписан, но не зашифрован**: payload читается на jwt.io. Подделать нельзя — без ключа не получится правильная подпись.
- При каждом запросе проверяются подпись, издатель, аудитория, алгоритм (только HS256) и срок (допуск 30 секунд).
- `MapInboundClaims = false`: claims остаются с короткими именами (`sub`, `role`), а не превращаются в длинные URI от Microsoft.
- Токен **stateless**: сервер его не хранит и отозвать не может. Поэтому продажа проверяет продавца по базе.

### Роли и политики

| Политика | Роли | Где |
|---|---|---|
| `CatalogRead` | Viewer, Seller, SuperUser | чтение каталога |
| `CatalogWrite` | SuperUser | изменение каталога, управление продавцами |
| `Sell` | Seller | `POST /api/sales` |
| `Reports` | SuperUser, Seller | чтение продаж и отчёты |

Контроллеры ссылаются на **политику** (`[Authorize(Policy = BookyPolicies.Sell)]`), а не на роли. Если правило поменяется («отчёты видит ещё и роль Manager»), правится одна строка в `BookyPolicies`, а не все контроллеры.

### Доступ к конкретному магазину (resource-based)

Атрибут знает только роль и срабатывает до метода. Какой магазин запрошен — известно только внутри метода. Поэтому метод вызывает:

```csharp
authorizationService.AuthorizeAsync(User, storeId, new StoreAccessRequirement())
```

`StoreAccessHandler`: SuperUser — можно везде; Seller — только если `store_id` в токене равен запрошенному магазину; иначе отказ → `Forbid()` → 403.

### 401 и 403

| Статус | Когда |
|---|---|
| **401** Unauthorized | нет токена, токен испорчен или просрочен, неверный логин |
| **403** Forbidden | токен в порядке, но прав нет: Viewer пишет в каталог, продавец смотрит чужой магазин |

---

## 10. Обработка ошибок

### Свои исключения

```
Exception
└── AppException (abstract)       ← хранит StatusCode и Title
    ├── NotFoundException         404 Resource not found
    ├── ConflictException         409 Conflict
    ├── BusinessRuleException     400 Business rule violated
    └── UnauthorizedException     401 Unauthorized access
```

Контроллер пишет `throw new NotFoundException("Book 999 not found.")` вместо ручной сборки ответа. Каждое исключение **само знает свой статус**, поэтому обработчику не нужен код под каждый тип. Новое исключение не требует правки обработчика (принцип Open/Closed).

### Путь ошибки

```
throw в контроллере
   ↓ поднимается вверх по middleware
UseExceptionHandler ловит
   ↓
GlobalExceptionHandler.Describe(exception):
   AppException                         → его StatusCode
   DbUpdateConcurrencyException         → 409
   Postgres 23505 (unique) / 23503 (FK) → 409 + понятный текст из ConstraintMessages
   NpgsqlException.IsTransient          → 503 (база временно недоступна)
   BadHttpRequestException              → его статус
   всё остальное                        → 500, детали скрыты
   ↓
лог: 4xx → Warning (ошибка клиента), 5xx → Error со стеком (наша ошибка)
   ↓
ProblemDetails → клиенту
```

### Формат ответа (ProblemDetails, RFC 9457)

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

- Ошибки валидации приходят как `ValidationProblemDetails` с полем `errors: { "Поле": ["сообщение"] }`.
- На 500 клиент видит только «An unexpected error occurred. Use traceId...». Стек есть только в логах (и в поле `exception` в Development).
- `correlationId` в ответе совпадает с id в логах: по нему находятся все строки лога этого запроса.

### Ошибки базы → 409
Запреты на удаление (`Restrict`) и уникальность проверяет **сама база**. EF получает ошибку Postgres, обработчик по имени ограничения (`FK_Sales_Books_BookId`) находит понятный текст: «The book has sales and cannot be deleted.» Так нет гонки «проверили — а пока сохраняли, кто-то добавил запись».

---

## 11. Логирование (Serilog)

```
[18:35:32 INF] 14ac28cc61cd4d9d8ab079d1e8affd53 Booky.Api.Controllers.SalesController: Sale 7: seller 5 sold 2 of book 1 in store 4
  время  уровень  CorrelationId                  SourceContext (категория)          сообщение
```

- **Куда:** консоль (видно в `docker compose logs api`) и файл `logs/booky-YYYYMMDD.log` в формате compact JSON, новый файл каждый день, хранится 7 файлов.
- **Уровни:** по умолчанию Information; шум ASP.NET Core и EF — только Warning. В Development включён SQL-лог EF (`Microsoft.EntityFrameworkCore.Database.Command: Information`).
- **`ILogger<T>`** приходит из DI; `T` (например, `SalesController`) становится категорией лога `SourceContext`.
- **Шаблоны, а не интерполяция:** `LogInformation("Sale {SaleId}", sale.Id)` — `SaleId` сохраняется отдельным полем, по нему можно искать. `$"Sale {sale.Id}"` дал бы просто текст.
- **Строка на каждый запрос** от `UseSerilogRequestLogging`, обогащённая `UserId` из токена.
- **CorrelationId** в каждой строке через `LogContext` (подключён `Enrich.FromLogContext()`).
- **Bootstrap-логгер** пишет в консоль ещё до чтения конфигурации, чтобы ошибки старта не потерялись.

---

## 12. Поиск, пагинация и свои MVC-фильтры

**Списки** книг, авторов, магазинов и категорий принимают `search`, `page`, `pageSize` (1..100), у книг ещё фильтры и сортировку. Ответ:

```json
{ "items": [ ... ], "page": 1, "pageSize": 20, "totalCount": 57, "totalPages": 3 }
```

Схема одинаковая для всех: `AsQueryable()` → `Where` для каждого переданного фильтра → `OrderBy` с уникальным ключом в конце → проекция в DTO → `ToPagedResponseAsync` (SQL `COUNT(*)` + `LIMIT/OFFSET`). Поиск — `ILIKE '%...%'` с экранированием `%` и `_`. Всё своё, без OData и подобных библиотек.

**MVC-фильтры** — код до и после метода контроллера, внутри MVC (в отличие от middleware, знают контроллер, метод и аргументы). Оба наших глобальные:

| Фильтр | Что делает |
|---|---|
| `ActionTimingFilter` | замеряет метод; дольше `Filters:SlowActionMs` (500 мс) → Warning «Slow action ... took N ms» |
| `RequestValidationFilter` | запускает FluentValidation для аргументов; ошибки → 400 |

## 12a. Валидация

Два уровня:

1. **Model binding** (ASP.NET): не получилось превратить JSON или query в тип (`"abc"` в `int`, `DateOnly`) → ошибка в ModelState.
2. **FluentValidation:** бизнес-правила формы запроса.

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

Запускает их **`RequestValidationFilter`** — глобальный action-фильтр. Перед каждым методом контроллера он для каждого аргумента ищет `IValidator<ТипАргумента>` в DI, проверяет и складывает ошибки в ModelState. Если ошибки есть — сразу 400, метод не вызывается. В контроллерах нет ни одной строки «вызови валидатор».

Что валидатор **не** проверяет: то, что требует базы (есть ли такой магазин, есть ли цена). Это делает контроллер, потому что валидатор формы не должен ходить в базу.

---

## 13. Эндпоинты

| Метод и путь | Политика | Что делает |
|---|---|---|
| `GET /health` | — | проверка, что API живо |
| `POST /api/auth/register` | — | регистрация (роль Viewer) |
| `POST /api/auth/login` | — | вход, выдача JWT |
| `GET /api/categories`, `/{id}` | CatalogRead | категории; список: `search`, `page`, `pageSize` |
| `POST/PUT/DELETE /api/categories...` | CatalogWrite | изменение категорий |
| `GET/POST/PUT/DELETE /api/authors...` | Read / Write | авторы |
| `GET/POST/PUT/DELETE /api/books...` | Read / Write | книги (с `authorIds`); список: `search`, `categoryId`, `authorId`, `storeId`, `minPrice`, `maxPrice`, `sortBy`, `descending`, `page`, `pageSize` |
| `GET/POST/PUT/DELETE /api/stores...` | Read / Write | магазины |
| `GET /api/stores/{id}/books` | CatalogRead | книги магазина с ценами |
| `GET/POST/PUT/DELETE /api/book-prices...` | Read / Write | цены, ключ `/{bookId}/{storeId}` |
| `GET/POST/PUT/DELETE /api/sellers...` | CatalogWrite | продавцы; DELETE = деактивация |
| `POST /api/sales` | Sell | продажа |
| `GET /api/sales`, `/{id}` | Reports | продажи (продавец — только свой магазин) |
| `GET /api/reports/sales-by-store` | Reports | выручка по магазинам |
| `GET /api/reports/top-books` | Reports | топ книг |
| `GET /api/reports/sales-by-seller` | Reports | выручка по продавцам |
| `GET /api/reports/revenue-by-day` | Reports | выручка по дням |
| `GET /api/diagnostics/error` | — | тестовая 500, только в Development |
| `GET /api/diagnostics/slow?ms=700` | — | медленный метод для проверки `ActionTimingFilter`, только в Development |
| `/swagger`, `/openapi/v1.json` | — | документация, только в Development |

Соглашения REST в проекте: `POST` → 201 + заголовок `Location` (`CreatedAtAction`), `PUT` и `DELETE` → 204 без тела, `GET` → 200; маршруты во множественном числе и kebab-case (`book-prices`); `{id:int}` — ограничение маршрута, `/api/books/abc` даст 404, а не ошибку.

Атрибутов `[ProducesResponseType]` в проекте намеренно нет. Они только описывают возможные ответы для Swagger/OpenAPI и на поведение API не влияют. Без них Swagger показывает у методов только ответ 200 без схемы; ошибки по-прежнему приходят в формате ProblemDetails.

---

## 14. Конфигурация и секреты

ASP.NET собирает конфигурацию из нескольких источников, следующий перекрывает предыдущий:

```
appsettings.json → appsettings.{Environment}.json → User Secrets (только Development, локально) → переменные окружения
```

| Настройка | Где задаётся |
|---|---|
| Serilog, `Jwt:Issuer/Audience/LifetimeMinutes` | `appsettings.json` (не секрет, в Git) |
| `ConnectionStrings:Booky` | Docker: из `.env` через compose; локально: User Secrets |
| `BookyAdmin:Email/Password` | то же |
| `Jwt:SigningKey` | `.env` → `BOOKY_JWT_KEY` |

- **`.env` в `.gitignore`**; в Git лежит только шаблон `.env.example` без паролей и ключей.
- **Options pattern:** секция `Jwt` привязывается к классу `JwtOptions` с атрибутами `[Required]`, `[MinLength(32)]`. `ValidateOnStart` проверяет их при запуске — с плохим ключом приложение не стартует, а не падает потом на первом логине.
- **`ASPNETCORE_ENVIRONMENT=Development`** в compose: включает Swagger, `exception` в 500 и SQL-логи. Для продакшена ставят `Production`.

---

## 15. Инструменты разработки

| Инструмент | Как пользоваться |
|---|---|
| Swagger UI | `http://localhost:5080/swagger` → `POST /api/auth/login` → скопировать `accessToken` в **Authorize** |
| Postman | импорт `docs/Booky API.postman_collection.json`, пароль админа в переменной `adminPassword`, папки сверху вниз |
| `.http`-файл | `src/Booky.Api/Booky.Api.http` — запросы прямо из Rider или VS Code |
| SeedDemo | `dotnet run --file scripts/SeedDemo.cs` — демо-каталог, продавцы, продажи |
| Логи | `docker compose logs api -f` |
| Миграции | `dotnet ef migrations add ...` (инструмент из `dotnet-tools.json`, `dotnet tool restore`) |
| Сборка | `dotnet build Booky.slnx` |

Основные команды:

```sh
docker compose up --build -d     # собрать и запустить
docker compose ps                # статус контейнеров
docker compose logs api -f       # логи API
docker compose down              # остановить (данные в томе сохраняются)
docker compose down -v           # остановить и удалить базу
```

---

## 16. Чего в проекте нет

| Чего нет | Почему / что сделали бы |
|---|---|
| Автотестов | не было в задании и не хватило времени. Следующий шаг: интеграционные тесты через `WebApplicationFactory` + Testcontainers с настоящим Postgres |
| Пагинации у продавцов и продаж | продавцов мало, у продаж свои фильтры по датам и магазину; добавляется тем же `ToPagedResponseAsync` |
| Keyset-пагинации и полнотекстового поиска | offset-пагинации и `ILIKE` хватает для каталога; на больших объёмах — курсоры и индекс `pg_trgm` / `tsvector` |
| Refresh-токенов и отзыва токенов | access-токен живёт 60 минут; критичные операции (продажа) сверяются с базой |
| Интерфейсов для сервисов | реализация одна; понадобятся для тестов с моками |
| HTTPS внутри контейнера | локальный учебный запуск; в продакшене TLS обычно завершает reverse proxy |
| Продаж задним числом | `SoldAt` ставит сервер — клиент не может подделать время продажи |

---

## 17. Словарь

| Термин | Простыми словами |
|---|---|
| **DI (внедрение зависимостей)** | класс не создаёт зависимости сам, а получает их в конструкторе от контейнера |
| **Middleware** | слой, через который проходит каждый запрос и ответ |
| **Фильтр (action filter)** | код до или после метода контроллера, знает о контроллере и аргументах |
| **Entity** | класс, соответствующий таблице |
| **DTO** | класс формы запроса или ответа API |
| **ORM** | библиотека, которая переводит работу с объектами в SQL (EF Core) |
| **`IQueryable`** | описание запроса, которое EF превратит в SQL при выполнении |
| **Миграция** | файл с изменением схемы базы |
| **Внешний ключ (FK)** | ссылка из одной таблицы на строку другой |
| **Restrict / Cascade** | при удалении родителя: запретить / удалить детей вместе с ним |
| **Soft delete** | пометить запись неактивной вместо удаления |
| **Транзакция** | группа изменений «всё или ничего» |
| **JWT** | подписанный токен с данными о пользователе |
| **Claim** | одно утверждение в токене: `role = Seller`, `store_id = 4` |
| **Политика** | именованное правило доступа (`Sell`, `Reports`) |
| **ProblemDetails** | стандартный JSON-формат ошибки (RFC 9457) |
| **CorrelationId** | id запроса, общий для всех его логов |
| **Идемпотентность** | повторный запуск даёт тот же результат, без дублей |
| **Scoped / Singleton / Transient** | время жизни сервиса: на запрос / на приложение / при каждом обращении |
