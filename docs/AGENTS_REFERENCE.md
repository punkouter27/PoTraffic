# PoTraffic — Agent Reference

Detailed reference moved out of [AGENTS.md](../AGENTS.md) so the root instruction file stays concise (< 300 words). Also see [README.md](../README.md) and [docs/development.md](development.md).

## 1. Po Web App Standard (this repo)

This repo owns every file in it. Nothing is generated from, synced with, or required to stay identical to another repository. Only Azure resources in the `PoShared` resource group may be shared; code may not.

### Repo skeleton
- `README.md`, `AGENTS.md` (< 300 words), `docs/AGENTS_REFERENCE.md`, `docs/development.md`
- `PoTraffic.slnx`, `global.json` (`10.0.400`), `Directory.Build.props`, `Directory.Packages.props`, `.editorconfig`
- `src/PoTraffic.Api`, `src/PoTraffic.Client`, `src/PoTraffic.Shared`, `src/PoTraffic.Mobile`
- `tests/PoTraffic.Unit`, `tests/PoTraffic.Integration`, `tests/PoTraffic.E2EAPI`, `tests/PoTraffic.E2EUI`
- `infra/main.bicep`, `infra/main.bicepparam`, `scripts/`, `.github/workflows/deploy.yml` (the only workflow)

### Page shell (every page, signed in or out, including `/login`)
- Header `.po-header` (56px sticky): `PoTraffic` top-left (`.po-header__title`, links to `/`).
- Top-right `.po-header__actions`: signed-in email (`.po-header__email`, 16ch ellipsis on phones) or **Sign in** (`po-link-btn filled small`), plus settings gear (`/settings`). On `/login`, header is title-only (`TitleOnly="true"`).
- Version badge `<footer class="po-version">vYYMMDD</footer>` (`Layout/BuildVersion.razor`), stamped once as `BuildVersion` in `Directory.Build.props`. Fixed bottom-right on desktop (`> 768px`), static in-flow below content on phones (`<= 768px`).
- Tokens from `wwwroot/css/po-tokens.css` (`--po-*`), light/dark via `prefers-color-scheme`, >= 4.5:1 contrast.
- Signed-out visitors see no bottom nav and trigger no 401 console errors.

### Components (Radzen), validation, and auth
- Every interactive control uses Radzen (`Radzen.Blazor`); raw `<button>`, `<input>`, `<select>`, `<textarea>` are disallowed in `.razor` files (read-only `<table>` in `VolatilityHeatmap.razor` is the sole native exception).
- Radzen CSS loads ONCE and FIRST via `css/vendor.css` (`@import url("../_content/Radzen.Blazor/css/default.css") layer(vendor);`) before any app CSS.
- FluentValidation validators are registered by type in `Infrastructure/ValidationExtensions.cs` (API) and `Program.cs` (Client).
- ONE layout (`MainLayout`), `NotFound`, and `StateCard`/`LoadingErrorCard`/`SectionErrorBoundary`.
- Auth: Microsoft Entra OAuth. `/login` renders ONLY the `PoTraffic` heading and ONE "Sign in with Microsoft" button. Development/Test hosts expose a URL-only fake sign-in (`GET /api/auth/guest-login?returnUrl=/dashboard`), never mapped in Production.

### Health & `/diag` contract
- `GET /health/live` (liveness, `X-Commit: <sha>`), `GET /health` (readiness), `GET /health/ready` (hydration), `GET /health/json`, and anonymous `GET /api/diag` (`DiagReportDto`).
- UI route `/diag` ONLY ("System status"): banner + **API**, **Data**, **Services** sections.
- Probes every configured service (`api`, `storage`, `scheduler`, `google-maps`, `weather`, `holidays`, `incidents`, `keyvault`, `microsoft-sign-in`, `telemetry`, `push`) with 60s caching (`CachedHealthReport` / `ServiceProbes`) and neutral `Off` status for intentionally disabled optional services.

### Storage & Azure
- Real Azure Table Storage (`potrafficstorage2`) locally (via `DefaultAzureCredential` / `az login`) and in Azure (Managed Identity). Local storage emulators are explicitly refused by `TableStorageExtensions.EnsureNotEmulator`.
- Automated `Test` host and `PoTraffic.Integration` use `InMemoryTableStore` (no Docker or storage emulator).
- Shared Azure resources (`kv-poshared2`, App Service Plan, shared managed identity) live in `PoShared`. Every app/CI role assignment lives in `scripts/ensure-azure-access.ps1`.
- Do not use `dotnet user-secrets`; store non-secret config in `appsettings*.json` and secrets in Key Vault (`KeyVault:Uri`).

## 2. Verification commands

| What | Command | Notes |
|---|---|---|
| Format | `dotnet format PoTraffic.slnx --verify-no-changes` | Must exit 0 |
| Build | `dotnet build PoTraffic.slnx -c Release` | `TreatWarningsAsErrors=true` |
| Unit | `dotnet test tests/PoTraffic.Unit -c Release` | Pure, no I/O (97 / 100 cap) |
| Integration | `dotnet test tests/PoTraffic.Integration -c Release` | WAF + `InMemoryTableStore` (38 / 50 cap) |
| E2E API | `E2E_BASE_URL=http://localhost:5150 dotnet test tests/PoTraffic.E2EAPI -c Release` | Needs Test host (13 / 25 cap) |
| E2E UI | `E2E_HEADED=0 E2E_BASE_URL=http://localhost:5150 dotnet test tests/PoTraffic.E2EUI -c Release` | Needs Test host + Playwright (18 / 25 cap) |
| Release E2E | `pwsh scripts/run-e2eui.ps1 -Tier All` | Publishes Release + runs E2EAPI & E2EUI |
| Screenshots | `pwsh scripts/screenshots.ps1 -Feature <kebab-name>` | Writes git-ignored `SCREENSHOTS/{YYMMDD}-{feature}.{html,png}` |

## 3. Working rules & concurrent work
- Work directly on `master`; do not create feature branches or extra worktrees.
- Before committing: `git fetch origin && git rebase --autostash origin/master`; stage only changed paths (never `git add -A` / `git add .`).
- Pushing `master` runs `.github/workflows/deploy.yml` (format, Release build, Unit, Integration, publish, deploy, confirm `/health/live` `X-Commit`, plus parallel non-blocking `mobile` Android build). Do not push unless asked.
- Hosting: App Service F1 (`potraffic-api-win2`, live at https://potraffic-api-win2.azurewebsites.net). Never run test suites against the live site.
- Deliberate deviations: read-only `<table>` in `VolatilityHeatmap.razor`; `PoTraffic.Client` is not `IsTrimmable` (routable pages); App Service retains legacy name `potraffic-api-win2`.
