# eAccountNoteService

ASP.NET Core Web API port of the legacy EAccountNote application.

## Project Overview

This service exposes APIs for managing:

- **Accounts / Items / Users / Orgs**
- **Charge Orders and Payments**
- **Advance Charges**
- **Bank Statements and Reconciliation**

The codebase replaces legacy `NV.DBManager` and DataTable logic with async Dapper-based services.

## Prerequisites

- .NET 8 SDK installed
- SQL Server with the EAccountNote schema and stored procedures
- Environment-specific `ConnectionStrings:DefaultConnection` configured in `appsettings.Development.json` / `appsettings.Production.json`

## Configuration (Environments)

Environment-specific settings are managed via ASP.NET Core `appsettings.{Environment}.json` files — you do **not** need to edit `appsettings.json` when switching between dev and prod.

| Environment | Config File | URL / Port | Database |
| :--- | :--- | :--- | :--- |
| **Shared** | `appsettings.json` | — | Shared defaults (Logging, Serilog, CORS, SMS/Email, `RolePermissions`) |
| **Development** | `appsettings.Development.json` | `http://localhost:5239` (from `launchSettings.json`) | `localhost,1433` / `eAccountNote` |
| **Production** | `appsettings.Production.json` | `http://0.0.0.0:5040` | `82.112.238.205` / `eAccountNote2` |

`appsettings.Development.json` is automatically excluded from `dotnet publish` (`CopyToPublishDirectory="Never"` in `eAccountNoteService.csproj`).

## Build

From the project folder:

```bash
cd eAccountNoteService
dotnet build
```

## Run

### 1. Development (default locally)
```bash
cd eAccountNoteService
dotnet run
```
- Uses `Properties/launchSettings.json` (`ASPNETCORE_ENVIRONMENT=Development`), which automatically loads `appsettings.json` + `appsettings.Development.json`.
- Runs on `http://localhost:5239` with Swagger enabled.

### 2. Production (running locally)
Pass `--no-launch-profile` so `launchSettings.json` does not force `Development`:
```bash
dotnet run --no-launch-profile --environment Production
```
- Loads `appsettings.json` + `appsettings.Production.json`.
- Runs on `http://0.0.0.0:5040`.

### 3. Production (VPS / Published DLL)
```bash
# Production is the default when ASPNETCORE_ENVIRONMENT is unset
dotnet eAccountNoteService.dll

# Or explicitly:
ASPNETCORE_ENVIRONMENT=Production dotnet eAccountNoteService.dll
```
When deployed via `devops/deploy.sh` and run via systemd (`devops/app.service`), `ASPNETCORE_ENVIRONMENT=Production` is used automatically.

## Authentication

Most controllers/actions are protected by `AuthActionFilter` which validates the `accesskey` and `userid` headers via `dbo.IsValidAccessKey`.

To call protected APIs, send headers:

- `accesskey: <token-from-login>`
- `userid: <numeric-user-id>`

Controllers/actions decorated with `SkipAuthFilterAttribute` bypass this check.

## Key Charge Order Endpoints

All below routes are under `ChargeOrderController` (`/ChargeOrder/...`).

- `GET /ChargeOrder/latestEntity?orgId=`
- `GET /ChargeOrder/getRecord?id=`
- `GET /ChargeOrder/payAccounts?profileId=`
  - Returns accounts with pending charges for the given profile.
- `GET /ChargeOrder/payCharges?orgId=&accountId=`
  - Returns pending charge rows for a member.
- `POST /ChargeOrder/chargePayment`
  - Body: `ChargePayTrans`
  - Validates `TransactionId` (when `TransMode == 0`) and inserts `ChargePayTrans` plus matching `Transaction` rows in a single DB transaction.
- `POST /ChargeOrder/updateChargePayTrans`
  - Body: `ChargePayTrans` (with `Source` = `CPT` or `CCPT`)
  - Updates either `ChargePayTrans` or `CummulativeChargePayTrans` and re-validates `TransactionId` uniqueness.
- `POST /ChargeOrder/cummulativeChargePayment`
  - Body: `CummulativeChargePayTrans`
  - Splits a payment amount across multiple pending `ChargePayeeDetail` rows, inserts a `CummulativeChargePayTrans` parent and multiple `ChargePayTrans` children, and optionally updates bank-statement reconciliation.

## Bundled JavaScript

The frontend scripts are bundled using **BuildBundlerMinifier** via `bundleconfig.json`.

- Source scripts are under `wwwroot/scripts/...`
- The bundle output `wwwroot/scripts/eaccountnote.bundle.min.js` is referenced from `wwwroot/index.html`.

To re-generate bundles, run:

```bash
 dotnet build
```

## Notes

- Transactional logic uses `DapperService.ExecuteInTransactionAsync` to ensure consistency across related inserts/updates.
- Many services have been ported to async patterns (`Task<T>` with Dapper) while preserving legacy SQL and stored procedure semantics.

## Build JS (JSX Compilation)

Follow these instructions to compile JSX files into standard JavaScript.

### Environment Version Prerequisites
- **Node.js:** `8.17.0`
- **npm:** `6.13.4`

### Setup Babel Compiler
1. Install `babel-cli` globally:
   ```bash
   npm install -g babel-cli
   ```

2. Switch to the project root:
   ```bash
   cd c:\Users\LENOVO\PROJECTS\eAccountNoteService
   ```

3. Install presets:
   - **`babel-preset-es2015`** (optional, if your code uses ES6 standards):
     ```bash
     npm install babel-preset-es2015
     ```
   - **`babel-preset-react`** (required):
     ```bash
     npm install babel-preset-react
     ```

### Compile `.jsx` to `.js`
1. Switch to the project root:
   ```bash
   cd c:\Users\LENOVO\PROJECTS\eAccountNoteService
   ```

2. Compile source files from the JSX folder to the JavaScript folder:
   - **Workspace Paths:**
     ```bash
     babel JSScripts/EAccountNoteJsx -d JSScripts/eaccountnotejs
     ```
   - **Alternative/Legacy Paths:**
     ```bash
     babel scripts/eaccountnotejsx -d scripts/eaccountnotejs
     ```
