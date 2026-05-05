# Task Management Backend

<img width="1920" height="1030" alt="Swagger UI - Google Chrome 5_5_2026 6_37_02 PM" src="https://github.com/user-attachments/assets/ecef71dc-6bf6-4e7d-8d16-df95b922f559" />

A simple Task Management Backend built with **ASP.NET Core 8 Web API**, organized in a **DDD-style** layout. It demonstrates clean separation of concerns, JWT authentication and authorization, Redis caching, background processing, database seeding, and a few small pieces of business logic.

---

## Tech stack

- **.NET 8** / ASP.NET Core Web API
- **Entity Framework Core 8** with SQL Server (LocalDB by default)
- **JWT Bearer** authentication (`Microsoft.AspNetCore.Authentication.JwtBearer`)
- **BCrypt.Net-Next** for password hashing
- **Redis** via `Microsoft.Extensions.Caching.StackExchangeRedis`
- **`BackgroundService` + `Channel<T>`** for the in-process queue
- **Swagger / OpenAPI** with JWT bearer support

---

## Project structure (DDD-style)

A single project organized by layer to keep things simple while still demonstrating the layering:

```
TaskManagementBackend/
  Domain/                     # Pure business model — no framework dependencies
    Common/                   # ISoftDeletable
    Entities/                 # User, TaskItem, RefreshToken
    Enums/                    # UserRole, TaskItemStatus, TaskPriority

  Application/                # Use cases & contracts (depends on Domain only)
    Common/Exceptions/        # AppException, NotFound, Conflict, Forbidden, ...
    DTOs/                     # Request / response DTOs (Auth, Users, Tasks)
    Interfaces/               # IPasswordHasher, IJwtTokenGenerator,
                              # ICacheService, ITaskQueue, ICurrentUser,
                              # I*Repository
    Services/                 # AuthService, UserService, TaskService

  Infrastructure/             # Implementations (depends on Application + Domain)
    Auth/                     # JwtOptions, JwtTokenGenerator,
                              # PasswordHasher, CurrentUser
    BackgroundProcessing/     # ChannelTaskQueue, TaskProcessingService
    Caching/                  # RedisCacheService
    Persistence/
      Configurations/         # EF entity configurations
      Migrations/             # EF migrations
      Repositories/           # User/Task/RefreshToken repositories
      Seeding/                # AdminSeedOptions, DatabaseSeeder
      AppDbContext.cs         # Soft-delete-aware DbContext

  API/
    Middleware/               # ExceptionHandlingMiddleware (global error handling)

  Controllers/                # AuthController, UsersController, TasksController
  Program.cs                  # Composition root: DI, auth, swagger, pipeline
  appsettings.json
```

Dependencies flow inwards: **API → Application → Domain**, with **Infrastructure** implementing the contracts defined in Application. The Controllers depend only on the application services and DTOs.

---

## Prerequisites

- **.NET 8 SDK** (https://dotnet.microsoft.com/download)
- **SQL Server LocalDB** (ships with Visual Studio / SQL Server Express)
- **Redis** running locally on `localhost:6379`
  - The easiest way: `docker run -d -p 6379:6379 --name redis redis:7-alpine`
  - Or install Redis natively / via Memurai / WSL

> If you want a different DB or Redis host, just update `appsettings.json` connection strings.

---

## Configuration

All settings live in [`appsettings.json`](TaskManagementBackend/appsettings.json):

```json
"ConnectionStrings": {
  "Default": "Server=(localdb)\\MSSQLLocalDB;Database=TaskManagementDb;Trusted_Connection=True;...",
  "Redis": "localhost:6379"
},
"Jwt": {
  "Issuer": "TaskManagementBackend",
  "Audience": "TaskManagementBackend.Clients",
  "SigningKey": "REPLACE_THIS_WITH_A_LONG_RANDOM_SECRET_AT_LEAST_32_BYTES_PLEASE",
  "AccessTokenMinutes": 15,
  "RefreshTokenDays": 7
},
"AdminSeed": {
  "Name": "Administrator",
  "Email": "admin@example.com",
  "Password": "Admin@123"
}
```

Replace the `Jwt:SigningKey` with a long random secret in any non-development environment.

---

## How to run

```bash
# 1) Restore + build
dotnet build

# 2) Run (will auto-apply migrations and seed the admin user on startup)
cd TaskManagementBackend
dotnet run
```

The API starts on:

- HTTP: `http://localhost:5150`
- HTTPS: `https://localhost:7119`
- Swagger UI: `https://localhost:7119/swagger`

On first run the application:

1. Creates the `TaskManagementDb` database (via `MigrateAsync()`).
2. Seeds the default admin user.

---

## Seeded admin credentials

```
Email:    admin@example.com
Password: Admin@123
```

You can override these via the `AdminSeed` section in `appsettings.json` before the first run.

---

## API overview

> All protected endpoints require `Authorization: Bearer <accessToken>`.
> In Swagger UI, click **Authorize** and paste the token to test them.

### Auth — `/api/auth`

| Method | Route                | Auth   | Purpose                                        |
| ------ | -------------------- | ------ | ---------------------------------------------- |
| POST   | `/api/auth/register` | Public | Register a new user                            |
| POST   | `/api/auth/login`    | Public | Login, returns access + refresh tokens         |
| POST   | `/api/auth/refresh`  | Public | Exchange a refresh token for a new pair        |
| POST   | `/api/auth/logout`   | Auth   | Revoke a refresh token                         |
| GET    | `/api/auth/me`       | Auth   | Current logged-in user's profile               |

### Admin — `/api/users` (Admin only)

| Method | Route               | Purpose                          |
| ------ | ------------------- | -------------------------------- |
| GET    | `/api/users`        | List all users                   |
| GET    | `/api/users/{id}`   | Get a user by id                 |
| POST   | `/api/users`        | Create a user (any role)         |
| DELETE | `/api/users/{id}`   | **Soft-delete** a user           |

### Tasks — `/api/tasks` (Auth)

| Method | Route                       | Purpose                                       |
| ------ | --------------------------- | --------------------------------------------- |
| POST   | `/api/tasks`                | Create a task (owner = current user)          |
| GET    | `/api/tasks`                | List the current user's tasks (sorted)        |
| GET    | `/api/tasks/{id}`           | Get a task — **served from Redis cache**      |
| PATCH  | `/api/tasks/{id}/status`    | Update a task's status — invalidates cache    |

---

## Implementation highlights

### Authentication & authorization

- Passwords stored using **BCrypt** (`PasswordHasher`).
- JWT access tokens carry `sub`, `email`, `role`, `jti`. Role-based authorization
  uses `[Authorize(Roles = "Admin")]` on the admin endpoints.
- A small `ICurrentUser` abstraction reads the user id and role from the
  authenticated `HttpContext.User` claims.
- Ownership rules are enforced in `TaskService` — a user can only view or update
  their own tasks. Admin endpoints are restricted via `[Authorize(Roles="Admin")]`.

### Redis caching

- `Get Task by ID` is cached at `tm:task:<id>` for 10 minutes.
- The first read populates the cache; subsequent reads come from Redis.
- `Update Task Status` invalidates the cache; the background processor also
  invalidates the cache after it stamps `ProcessedAt`.
- Ownership is **always re-checked** even when serving from cache, so a cached
  task can never leak to another user.

### Background processing

- `ChannelTaskQueue` (singleton) wraps a `Channel<Guid>`.
- `TaskProcessingService` is a `BackgroundService` that consumes the channel,
  simulates work with a 2-second delay, then sets the task's status to
  `InProgress` (if still `Pending`) and stamps `ProcessedAt`. It also
  invalidates the Redis cache for that task.
- When `POST /api/tasks` returns, the task is saved and enqueued; the worker
  updates it shortly after.

### Database seeding

- `DatabaseSeeder` runs once at startup.
- It calls `Database.MigrateAsync()` to ensure the schema is up to date, then
  seeds the admin if it does not already exist (using
  `IgnoreQueryFilters()` so a previously soft-deleted admin still counts).

### Business logic

1. **Sort order:** `GET /api/tasks` returns tasks sorted by **priority desc**,
   then **creation date desc** (both at the SQL level for the list endpoint
   and re-applied in the service for safety).
2. **No duplicate titles in the same day:** `POST /api/tasks` rejects the
   request with `409 Conflict` if the same user already created a task with
   the same title earlier on the same UTC day.

### Global exception handling

`ExceptionHandlingMiddleware` translates `AppException` subclasses into
appropriate HTTP responses:

- `NotFoundException` → 404
- `ConflictException` → 409
- `UnauthorizedException` → 401
- `ForbiddenException` → 403
- Anything else → 500

---

## Bonus: Refresh tokens

- Each successful login/register issues a long-lived random refresh token
  (`RandomNumberGenerator.GetBytes(64)` → base64) stored in the
  `RefreshTokens` table with `ExpiresAt`, `RevokedAt`, and `ReplacedByToken`.
- `POST /api/auth/refresh` validates that the token is active (not expired,
  not revoked), then **rotates** it: the old token is revoked and chained to a
  new one, and a fresh access token is issued.
- `POST /api/auth/logout` revokes the supplied refresh token.
- Refresh tokens are tied to the user via FK with cascade delete, and a
  query filter hides refresh tokens of soft-deleted users so they cannot mint
  new access tokens.

## Bonus: Soft delete for users

- `User` implements `ISoftDeletable` (`IsDeleted`, `DeletedAt`).
- `AppDbContext.SaveChanges*()` intercepts `EntityState.Deleted` for
  `ISoftDeletable` entities and converts the operation into a soft delete.
- A global EF query filter (`HasQueryFilter(u => !u.IsDeleted)`) hides
  soft-deleted users from every query by default.
- Matching filters on `TaskItem` and `RefreshToken` ensure that artifacts
  belonging to soft-deleted users are also hidden, so deleting a user
  effectively logs them out and hides their tasks without losing audit data.
- The seeder uses `IgnoreQueryFilters()` so a prior soft-deleted admin is
  still detected and not re-seeded.

---

## Quick test flow (Swagger)

1. **POST** `/api/auth/login` with `admin@example.com` / `Admin@123` → copy `accessToken`.
2. Click **Authorize** in Swagger and paste `Bearer <token>` (or just the token, depending on Swagger version).
3. **GET** `/api/users` to list users.
4. **POST** `/api/users` to create a regular user.
5. **POST** `/api/auth/login` as that new user → copy their token.
6. Re-authorize with the new user's token.
7. **POST** `/api/tasks` with `{ "title": "Write report", "description": "...", "priority": 2 }`.
8. **GET** `/api/tasks/{id}` once → DB hit. Again → Redis hit (visible in logs).
9. **PATCH** `/api/tasks/{id}/status` with `{ "status": 2 }` (Done) → cache invalidated.
10. **POST** `/api/auth/refresh` to rotate tokens.

---

## Assumptions

- A single project with DDD-style folders is used instead of multiple projects to keep the solution simple while clearly separating concerns by layer.
- Times are stored and returned in UTC.
- The duplicate-title business rule applies per **calendar day in UTC** for the same user.
- Refresh tokens are stored as plain random base64 strings. In a production system they should be hashed at rest; kept simple here for clarity.
- Soft-deleting a user does not delete their tasks/refresh tokens but hides them via query filters; data is retained for audit.
- The default JWT signing key in `appsettings.json` is a placeholder and must be replaced for any real deployment.
- LocalDB is used for ease of running on Windows; switching to SQL Server / PostgreSQL is just a connection-string + provider change.


