# SCRIPTS

PowerShell utility scripts for local development and CI. Run all scripts from the **repository root** unless noted otherwise.

---

## Scripts

| File | Purpose |
|------|---------|
| `setup.ps1` | First-time setup: checks for the .NET SDK and Azure CLI (printing `winget` install hints for anything missing), checks `az login` and Key Vault access, then restores and builds the solution. |
| `start-dev.ps1` | Stops a stale PoTraffic host, then launches the API + Blazor client on 5001 (or 5011/5021 if another app holds 5001) against real Azure Table Storage (`potrafficstorage2` via `az login`). |
| `stop-dev.ps1` | Stops any running local PoTraffic API host processes. |
| `run-tests.ps1` | Runs all four tiers and writes `TestResults/test-report.html`. Integration uses an isolated in-memory Table Store; the E2E tiers get a `Test` host started and stopped for them on `http://localhost:5150`. |
| `run-e2eui.ps1` | Runs the E2E tiers against the **Release publish** (`dotnet publish -c Release`, the build that deploys): publishes, starts the published app as the `Test` host on 5150, runs `tests/PoTraffic.E2EUI` (`-Tier E2EAPI` or `-Tier All` for the API tier too), then stops everything it started. |
| `post-deploy-smoke.ps1` | Run by hand after a deploy (the deploy workflow no longer runs it), against any instance. Browser-style smoke checks against a freshly-deployed App Service instance: `/health/json` (dependency status), `/health/ready` (hydration complete), `GET /` (render-tree / Blazor bundle hash), `/api/diag/keyvault` (Key Vault + Managed Identity wiring, optional). Exits non-zero if any check fails. |

---

## Prerequisites

- .NET 10 SDK (`global.json` pins the version)
- Azure CLI (`az login` for real Azure Table Storage & Key Vault access)
- PowerShell 7+

---

## Quick start (first checkout)

```powershell
# Stops any stale PoTraffic processes and launches the app against Azure Table Storage
./scripts/start-dev.ps1
```
