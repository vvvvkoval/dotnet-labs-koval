# Shop.Api (ПР №5–7, варіант 1: інтернет-магазин)

## Запуск

1. Ключ підпису JWT зберігається в User Secrets, а не в `appsettings.json`
   (не менше 32 символів):

   ```
   cd Shop.Api
   dotnet user-secrets set "Jwt:Secret" "замініть-на-власний-випадковий-рядок-32+"
   ```

2. `dotnet run --project Shop.Api`
3. Документація Scalar: `https://localhost:7154/scalar` (середовище Development).
   Токен з відповіді `POST /api/auth/login` вставляється в блок Authentication
   без слова `Bearer`.

## Користувачі в базі

| Email | Пароль | Роль |
| --- | --- | --- |
| admin@example.com | Admin123! | Admin |
| staff@example.com | Staff123! | Staff |
| customer@example.com | Customer123! | Customer |
| customer2@example.com | Customer123! | Customer |
