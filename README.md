# MDMS — Meter Data Management System (Phase 1)

Merged repository containing the **ASP.NET Core MVC Frontend** and the **ASP.NET Core Web API Backend**. The applications run independently and communicate over HTTP. Only the Backend connects to PostgreSQL.

## Solution structure

```text
MDMS/
├── MDMS.sln
├── Frontend/
│   └── MDMS.Web/                 # MVC controllers, Razor Views, typed HttpClient
├── Backend/
│   ├── MDMS.API/                 # GET-only API, Swagger, error handling
│   ├── MDMS.Domain/              # Domain entities
│   ├── MDMS.Application/         # DTOs, query contracts, paging
│   └── MDMS.Infrastructure/     # EF Core, Npgsql, migrations, seed, queries
├── Tests/
│   └── test_mdms_read_api.py     # API integration checks
└── README.md
```

## Requirements

- .NET SDK 10 (all projects target `net10.0`)
- PostgreSQL (local development database `mdms_db`)
- EF Core CLI 10: `dotnet tool install --global dotnet-ef --version 10.0.0`
- Python 3 only if you want to run the API integration test script

## Configure PostgreSQL

Create a local database named `mdms_db`. Configure the API connection string using User Secrets or an environment variable; never commit credentials.

**PowerShell (from repository root):**

```powershell
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=mdms_db;Username=YOUR_LOCAL_USER;Password=YOUR_LOCAL_PASSWORD" --project Backend/MDMS.API
```

Alternative environment variable:

```powershell
$env:ConnectionStrings__DefaultConnection = "Host=localhost;Port=5432;Database=mdms_db;Username=YOUR_LOCAL_USER;Password=YOUR_LOCAL_PASSWORD"
```

## Restore, migrate and seed

```powershell
dotnet restore MDMS.sln
dotnet build MDMS.sln
dotnet ef database update --project Backend/MDMS.Infrastructure --startup-project Backend/MDMS.API
$env:ASPNETCORE_ENVIRONMENT = "Development"
dotnet run --project Backend/MDMS.API -- --seed
```

The seed command runs the repeatable development seeder and exits. It skips insertion when the database already contains the seed snapshot.

## Run both applications

Open two terminals from the repository root.

**Terminal 1 — Backend API:**

```powershell
$env:ASPNETCORE_ENVIRONMENT = "Development"
dotnet run --project Backend/MDMS.API --launch-profile http
```

The supplied API HTTP launch profile listens at `http://localhost:5046/`. Swagger: `http://localhost:5046/swagger`.

**Terminal 2 — Frontend MVC:**

```powershell
dotnet run --project Frontend/MDMS.Web
```

The Frontend API URL is configured once in `Frontend/MDMS.Web/appsettings.json` under `ApiSettings:BaseUrl`. Change it to the actual Backend URL if you use a different launch profile. The Frontend does not contain a database connection string and does not reference Infrastructure.

## Phase 1 role preview

- End-user: `/user/dashboard`, `/user/bills`, `/user/meters`, `/user/alerts`, `/user/profile`
- Zone Admin: `/zone/dashboard`, `/zone/meters`, `/zone/users`, `/zone/reports`, `/zone/alerts`, `/zone/settings`
- Enterprise Admin: `/enterprise/dashboard`, `/enterprise/zones`, `/enterprise/meters`, `/enterprise/users`, `/enterprise/reports`, `/enterprise/alerts`, `/enterprise/audit-logs`, `/enterprise/settings`
- Account UI prototypes: `/login`, `/forgot-password`, `/check-email`, `/reset-password/demo`, `/password-updated`
- Utility UI: `/access-denied`, `/maintenance`

The role switcher is a development preview only, not authentication or authorization. Phase 1 screens are read-only. The added generic data pages use a typed API client and display a controlled error when the API cannot be reached; they do not invent business records.

## API and data contract

The Backend exposes read-only GET endpoints for dashboards, zones, customers/users, meters, readings, bills, profile, alerts, notifications, reports, audit logs and settings. API controllers return DTOs and call query services; EF Core query code remains in Infrastructure. Pagination and validation are handled by the Backend.

## Phase 1 boundaries

Included: MVC + Razor, Web API, PostgreSQL + EF Core/Npgsql, migrations, repeatable development seed, GET endpoints, typed HttpClient integration, three role navigation areas, account prototypes and read-only data pages.

Not implemented by design: real authentication/authorization, sessions, CRUD writes, email delivery, payments, tariff calculation, maps, CSV, live ingestion, automatic alerts, RabbitMQ or SignalR.

## Verify

With the API running:

```powershell
python Tests/test_mdms_read_api.py
```

Set `MDMS_API_URL` if the API is hosted at a different base URL. Inspect `decisions.md` for implementation notes.
