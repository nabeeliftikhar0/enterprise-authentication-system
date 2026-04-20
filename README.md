# Enterprise Authentication & Authorization System

Monorepo implementing a production-grade auth foundation:

- **Backend**: ASP.NET Core **.NET 8**, ASP.NET Core Identity, JWT access tokens, refresh token rotation (hashed + stored), RBAC + permission policies, lockout, rate limiting, CSRF (double-submit for cookie-based refresh/logout).
- **Frontend**: Next.js App Router, login/register/verify flows, protected routes, role/permission-based UI rendering, safe token lifecycle (access token in memory, refresh via HttpOnly cookie).

## Prerequisites

- .NET SDK capable of building **net8.0**
- Node.js (this repo currently targets Node 18+)
- Docker Desktop (for Postgres). **Docker daemon must be running**.

## Quick start

### 1) Start Postgres

From repo root:

```bash
docker compose up -d
```

### 2) Apply database migrations

```bash
cd backend
dotnet tool restore
dotnet tool run dotnet-ef database update \
  --project src/AuthSystem.Infrastructure/AuthSystem.Infrastructure.csproj \
  --startup-project src/AuthSystem.Api/AuthSystem.Api.csproj \
  --context AuthSystem.Infrastructure.Persistence.AuthDbContext
```

### 3) Run the backend

```bash
dotnet run --project backend/src/AuthSystem.Api/AuthSystem.Api.csproj
```

Backend dev URL (default): `http://localhost:5216`

### 4) Run the frontend

```bash
cd frontend
cp .env.example .env.local
npm install
npm run dev
```

Frontend dev URL (default): `http://localhost:3000`

## Security notes (dev defaults)

- **Refresh token**: stored in **HttpOnly** cookie (`auth_rt`) and rotated on `/api/auth/refresh`.
- **CSRF**: `/api/auth/refresh` and `/api/auth/logout*` require `XSRF-TOKEN` cookie + `X-XSRF-TOKEN` header match.
- **JWT signing key**: `Auth:Jwt:SigningKey` in `backend/src/AuthSystem.Api/appsettings.Development.json` is **dev-only**.
- **Email verification**: mock sender logs token to backend console; in Development the `/register` response also returns the token to make testing easy.

## Azure AD B2C (optional)

In `backend/src/AuthSystem.Api/appsettings.Development.json`:

- Set `Auth:B2C:Enabled=true`
- Set `Auth:B2C:Authority` (your B2C authority)
- Set `Auth:B2C:Audience` (your API/Application client id)

Then call `POST /api/auth/b2c/exchange` with a **valid B2C bearer token** (validated by the `B2C` auth scheme). The API will map/create a local Identity user and issue **local** access + refresh tokens.

