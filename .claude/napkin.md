# Napkin Runbook

## Curation Rules
- Re-prioritize on every read.
- Keep recurring, high-value notes only.
- Max 10 items per category.
- Each item includes date + "Do instead".

## Ponytail & Token Savings (Highest Priority)
1. **[2026-12-08] Ponytail is the default token-saver for this workspace**
   Do instead: keep user hooks in `%USERPROFILE%\.cursor\hooks.json` pointing at `ponytail/hooks/*.js`; do not add `.cursor/rules/ponytail.mdc` (rule overrides hooks and blocks level switching).
2. **[2026-12-08] Active mode + controls**
   Do instead: treat mode as `full` unless told otherwise; switch with plain chat `/ponytail lite|full|ultra|off`; stop with `stop ponytail` / `normal mode`; reinstall with `node ponytail/scripts/cursor-hooks.js install`.
3. **[2026-12-08] Skills live under `.cursor/skills/`**
   Do instead: use project skills `napkin`, `ponytail`, `ponytail-audit`, `ponytail-debt`, `ponytail-gain`, `ponytail-help`, `ponytail-review` (copied from `ponytail/skills/`); refresh copies after ponytail updates.
4. **[2026-12-08] Prefer napkin + codebase map over re-scanning**
   Do instead: read this file first every session; reuse Ponytail’s injected map; only open files when details are needed.
5. **[2026-12-08] Smallest complete change wins**
   Do instead: reuse existing helpers/services/components; never add deps for a few lines; delete over abstract; finish callers/tests the change breaks.
6. **[2026-12-08] Subagents do not get Ponytail injection in Cursor**
   Do instead: keep Task/Explore prompts short and point them at napkin paths; do not rely on subagents to follow lazy-senior rules unless you paste them.
7. **[2026-12-08] Node must be on PATH for hooks**
   Do instead: verify `node -v` works in a normal shell; hooks run via PowerShell on Windows (~1s per prompt).

## Execution & Validation
1. **[2026-12-08] Standard local stack**
   Do instead: `docker compose up -d` → `dotnet run --project backend/src/DynamicForecastHub.Api` → `cd frontend; npm run dev` (ports FE `43127`, API `5289`, Postgres `5433`).
2. **[2026-12-08] Prefer project scripts over inventing commands**
   Do instead: frontend `npm run dev|build|lint`; backend `dotnet run` / `dotnet build` on `DynamicForecastHub.slnx`; backups via `scripts/backup-*.ps1`.
3. **[2026-12-08] Product truth is docs/GUIDE.md**
   Do instead: treat `docs/GUIDE.md` as the living product doc and `docs/RULES.txt` as normative rules; workbook dumps only in `.cursor/workbook_analysis/`.
4. **[2026-12-08] Local API auth**
   Do instead: use cookie JWT via the app login; mock BC demo stays on `/imports` + `ImportsController`.
5. **[2026-12-08] Env templates, never commit secrets**
   Do instead: copy root `.env.example` / `frontend/.env.example`; keep JWT/DB/SMTP in user-secrets or env (`Jwt__Key`, `ConnectionStrings__Default`, `API_PROXY_TARGET`).

## Project Map
1. **[2026-12-08] Repo shape**
   Do instead: work in `backend/` (ASP.NET), `frontend/` (Next.js), `scripts/`, `docs/`, `ponytail/` (agent tooling), `backups/`, `.github/dependabot.yml`; ignore `.next`, `node_modules`, `bin/obj`.
2. **[2026-12-08] Backend layers (net10.0)**
   Do instead: Api Controllers → Application Services/Abstractions → Domain Entities/Enums → Infrastructure (EF/Npgsql, CSV import + mock BC, ClosedXML schedule helpers, Auth, Email).
3. **[2026-12-08] API surface (Controllers)**
   Do instead: route work through Actuals, Ap, Ar, Audit, Auth, Bank, ColumnConfig, Dashboard, DataSources, Forecasts, Fx, History, Imports, Lineage, ManualAdjustments, Overrides, Pivot, Recurring, Setup, Snapshots, Variance (no Pipeline/Validation; profile via Auth `/me`).
4. **[2026-12-08] Core application services**
   Do instead: reuse ForecastEngine, WeekWindowRollService, RecurringService, BankService, OpenItemReviewService, OverrideService, VarianceService, SnapshotService, FinanceHistoryService before writing new forecast logic.
5. **[2026-12-08] Frontend routes (App Router)**
   Do instead: product pages under `frontend/src/app/` — dashboard, forecasts, ar, ap, bank, actuals, variance, setup, recurring, adjustments, data-sources, imports, pivot, rules, snapshots, storage, audit, profile, auth; `/` redirects to `/login` (no marketing pages).
6. **[2026-12-08] Frontend shared code**
   Do instead: call `frontend/src/lib/api.ts` for HTTP; shell/layout via `components/app-shell`, `auth-provider`, `shell-router`, `product-gate`; UI primitives in `components/ui/`.
7. **[2026-12-08] Domain model cheat sheet**
   Do instead: key entities Ar/ApOpenItem + Overrides, BankTransaction + BankCategorisationRule, ForecastSetup/Run/Line/Adjustment/Snapshot, ManualAdjustment, RecurringAmount, ImportBatch, AppUser/RefreshToken, FxRate, HistoricalWeekStat.
8. **[2026-12-08] Data-in paths**
   Do instead: payment-history CSV on Data Sources (AR/AP panels) + bank CSV on `/bank` + optional Demo mock `/imports`; re-import archives prior live rows (`IsLive=false`) with cashflow snapshot on `ImportBatch`; no live BC / Excel AR/AP ingest.

## Frontend Packages
1. **[2026-12-08] Locked runtime stack**
   Do instead: stay on Next `15.1.0`, React `19`, Tailwind `3.4.x`, Recharts `3.x`, lucide-react, clsx/tailwind-merge, IBM Plex Sans + Outfit fonts unless a task explicitly upgrades.
2. **[2026-12-08] Patch updates available (safe-ish)**
   Do instead: when asked to refresh deps, prefer wanted patches: `@fontsource/*` 5.3.1, `@types/react` 19.3.3, `lucide-react` 1.88, `postcss` 8.5.34, `recharts` 3.11.3, `tailwind-merge` 3.7.3.
3. **[2026-12-08] Major upgrades are deliberate**
   Do instead: do not jump Next 16 / Tailwind 4 / ESLint 10 / TypeScript 7 / Framer 15 without an explicit upgrade task and regression pass.
4. **[2026-12-08] API proxy**
   Do instead: leave `NEXT_PUBLIC_API_URL` empty; Next rewrites `/api/*` → `API_PROXY_TARGET` (default `http://localhost:5289`).

## Backend Packages
1. **[2026-12-08] Locked runtime stack**
   Do instead: keep TFM `net10.0` with EF Core / Identity / JwtBearer / OpenApi / Swashbuckle / Npgsql around `10.0.x`; ClosedXML `0.105.x`; JWT tokens package `8.x`.
2. **[2026-12-08] Do not chase net11 packages yet**
   Do instead: ignore NuGet “Latest 11.0.0” bumps for AspNetCore/EF/Npgsql until the solution targets that framework.
3. **[2026-12-08] Security note: Microsoft.OpenApi 2.3.0**
   Do instead: when touching API OpenAPI deps, upgrade `Microsoft.OpenApi` past 2.3.0 (NU1903 / GHSA-v5pm-xwqc-g5wc) while staying compatible with Swashbuckle 10.
4. **[2026-12-08] NU1510 prune warnings on Infrastructure**
   Do instead: prefer FrameworkReference-provided Microsoft.Extensions.* packages; remove redundant PackageReferences when cleaning deps.
5. **[2026-12-08] Dependabot covers nuget + npm + actions weekly**
   Do instead: review PRs from `.github/dependabot.yml` (`/backend`, `/frontend`, `/`) instead of ad-hoc bulk upgrades.

## Scripts & Ops
1. **[2026-12-08] DB backup**
   Do instead: `scripts/backup-db.ps1` dumps `dfh-postgres` → `backups/dfh-<stamp>.sql` via `docker exec … pg_dump`.
2. **[2026-12-08] Backup fan-out**
   Do instead: `scripts/backup-all.ps1` runs dump then copies to `$env:DFH_ONEDRIVE_BACKUP` / `$env:DFH_SSD_BACKUP` (or OneDrive default folder).
3. **[2026-12-08] Postgres connection**
   Do instead: `Host=localhost;Port=5433;Database=dynamic_forecast_hub;Username=dfh;Password=dfh_dev_password` (compose default); change for non-dev.
4. **[2026-12-08] Recovery doctrine**
   Do instead: follow `docs/BACKUP.md` — code via git, datasets via SQL dumps; uploads are not kept on disk after parse.

## Shell & Command Reliability
1. **[2026-12-08] PowerShell-first on this machine**
   Do instead: use single-quoted literals; avoid bash HEREDOCs unless Git Bash/WSL; prefer absolute Windows paths in tool args.
2. **[2026-12-08] Docker required for Postgres**
   Do instead: confirm container `dfh-postgres` is healthy before API runs that need DB.

## Domain Behavior Guardrails
1. **[2026-12-08] Keep changes scoped to the ask**
   Do instead: touch only files needed; skip drive-by refactors across FE/BE/ponytail.
2. **[2026-12-08] Forecast product invariants**
   Do instead: single Expected forecast (no scenarios); W1 Monday auto-managed; week roll uses Australia/Sydney; Combined = base+manual, Rolling = bank actuals for closed weeks else Combined.
3. **[2026-12-08] Default lags / FX**
   Do instead: AR lag 7, AP lag 45 unless Setup says otherwise; AP amounts in Outstanding AUD with FxService / supplier currency rules.
4. **[2026-12-08] Line keys mirror Setup catalogue**
   Do instead: reuse keys like `customer_receipts`, `vendor_payments`, `gst_bas`, `payroll`, `ignore` (bank-only) from GUIDE §3 — do not invent parallel taxonomies.
5. **[2026-12-08] Ponytail checkout is tooling, not product**
   Do instead: avoid editing `ponytail/` unless the task is about agent tooling; product work stays in backend/frontend/docs/scripts.
6. **[2026-12-08] Known backend dead weight (do not rebuild)**
   Do instead: treat as cut candidates unless product re-enables them — `DemoAuthHandler` (unregistered), `StubEntraTokenValidator` (never called), `HistoricalWeekProfileBuilder` + `HistoricalWeekStat` writes (always cleared empty), `ValidationController` (no FE), `PlannedCashService` (alias of Recurring), `BcGlEntry` (demo-only), no backend test projects. Profile is Auth `/me`, not a ProfileController.

## User Directives
1. **[2026-12-08] Communicate directly and concisely**
   Do instead: lead with the answer; expand only when asked.
2. **[2026-12-08] Commit/push only when explicitly asked**
   Do instead: wait for a clear commit or PR request before staging.
3. **[2026-12-08] Maximize token savings via Ponytail + napkin**
   Do instead: keep Ponytail hooks healthy, napkin current, and avoid re-deriving architecture that is already written here.
