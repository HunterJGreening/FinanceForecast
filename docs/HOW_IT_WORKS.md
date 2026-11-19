# How Dynamic Forecast Hub works

Aligned to **`13-week-cashflow-forecast_v2.2_AP_FX.xlsx`**. Single Expected forecast model (no scenarios).

## Weekly loop

1. **Setup** — Week 1 Monday, opening cash, buffer, AR lag 7 / AP lag 45, FX rates.
2. **Data ribbon** — Refresh BC / Import AR·AP / Run forecast (always visible under the nav).
3. **Data Sources / Edit Columns** — Import AR/AP; maintain column maps when auto-detect fails.
4. **Manual Adjustments** — Typed planned cash + one-off log (feeds Adjusted Forecast A).
5. **Run forecast** — Also auto-runs after imports and after AR/AP overrides.
6. **Cashflow** — **Adjusted Forecast A** (AR/AP + manual adj) and **Rolling Forecast B** (Actuals if closed else A).
7. **Bank → Actuals → Variance / Snapshots**.
8. **AR / AP Review** — Full grids; Pivot buttons on each page; country colour chips.

## Opening cash

W1 opening = Setup. Later weeks = prior closing (workbook rollforward). Rising opening week-to-week means positive net, not a duplicated Setup balance.

## Layers

| UI label | Meaning |
| --- | --- |
| Adjusted Forecast A | AR/AP + planned cash + active adjustment log |
| Rolling Forecast B | Bank Actuals for closed weeks, else A |
