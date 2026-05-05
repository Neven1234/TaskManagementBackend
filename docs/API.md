# Task Management API

Base URL (development): `http://localhost:5150` or `https://localhost:7119`
Interactive docs: `/swagger` (Development only)

All requests/responses are JSON. Authenticated endpoints require an `Authorization: Bearer <accessToken>` header.

---

## Conventions

### Auth roles
- **Anonymous** — no token required.
- **Authenticated** — any valid JWT.
- **Admin** — JWT belonging to a user whose `Role = Admin`.

### Enums
- `UserRole`: `User` (0), `Admin` (1)
- `TaskItemStatus`: `Pending` (0), `InProgress` (1), `Done` (2)
- `TaskPriority`: `Low` (0), `Medium` (1), `High` (2), `Critical` (3)

### Standard error response
Any handled error (`AppException` subclass) or unhandled exception is returned as:
```json
{ "error": "message", "statusCode": 400 }
```
Common codes: `400` validation, `401` unauthenticated, `403` forbidden, `404` not found, `409` conflict, `500` unexpected.

---

## Auth — `/api/auth`

### POST `/api/auth/register` — Anonymous
Register a new user (defaults to `Role = User`).

Request:
```json
{
  "name": "Jane Doe",
  "email": "jane@example.com",
  "password": "secret123"
}
```
Response `200`:
```json
{
  "accessToken": "eyJhbGciOi...",
  "refreshToken": "...",
  "accessTokenExpiresAt": "2026-05-05T12:30:00Z"
}
```

Validation: `name` ≤ 100, `email` valid + ≤ 200, `password` 6–100.
Errors: `409` email already in use.

---

### POST `/api/auth/login` — Anonymous
Exchange credentials for a JWT pair.

Request:
```json
{ "email": "jane@example.com", "password": "secret123" }
```
Response `200`: same shape as register.
Errors: `401` invalid credentials.

---

### POST `/api/auth/refresh` — Anonymous
Issue a new access/refresh token pair using a valid refresh token.

Request:
```json
{ "refreshToken": "..." }
```
Response `200`: same shape as login.
Errors: `401` token invalid/expired/revoked.

---

### POST `/api/auth/logout` — Authenticated
Revoke a refresh token.

Request:
```json
{ "refreshToken": "..." }
```
Response: `204 No Content`.

---

### GET `/api/auth/me` — Authenticated
Returns the current user's profile.

Response `200` (`UserResponse`):
```json
{
  "id": "guid",
  "name": "Jane Doe",
  "email": "jane@example.com",
  "role": 0,
  "createdAt": "2026-05-01T10:00:00Z"
}
```

---

## Users — `/api/users` (Admin only)

### GET `/api/users` — Admin
List all users.
Response `200`: `UserResponse[]`.

### GET `/api/users/{id}` — Admin
Get a user by id.
Response `200`: `UserResponse`. Errors: `404`.

### POST `/api/users` — Admin
Create a user with an explicit role.

Request:
```json
{
  "name": "Bob",
  "email": "bob@example.com",
  "password": "secret123",
  "role": 1
}
```
Response `201` with `Location: /api/users/{id}` and `UserResponse` body.
Errors: `409` email already in use.

### DELETE `/api/users/{id}` — Admin
Soft-deletes a user (the `DbContext` flips `IsDeleted` rather than removing the row).
Response: `204 No Content`. Errors: `404`.

---

## Tasks — `/api/tasks` (Authenticated)

A task always belongs to exactly one user (`userId`). Reads are scoped to the **assignee**, not the caller — i.e. a task created for user X is visible only to X via `GET /api/tasks` or `GET /api/tasks/{id}`. Tasks are also enqueued for background processing on creation.

### POST `/api/tasks` — Authenticated
Create a task and assign it to a specific user.

Request (`CreateTaskRequest`):
```json
{
  "title": "Review PR #42",
  "description": "Optional, up to 2000 chars",
  "priority": 2,
  "userId": "00000000-0000-0000-0000-000000000000"
}
```

| Field | Type | Required | Notes |
|---|---|---|---|
| `title` | string | yes | ≤ 200 chars, trimmed |
| `description` | string | no | ≤ 2000 chars |
| `priority` | `TaskPriority` | no | defaults to `Medium` (1) |
| `userId` | guid | yes | id of the user the task is assigned to |

Response `201` with `Location: /api/tasks/{id}` and a `TaskResponse` body:
```json
{
  "id": "guid",
  "title": "Review PR #42",
  "description": "...",
  "status": 0,
  "priority": 2,
  "createdAt": "2026-05-05T12:00:00Z",
  "processedAt": null,
  "userId": "guid"
}
```

Errors:
- `404` assignee user not found.
- `409` the same assignee already has a task with this title created today (per-user-per-day uniqueness on title).

---

### GET `/api/tasks` — Authenticated
List tasks assigned to the current user, ordered by `priority desc, createdAt desc`.
Response `200`: `TaskResponse[]`.

---

### GET `/api/tasks/{id}` — Authenticated
Get a task by id. The caller must be the assignee.
Response `200`: `TaskResponse`.
Errors: `403` not the owner, `404` not found.
Cache: served from Redis (`task:{id}`) for 10 minutes when warm; ownership is re-checked on every cache hit.

---

### PATCH `/api/tasks/{id}/status` — Authenticated
Update a task's status. Caller must be the assignee.

Request:
```json
{ "status": 2 }
```
Response `200`: updated `TaskResponse`. The cache entry for this task is invalidated.
Errors: `403`, `404`.

---

## Background processing

`POST /api/tasks` enqueues the new task id on an in-memory `Channel<Guid>`. A `TaskProcessingService` (`IHostedService`) consumes the channel and stamps `processedAt` once handled. There is no public endpoint for this — it is internal.

---

## Where logs go

This project uses **Serilog** (`Serilog.AspNetCore`) as the logging pipeline, wired in `Program.cs` via `builder.Host.UseSerilog(...)` and configured from the `Serilog` section of `appsettings.json` / `appsettings.Development.json`. The default `Microsoft.Extensions.Logging` providers are replaced — only the sinks under `Serilog:WriteTo` receive log events.

Configured sinks:

| Sink | Where to view |
|---|---|
| **Console** | The terminal that ran `dotnet run`, or the Kestrel/IIS Express console when launched from Visual Studio. |
| **File** | A rolling text file at `logs/log-YYYYMMDD.txt`, relative to the app's working directory (typically the project folder during `dotnet run`). |

### File sink details
Configured in `appsettings.json` under `Serilog:WriteTo`:

```json
{
  "Name": "File",
  "Args": {
    "path": "logs/log-.txt",
    "rollingInterval": "Day",
    "retainedFileCountLimit": 30,
    "shared": true,
    "outputTemplate": "[{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} {Level:u3}] {SourceContext} {Message:lj}{NewLine}{Exception}"
  }
}
```

- One file per UTC day, named `log-YYYYMMDD.txt` (the empty token `log-.txt` is replaced by the date).
- The newest 30 files are kept; older ones are deleted automatically.
- `shared: true` allows multiple processes to append to the same file (useful when an instance is debugging while another is running).
- The directory is created on first write — no manual setup needed.

### Log levels
Controlled per-source under `Serilog:MinimumLevel`:
- `Default`: `Information`
- `Microsoft.AspNetCore`: `Warning` in production, `Information` in Development
- `Microsoft.EntityFrameworkCore`: `Warning`

Adjust these to get more or less detail without code changes.

### Tailing the log file
```bash
# from the project folder
Get-Content -Path "logs/log-*.txt" -Wait -Tail 50   # PowerShell
tail -f logs/log-*.txt                               # bash
```
