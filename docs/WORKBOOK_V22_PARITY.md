# Workbook v2.2_AP_FX ↔ Application parity

**Workbook:** `13-week-cashflow-forecast_v2.2_AP_FX.xlsx`  
**Stance:** This document is the living map from Phase 0 reverse-engineering to the implemented hub. Raw sheet dumps: `.cursor/workbook_analysis/`.

---

## 1. Architecture summary

| Workbook sheet | App surface | Notes |
| --- | --- | --- |
| Setup | `/setup`, `ForecastSetup`, `SetupHealthDto` | Labels, lags, buffer, checklist KPIs, FX rates UI |
| Forecast A/B/C/D | `/forecasts` layers `base` / `recurring` / `adjustments` / `adjusted` / `rolling` | Recurring UI = Block B helper (no Excel Recurring sheet) |
| AR | `/ar`, overrides, forecast engine | Lag default 7 |
| AP (+ FX) | `/ap`, `FxService`, supplier currency rules | Lag default 45; Outstanding AUD |
| AR Pivot / AP Pivot | `/pivot` + `/api/pivot/ar\|ap` | Party × week; AP uses AUD |
| Bank Extract | `/bank` extract import | CR/DR × FX → AUD |
| Bank | `/bank`, rules, flags, recon | Keyword categorisation |
| Rules | `/rules` | Keywords + supplier currencies |
| Actuals | `/actuals` | Closed-week SUMIFS by line |
| Snapshots | `/snapshots` | Lock week columns |
| Variance | `/variance` | Signs + % of forecast |
| Detail1/2 | — | Excel pivot drill caches; not ported |

---

## 2. Line-item catalogue

| Setup label | Key | Flow |
| --- | --- | --- |
| Customer receipts | `customer_receipts` | In |
| Other receipts | `other_receipts` | In |
| Vendor Payments | `vendor_payments` | Out (AP default) |
| Sundry Payments | `sundry_payments` | Out |
| AMEX/ANZ VISA | `amex_visa` | Out |
| Payroll | `payroll` | Out |
| PAYG | `payg` | Out |
| Super | `super` | Out |
| Rent | `rent` | Out |
| GST/BAS | `gst_bas` | Out |
| Payroll Tax | `payroll_tax` | Out |
| Interest | `interest` | Out |
| Loan | `loan` | Out |
| Other Payments | `other_payments` | Out |
| Ignore | `ignore` | Bank only |

Legacy remap (`CashflowLineItemCatalog.MigrateLegacyKey`): `suppliers`→`vendor_payments`, `tax_bas`→`gst_bas`, collapsed payroll/tax keys split where possible.

---

## 3. Calculation map (workbook → code)

### Calendar / cash week

| Workbook | Code |
| --- | --- |
| Week commencing chain from Setup!B5 | `ForecastSetup.WeekCommencing(n)` |
| Monday check | `Week1IsMonday` / health `Week1MondayCheck` |
| AR/AP cash week `INT((date-W1)/7)+1`; ≥W1+91 → Beyond | `WeekForCashDate` |
| Overdue clamp to W1 | Engine / override summaries |
| Bank weeks not clamped (flagged) | `BankService.CategoriseAsync` flags Before/After |

### AR

| Workbook | Code |
| --- | --- |
| Override receipt date / Include | `ArOverride` |
| Cash date = override else Due + ArLagDays (7) | `ForecastEngine` + `OpenItemReviewService` |
| Weekly SUMIFS → Customer receipts A | Engine group by week + key |

### AP + FX

| Workbook | Code |
| --- | --- |
| Supplier currency XLOOKUP Rules!E:F | `SupplierCurrencyRule` / `FxService.GetSupplierCurrencyAsync` |
| FX XLOOKUP Bank!R:S | `FxRate` / `GetRateToAudAsync` |
| Outstanding AUD = Amt × rate | `ApOpenItem.OutstandingAud` via `RefreshApFxAsync` |
| Pay/Hold/line overrides; blank line → Vendor Payments | `ApOverride`; default `vendor_payments` |
| Cash date = override else Due + ApLagDays (45) | Engine |
| Weekly SUMIFS by line → Forecast A payments | Engine + `ForecastQueryService` |

### Bank Extract → Bank → Actuals

| Workbook | Code |
| --- | --- |
| CR+/DR− × FX → Amount AUD | `ImportExtractAsync` |
| Rule match → Final category | `CategoriseAsync` |
| Flags Defaulted / Outside / Dupes / No AUD | Flags string + recon DTO |
| Actuals SUMIFS closed weeks | `ActualsService` |
| Recon S10 | `GetReconciliationAsync` |

### Forecast / Variance

| Workbook | Code |
| --- | --- |
| A = AR/AP only | Query layer `base` excludes `SourceType=Recurring` |
| B typed | Recurring amounts + adjustments log |
| C = A+B rollforward | `adjusted` |
| D = Actuals if closed else C | `rolling` |
| Variance % = netVar / ABS(forecast net) | `VarianceService` → `NetVariancePctOfForecast` |

---

## 4. Layer semantics (critical)

**Workbook:** A is formula-only from AR/AP; B is the yellow typed grid; there is **no** Recurring sheet.

**App:** Persists typed planned cash as `RecurringAmount` for UX continuity, but:

- Cashflow **base** strips Recurring lines.
- Cashflow **recurring** layer = Block B helper.
- **adjusted/rolling** = A + Recurring + Active manual adjustments.

Docs and UI labels say “Planned cash (Block B)” to avoid claiming Recurring is Excel Base A.

---

## 5. API surface added/extended for v2.2

| Endpoint | Role |
| --- | --- |
| `POST /api/bank/import-extract` | Multi-currency extract |
| `GET /api/bank/reconciliation` | Opening + net + statement diff + QA counts |
| `GET/POST /api/fx/rates` | Rate table |
| `GET/POST/DELETE /api/fx/supplier-currencies` | Rules!E:F |
| `POST /api/fx/refresh-ap` | Recompute Outstanding AUD |
| `GET /api/pivot/ar` | AR pivot |
| Variance DTO | `%` + forecast/actual net series |
| Setup health | Bank QA + recon + AR/AP reconcile |

Migration: `WorkbookV22ApFxParity` (FxRates, SupplierCurrencyRules, AP/Bank FX columns).

---

## 6. Remaining Excel-only / deferred

- Frankfurter live FX macro (`UpdateFXRates`) — rates are manual/seeded; optional fetch not required for parity of stored rates.
- Pivot Detail1/Detail2 drill tables.
- Open-week bank memo rows on Actuals (29–30) — partial via open-week nets.
- Golden-file automated tests against workbook cell values (recommended next).

---

## 7. Validation checklist (manual)

1. Setup AP lag shows **45**; Monday check OK.  
2. Cashflow grid shows **14** forecast lines (+ Ignore bank-only).  
3. Foreign AP bill → currency + Outstanding AUD on AP Review and in Base A.  
4. Bank Extract CR USD converts with rate table; recon widget updates.  
5. Layer A has no planned-cash amounts; planned cash appears on Recurring layer and in C/D.  
6. Variance shows Live/Locked basis and % row for closed weeks.  
7. AR and AP pivots both load.
