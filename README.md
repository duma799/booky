# Booky API

REST API книжного каталога на ASP.NET Core, EF Core и PostgreSQL. В каталоге есть категории, авторы, книги, магазины и цены. Цены хранятся по паре `(BookId, StoreId)`, поэтому у одной книги могут быть разные цены в разных магазинах.

Через публичную регистрацию пользователь получает роль `Viewer` и может читать каталог. `SuperUser` также может создавать, обновлять и удалять записи.

## Запуск локально

Понадобятся .NET 11 SDK и Docker. Команды ниже выполняются из корня репозитория в Bash или Zsh.

1. Запустите PostgreSQL 17. Для локальной базы придумайте пароль из букв и цифр и подставьте его вместо `LOCAL_DB_PASSWORD`.

   ```sh
   booky_db_password='LOCAL_DB_PASSWORD'
   docker run -d --name booky-postgres \
     -e POSTGRES_DB=booky -e POSTGRES_USER=booky \
     -e POSTGRES_PASSWORD="$booky_db_password" \
     -p 127.0.0.1:5432:5432 \
     -v booky-pgdata:/var/lib/postgresql/data \
     postgres:17
   dotnet user-secrets set 'ConnectionStrings:Booky' \
     "Host=127.0.0.1;Port=5432;Database=booky;Username=booky;Password=$booky_db_password" \
     --project src/Booky.Api
   ```

2. Задайте данные первого администратора. Выберите отдельный email и пароль длиной от 6 символов с заглавной и строчной буквами, цифрой и спецсимволом. Для чтения каталога также можно создать обычный аккаунт через `/api/auth/register`.

   ```sh
   dotnet user-secrets set 'BookyAdmin:Email' 'admin@booky.local' --project src/Booky.Api
   printf 'Пароль администратора: '
   read -rs booky_admin_password
   printf '\n'
   dotnet user-secrets set 'BookyAdmin:Password' "$booky_admin_password" --project src/Booky.Api
   unset booky_admin_password
   ```

3. Примените миграции и запустите API. При первом запуске Booky создаст роли и аккаунт администратора из User Secrets.

   ```sh
   dotnet restore
   dotnet tool restore
   dotnet ef database update --project src/Booky.Api --startup-project src/Booky.Api -- --environment Development
   dotnet run --project src/Booky.Api --launch-profile http
   ```

   Состояние API можно проверить по [localhost:5080/health](http://localhost:5080/health). Swagger UI доступен по [localhost:5080/swagger](http://localhost:5080/swagger).

## Демонстрационные данные

Оставьте API запущенным и выполните в другом терминале из корня репозитория:

```sh
dotnet run --file scripts/SeedDemo.cs
```

Введите email и пароль локального `SuperUser`. Команда добавит одну книгу с автором и категорией, два магазина и цены `2500` и `3000`. Она напечатает фактические ID и пути для проверки. При повторном запуске команда использует существующие записи.

Для показа войдите через `POST /api/auth/login` и вставьте `accessToken` в **Authorize** в Swagger. Выполните `GET /api/stores/{id}/books` для обоих магазинов. Затем обновите одну цену через `PUT /api/book-prices/{bookId}/{storeId}` и снова прочитайте обе цены. С токеном `Viewer` этот `PUT` вернёт `403`, с токеном `SuperUser` — `204`.
