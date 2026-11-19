# Dynamic Forecast Hub (MVP)

Data in (Demo mock **or** Excel **or** payment-history CSV **or** live Business Central) → AR/AP review → **13-week cashflow** → adjustments → push back to Excel / dashboard with lineage.

## Docs (start here)

| File | What it is |
| --- | --- |
| [`docs/RULES.txt`](docs/RULES.txt) | Plain-text **rules** (v2.2_AP_FX) |
| [`docs/USER_GUIDE.md`](docs/USER_GUIDE.md) | Click-by-click **guide** |
| [`docs/HOW_IT_WORKS.md`](docs/HOW_IT_WORKS.md) | **Explanation** of how the whole system works |
| [`docs/WORKBOOK_V22_PARITY.md`](docs/WORKBOOK_V22_PARITY.md) | Deep workbook ↔ app calculation map |

## Architecture

```
Demo mock / Excel upload / Live BC
    → ImportBatch → AR/AP Review
    → WeeklyForecastEngine (invoice rows × 13 weeks)
    → Spreadsheet + statistical charts → ExecutiveDashboard
```

## How to run

```bash
docker compose up -d
cd backend && dotnet run --project src/DynamicForecastHub.Api
cd frontend && npm run dev
```

- Frontend: http://localhost:43127  
- API: http://localhost:5289  

Demo user header: `X-Demo-User: finance.analyst@demo.local` (automatic in UI).

## Data Sources (real testing)

Open **Data Sources** and pick a mode:

### Excel only / payment CSV

1. **Payment history CSV** (e.g. `samples/Dataset.csv`): Data Sources → Preview → Import. Maps customer invoices/payments into AR (top N by amount; due dates rebased into the next 13 weeks). Receivables/clearing history — not vendor AP.  
2. Or download AR / AP Excel templates, fill columns, **Preview mapping** → confirm the sheet grid and column links (pick sheet / header row, remap if needed) → Import  
3. Accept on AR/AP → run Forecasts  

**AR columns:** ExternalId (or Document No.), InvoiceNumber, CustomerExternalId, CustomerName, InvoiceDate, DueDate, Amount, RemainingAmount  

**AP columns:** same with VendorExternalId, VendorName  

Excel preview shows a mini sheet grid with tinted mapped columns and editable source→cashflow dropdowns. Import uses the same sheet, header row, and mapping.  

### Business Central

1. Enter Tenant ID, Environment, Company ID (GUID), Client ID  
2. Client secret via form or env `BusinessCentral__ClientSecret`  
3. Save → Test connection → Import from Business Central  

Requires an Entra app with Business Central API application permissions and admin consent.

### Demo import

**Demo Import** page still runs the seeded mock BC dataset for demos.

## Happy path

1. Load data (Data Sources Excel/BC, or Demo Import)  
2. Accept items on AR / AP  
3. Run 13-week forecast; adjust cells if needed  
4. Dashboard KPIs/charts from the same weekly invoice totals  

## Ports / DB

- Frontend `43127` · API `5289` · Postgres `5433`  
- Connection: `Host=localhost;Port=5433;Database=dynamic_forecast_hub;Username=dfh;Password=dfh_dev_password`
