# Booky API

REST API книжного каталога на ASP.NET Core, EF Core и PostgreSQL. В каталоге есть категории, авторы, книги, магазины и цены. Цены хранятся по паре `(BookId, StoreId)`, поэтому у одной книги могут быть разные цены в разных магазинах.

Через публичную регистрацию пользователь получает роль `Viewer` и может читать каталог. `SuperUser` также может создавать, обновлять и удалять записи.

## Запуск после клонирования

Понадобится запущенный Docker с Compose. Выполняйте команды из корня репозитория.

1. Скопируйте `.env.example` в `.env` (`cp .env.example .env` в Bash/Zsh или `Copy-Item .env.example .env` в PowerShell).
2. В `.env` задайте `BOOKY_DB_PASSWORD` из букв и цифр. Укажите `BOOKY_ADMIN_PASSWORD` в одинарных кавычках. Пароль администратора должен содержать минимум 6 символов, включая заглавную и строчную буквы, цифру и спецсимвол. При желании поменяйте `BOOKY_ADMIN_EMAIL`. В `BOOKY_JWT_KEY` укажите случайную строку не короче 32 символов, например вывод `openssl rand -base64 48`: этим ключом API подписывает JWT-токены.
3. Соберите и запустите приложение.

   ```sh
   docker compose up --build -d
   ```

Compose запустит PostgreSQL, а API применит миграции, создаст роли и учётную запись `SuperUser` по настройкам из `.env`. Повторный запуск с тем же email сохраняет существующую учётную запись и её пароль. Файл `.env` исключён из Git, данные PostgreSQL сохраняются в Docker-томе.

После запуска откройте [Swagger UI](http://localhost:5080/swagger/index.html) и войдите через `POST /api/auth/login` с email и паролем администратора. Скопируйте `accessToken` в **Authorize**. Состояние API проверяется по [localhost:5080/health](http://localhost:5080/health), а журнал запуска доступен через `docker compose logs api`. Для остановки используйте `docker compose down`.

## Запуск из Rider или через .NET CLI

Для запуска API на хосте используйте .NET 11 SDK и доступный PostgreSQL. Задайте строку подключения и параметры администратора в User Secrets проекта `src/Booky.Api`.

```sh
dotnet user-secrets set 'ConnectionStrings:Booky' 'Host=localhost;Database=booky;Username=booky;Password=LOCAL_DB_PASSWORD' --project src/Booky.Api
dotnet user-secrets set 'BookyAdmin:Email' 'admin@booky.local' --project src/Booky.Api
dotnet user-secrets set 'BookyAdmin:Password' 'LOCAL_ADMIN_PASSWORD' --project src/Booky.Api
dotnet tool restore
dotnet ef database update --project src/Booky.Api --startup-project src/Booky.Api -- --environment Development
dotnet run --project src/Booky.Api --launch-profile http
```

Подставьте параметры своего PostgreSQL и пароль администратора. Для запуска из Rider после миграций выберите профиль `http`.

## Демонстрационные данные

Оставьте API запущенным. При наличии .NET 11 SDK выполните в другом терминале из корня репозитория:

```sh
dotnet run --file scripts/SeedDemo.cs
```

Введите email и пароль локального `SuperUser`. Команда добавит одну книгу с автором и категорией, два магазина и цены `2500` и `3000`. Она напечатает фактические ID и пути для проверки. При повторном запуске команда использует существующие записи.

Для показа войдите через `POST /api/auth/login` и вставьте `accessToken` в **Authorize** в Swagger. Выполните `GET /api/stores/{id}/books` для обоих магазинов. Затем обновите одну цену через `PUT /api/book-prices/{bookId}/{storeId}` и снова прочитайте обе цены. С токеном `Viewer` этот `PUT` вернёт `403`, с токеном `SuperUser` — `204`.
