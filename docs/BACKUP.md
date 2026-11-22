# Backup & recovery (solo ASP.NET)

User forecast data lives in **Postgres**. Original Excel/CSV uploads are parsed and discarded — a database dump recovers every account’s dataset.

## Copy layout

```
Primary Copy
├── Development PC (this repo + Docker Postgres)

Backup 1
├── GitHub private repository (source code)

Backup 2
├── OneDrive (DB dumps + optional repo zip)

Backup 3
├── External SSD (same as Backup 2)
```

## What to back up

| Asset | How |
|--------|-----|
| Source code | `git push` to a **private** GitHub repo |
| Database (all user datasets) | `scripts/backup-db.ps1` → timestamped `.sql` / `.dump` |
| Secrets | User-secrets / env vars — **never** commit `appsettings.Development.json` or JWT keys |
| Raw uploads | Not stored on disk in this app |

## Daily routine (suggested)

1. Commit and push code when you finish work.
2. Run `scripts/backup-all.ps1` (or schedule it in Task Scheduler).
3. Confirm the dump appeared in OneDrive and/or the external drive.

## Recovery scenarios

| If this happens | Recover with |
|-----------------|--------------|
| Cursor corrupts a file | Git history / GitHub |
| Accidental delete of code | Git / GitHub |
| SQL Server / Postgres crashes | Restore latest `pg_dump` |
| Windows dies | Reinstall, clone repo, restore dump into Docker Postgres |
| PC stolen | GitHub + OneDrive/SSD dumps |

## Restore a dump (Postgres in Docker)

```powershell
# Example: restore into the compose database on port 5433
Get-Content .\backups\dfh-YYYYMMDD-HHMM.sql | docker exec -i dfh-postgres psql -U dfh -d dynamic_forecast_hub
```

Adjust container name/user/db if yours differ (`docker compose ps`).

## Security checklist (ops — not all automated here)

- [ ] HTTPS via Cloudflare (when hosted)
- [ ] MFA on GitHub, OneDrive, hosting accounts
- [ ] Secrets in environment variables / user-secrets
- [ ] Parameterized queries (EF Core — in place)
- [ ] Input validation on auth and API DTOs
- [ ] Dependabot / automatic dependency updates on GitHub
- [ ] Private GitHub repository
- [ ] No API keys in source
