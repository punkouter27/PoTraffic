# AGENTS.md

PoTraffic is a standalone .NET 10 Blazor WebAssembly + ASP.NET Core Minimal API app (hosted on Azure App Service) measuring commute volatility. Read [README.md](README.md), [docs/development.md](docs/development.md), and [docs/AGENTS_REFERENCE.md](docs/AGENTS_REFERENCE.md) for full architecture, verification commands, and conventions.

## Core Rules
- **Ownership:** This repo owns all its code; never sync or import code across repos. Only Azure resources in `PoShared` (`kv-poshared2`, shared plan/MI) are shared.
- **Branching:** Commit directly to `master` (no feature branches or extra worktrees). Stage only touched files. Pushing `master` triggers production deploy (`.github/workflows/deploy.yml`); never push unless asked.
- **Stack:** `.slnx`, `global.json` (`10.0.400`), `Directory.Build.props` (`Nullable=enable`, `TreatWarningsAsErrors=true`), central packages in `Directory.Packages.props`. Vertical slices under `Features/`, Serilog via `ILogger<T>`, FluentValidation registered by type.
- **UI & Auth:** Radzen Blazor components only (zero raw `<button|input|select|textarea>` in `.razor`; Radzen CSS loads first via `css/vendor.css`). Sticky `.po-header` (title left, email + gear right) and `<footer class="po-version">vYYMMDD</footer>` (fixed bottom-right desktop, static in-flow <= 768px). Microsoft Entra sign-in; `/login` renders only the title and one sign-in button.
- **Storage:** Real Azure Table Storage (`potrafficstorage2`) locally (`DefaultAzureCredential`) and in Azure (Managed Identity). Never use storage emulators; `TableStorageExtensions.EnsureNotEmulator` rejects them. `Test` host and integration tests use `InMemoryTableStore`.
- **Diagnostics & Tests:** `/diag` (`GET /api/diag`) probes all configured services (`api`, `storage`, `scheduler`, `google-maps`, `weather`, `holidays`, `incidents`, `keyvault`, `microsoft-sign-in`, `telemetry`, `push`). Respect test caps (Unit <= 100, Integration <= 50, E2E API <= 25, E2E UI <= 25). Verify with `dotnet build PoTraffic.slnx -c Release` and targeted `dotnet test --filter <changed>`.
- **Agent rules:** Only run tests related to recently changed functionality — never run ALL tests. Always ask 3 follow-up questions on the work just done. Any answer over 100 words must include a simple TL;DR of 20 words or less.
