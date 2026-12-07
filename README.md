# MDMS — Meter Data Management System (Phase 2 Complete)

Full-stack **.NET 10** application consisting of an **ASP.NET Core MVC + Razor Views** Frontend (`Frontend/MDMS.Web`) and an **ASP.NET Core Web API** Backend (`Backend/MDMS.API`), backed by **Entity Framework Core 10** and **Neon PostgreSQL**. The Frontend never connects directly to PostgreSQL; all data access and business operations pass through JWT-secured Backend APIs via typed `HttpClient` services.

## Solution structure

```text
MDMS/
├── MDMS.sln
├── PHASE2_SETUP.ps1
├── IMPLEMENTATION_STATUS.md
├── Frontend/
│   └── MDMS.Web/                 # MVC controllers, Razor Views, Cookie Auth, typed HttpClients + JWT forwarding
├── Backend/
│   ├── MDMS.API/                 # Identity + JWT Bearer API, Swagger, ProblemDetails, QueryParameterFilter
│   ├── MDMS.Domain/              # Domain entities (Zones, Users, Meters, Readings, Bills, Alerts, AuditLogs, ImportJobs, InboxNotifications, Settings)
│   ├── MDMS.Application/         # DTOs, query contracts, paging, Phase 2 service contracts
│   └── MDMS.Infrastructure/      # EF Core IdentityDbContext, Npgsql, migrations, seeders, Phase 2 services & PDF builder
├── Tests/
│   ├── test_project_structure.py # Structural & secret-hygiene checks
│   ├── test_mdms_read_api.py     # Legacy Phase 1 reference read checks
│   └── test_phase2_integration.py# Live end-to-end Phase 2 API + MVC + security test suite
└── README.md
```

## Requirements

- **.NET SDK 10** (`net10.0` across all 5 projects)
- **Neon PostgreSQL** database (`SSL Mode=Require;Channel Binding=Require`)
- **EF Core CLI 10**: `dotnet tool install --global dotnet-ef --version 10.0.0`
- **Python 3** (to run automated integration and structure tests)

## 1. Configure Neon PostgreSQL & Secrets (User Secrets / Env Vars)

Never commit connection strings, JWT signing keys, or SMTP credentials to source control. Configure them via .NET User Secrets or environment variables.

### Neon PostgreSQL connection string

```powershell
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=YOUR_NEON_HOST;Database=neondb;Username=neondb_owner;Password=YOUR_ROTATED_PASSWORD;SSL Mode=Require;Channel Binding=Require;Maximum Pool Size=30;Timeout=30" --project Backend/MDMS.API
```

Environment variable alternative:

```powershell
$env:ConnectionStrings__DefaultConnection = "Host=YOUR_NEON_HOST;Database=neondb;Username=neondb_owner;Password=YOUR_ROTATED_PASSWORD;SSL Mode=Require;Channel Binding=Require;Maximum Pool Size=30;Timeout=30"
# or
$env:NEON_DATABASE_CONNECTION_STRING = "..."
```

### JWT signing key (required, minimum 32 characters)

```powershell
$bytes = New-Object byte[] 48
$rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
$rng.GetBytes($bytes); $rng.Dispose()
dotnet user-secrets set "Jwt:SigningKey" ([Convert]::ToBase64String($bytes)) --project Backend/MDMS.API
```

### Optional SMTP (password reset & account setup emails)

When SMTP is not configured, the API does not fail and explicitly reports that SMTP delivery is disabled without falsely claiming an email was sent.

```powershell
dotnet user-secrets set "Smtp:Host" "smtp.example.com" --project Backend/MDMS.API
dotnet user-secrets set "Smtp:Port" "587" --project Backend/MDMS.API
dotnet user-secrets set "Smtp:EnableSsl" "true" --project Backend/MDMS.API
dotnet user-secrets set "Smtp:From" "noreply@example.com" --project Backend/MDMS.API
dotnet user-secrets set "Smtp:Username" "SMTP_USER" --project Backend/MDMS.API
dotnet user-secrets set "Smtp:Password" "SMTP_PASSWORD" --project Backend/MDMS.API
```

### Optional Google Maps API key (Frontend)

When `Maps:GoogleApiKey` is blank, the Enterprise/Zone geographical map automatically uses **Leaflet + OpenStreetMap** fallback:

```powershell
dotnet user-secrets set "Maps:GoogleApiKey" "YOUR_GOOGLE_MAPS_KEY" --project Frontend/MDMS.Web
```

## 2. Restore, Build, Migrate & Seed

Or run `./PHASE2_SETUP.ps1` after setting `ConnectionStrings:DefaultConnection`.

```powershell
dotnet restore MDMS.sln
dotnet build MDMS.sln
dotnet ef database update --project Backend/MDMS.Infrastructure --startup-project Backend/MDMS.API
$env:ASPNETCORE_ENVIRONMENT = "Development"
dotnet run --project Backend/MDMS.API -- --seed
```

Existing migrations in `Backend/MDMS.Infrastructure/PostgreSql/Migrations`:
- `20261202100514_InitialCreate` (Phase 1 schema)
- `20261206165418_Phase2IdentityAndOperations` (Additive ASP.NET Core Identity tables, `Users.IdentityUserId`, `Zones.Latitude/Longitude`, `ImportJobs`, `UserInboxNotifications`)

## 3. Run Backend & Frontend

Open two terminals from `MDMS/`:

**Terminal 1 — Backend API (`http://localhost:5046`, Swagger at `/swagger`):**

```powershell
$env:ASPNETCORE_ENVIRONMENT = "Development"
dotnet run --project Backend/MDMS.API --launch-profile http
```

**Terminal 2 — Frontend MVC (`http://localhost:5080`):**

```powershell
dotnet run --project Frontend/MDMS.Web --launch-profile http
```

## 4. Development Login Credentials

All development seed accounts share the development-only password **`ChangeMe!2026`** (never use in production):

| Role | Email | Scope |
| --- | --- | --- |
| Enterprise Admin | `sana.iyer@example.test` | Organisation-wide |
| Zone Admin (North Delhi) | `zone1.admin@example.test` | Zone 1 only |
| Zone Admin (South Delhi) | `zone2.admin@example.test` | Zone 2 only |
| Zone Admin (East Delhi) | `zone3.admin@example.test` | Zone 3 only |
| Zone Admin (West Delhi) | `zone4.admin@example.test` | Zone 4 only |
| End-user (Active) | `asha.kapoor@example.test` | Customer 101 (2 meters) |
| End-user (Deactivated sample) | `ravi.kapoor@example.test` | Deactivated account test |

## 5. API Endpoint Documentation

All endpoints under `/api` (except `/api/auth/login`, `/api/auth/forgot-password`, `/api/auth/reset-password`) require `Authorization: Bearer <JWT>`.

- **Auth**: `POST /api/auth/login`, `POST /api/auth/logout`, `POST /api/auth/forgot-password`, `POST /api/auth/reset-password`, `POST /api/auth/change-password`
- **Zones** (`EnterpriseAdmin`): `GET /api/zones`, `GET /api/zones/{id}`, `POST /api/zones`, `PUT /api/zones/{id}`, `PATCH /api/zones/{id}/status`
- **Customers** (`ZoneAdmin` create/edit/status; `EnterpriseAdmin,ZoneAdmin` read/export): `GET /api/customers`, `GET /api/customers/{id}`, `POST /api/customers`, `PUT /api/customers/{id}`, `PATCH /api/customers/{id}/status`, `GET /api/exports/customers`
- **Meters** (`EnterpriseAdmin,ZoneAdmin` write/export; scoped reads for `Customer`): `GET /api/meters`, `GET /api/meters/{id}`, `POST /api/meters`, `PUT /api/meters/{id}`, `PATCH /api/meters/{id}/status`, `POST /api/meters/bulk-deactivate`, `GET /api/exports/meters`, `GET /api/meters/{id}/readings`, `GET /api/meters/{id}/usage`
- **Users** (`EnterpriseAdmin`): `GET /api/users`, `GET /api/users/{id}`, `POST /api/users/zone-admins`, `PUT /api/users/{id}`, `PATCH /api/users/{id}/status`
- **CSV Imports**: `POST /api/imports/customers?confirm=false|true` (`ZoneAdmin`), `POST /api/imports/meters?confirm=false|true` (`EnterpriseAdmin,ZoneAdmin`) — *All-or-nothing transactional policy with preview & row-level error CSV*.
- **Bills (Read-only)**: `GET /api/bills`, `GET /api/bills/{id}`, `GET /api/me/meters`, `GET /api/me/bills`, `GET /api/me/bills/{id}`, `GET /api/bills/{id}/pdf`
- **Alerts & Audit Logs**: `GET /api/alerts`, `GET /api/audit-logs`, `GET /api/reports/audit-logs`, `GET /api/reports/audit-logs/pdf`
- **Notifications**: `GET /api/notifications`, `GET /api/notifications/unread-count`, `PATCH /api/notifications/{id}/read`, `POST /api/notifications/read-all`
- **Profile & Settings**: `GET/PUT /api/settings/profile`, `GET/PUT /api/settings/preferences`, `GET/PUT /api/settings/zone`, `GET/PUT /api/settings/enterprise`
- **Map, Dashboards & Reports**: `GET /api/map/zones`, `GET /api/dashboard/enterprise`, `GET /api/dashboard/zone`, `GET /api/dashboard/end-user`, `GET /api/reports/consumption`, `GET /api/reports/consumption/csv`, `GET /api/reports/consumption/pdf`, `GET /api/reports/enterprise`, `GET /api/reports/enterprise/csv`, `GET /api/reports/enterprise/pdf`
- **Legacy Phase 1 routes**: Moved to `/api/legacy/*` and restricted to `EnterpriseAdmin`.

## 6. Verification & Tests

Run structural checks:

```powershell
python Tests/test_project_structure.py
```

With both `MDMS.API` and `MDMS.Web` running:

```powershell
python Tests/test_phase2_integration.py
```

Set `MDMS_JWT_KEY` to your User Secrets `Jwt:SigningKey` to include expired-JWT signature verification in the test run.
