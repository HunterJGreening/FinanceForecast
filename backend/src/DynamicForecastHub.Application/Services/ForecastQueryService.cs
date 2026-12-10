using DynamicForecastHub.Application.Abstractions;
using DynamicForecastHub.Domain.Entities;
using DynamicForecastHub.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DynamicForecastHub.Application.Services;

public sealed class ForecastQueryService(
    IAppDbContext db,
    IAuditService audit,
    ISetupService setupService,
    IManualAdjustmentService manualAdjustments,
    IActualsService actualsService,
    IOverrideService overrides,
    IServiceProvider services) : IForecastQueryService
{
    public async Task<ForecastLatestDto?> GetLatestAsync(ForecastScenario? scenario, CancellationToken cancellationToken = default)
    {
        await EnsureWindowAsync(cancellationToken);
        var run = await LatestRunAsync(cancellationToken);
        if (run is null) return null;

        var lines = await LoadLinesAsync(run.Id, scenario, cancellationToken);
        var sheetScenario = scenario ?? ForecastScenario.Expected;
        var sheet = BuildSheet(run, sheetScenario, lines.Where(l => l.Scenario == sheetScenario).ToList());

        return new ForecastLatestDto(
            run.Id, run.CreatedAt, run.AsOfDate, run.OpeningCash, scenario,
            lines, sheet);
    }

    public async Task<ForecastSheetDto?> GetLatestSheetAsync(ForecastScenario scenario, CancellationToken cancellationToken = default)
    {
        await EnsureWindowAsync(cancellationToken);
        var run = await LatestRunAsync(cancellationToken);
        if (run is null) return null;
        var lines = await LoadLinesAsync(run.Id, scenario, cancellationToken);
        return BuildSheet(run, scenario, lines);
    }

    public async Task<CashflowSheetDto?> GetLatestCashflowAsync(
        ForecastScenario scenario,
        string? layer = null,
        CancellationToken cancellationToken = default)
    {
        await EnsureWindowAsync(cancellationToken);
        var run = await LatestRunAsync(cancellationToken);
        if (run is null) return null;
        var lines = await LoadLinesAsync(run.Id, scenario, cancellationToken);
        var resolved = string.IsNullOrWhiteSpace(layer) ? "rolling" : layer.Trim().ToLowerInvariant();
        return await BuildCashflowAsync(run, scenario, lines, resolved, cancellationToken);
    }

    public async Task<ForecastAdjustment> CreateAdjustmentAsync(
        CreateAdjustmentRequest request, string actor, CancellationToken cancellationToken = default)
    {
        var line = await db.ForecastLines.FirstOrDefaultAsync(l => l.Id == request.ForecastLineId, cancellationToken)
            ?? throw new InvalidOperationException("Forecast line not found.");

        var previousWeek = line.WeekNumber;
        if (request.NewWeek is int week && week is >= 1 and <= 13 && week != line.WeekNumber)
        {
            var setup = await setupService.GetEntityAsync(cancellationToken);
            line.WeekNumber = week;
            line.HorizonDays = week * 7;
            line.PeriodEnd = setup.WeekCommencing(week).AddDays(6);
            line.Explanation = $"{line.Explanation} · moved W{previousWeek}→W{week}";

            // Persist week moves as AR/AP overrides so Run forecast does not snap invoices back.
            await PersistWeekMoveAsOverrideAsync(line, week, setup, actor, request.Reason, cancellationToken);
        }

        var adjustment = new ForecastAdjustment
        {
            ForecastLineId = line.Id,
            ForecastRunId = line.ForecastRunId,
            OriginalAmount = line.Amount,
            NewAmount = request.NewAmount,
            Reason = request.NewWeek is int w && w != previousWeek
                ? $"{request.Reason} (week {previousWeek}→{w})"
                : request.Reason,
            AdjustedBy = actor,
            Scenario = line.Scenario,
            SourceType = nameof(LineageEntityType.ForecastLine),
            SourceId = line.Id
        };

        db.ForecastAdjustments.Add(adjustment);
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(actor, "Forecast.Adjust", nameof(ForecastAdjustment), adjustment.Id,
            new { adjustment.OriginalAmount, adjustment.NewAmount, adjustment.Reason, PreviousWeek = previousWeek, request.NewWeek },
            cancellationToken);
        return adjustment;
    }

    private async Task PersistWeekMoveAsOverrideAsync(
        ForecastLine line,
        int week,
        ForecastSetup setup,
        string actor,
        string reason,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(line.InvoiceNumber)) return;
        if (line.InvoiceNumber.StartsWith(CashflowLineItemCatalog.InvoicePrefix, StringComparison.OrdinalIgnoreCase))
            return; // recurring / typed planned lines
        if (line.Flow is not (ForecastFlow.Inflow or ForecastFlow.Outflow)) return;

        var cashDate = setup.WeekCommencing(week);
        var note = string.IsNullOrWhiteSpace(reason) ? $"Cashflow move → W{week}" : reason.Trim();

        var source = line.SourceType ?? "";
        var isAr = source.StartsWith(nameof(LineageEntityType.ArOpenItem), StringComparison.OrdinalIgnoreCase)
                   || line.Flow == ForecastFlow.Inflow;
        var isAp = source.StartsWith(nameof(LineageEntityType.ApOpenItem), StringComparison.OrdinalIgnoreCase)
                   || line.Flow == ForecastFlow.Outflow;

        if (isAr && line.Flow == ForecastFlow.Inflow)
        {
            await overrides.UpsertArAsync(
                new UpsertArOverrideRequest(
                    line.InvoiceNumber,
                    ExpectedReceiptDate: cashDate,
                    IncludeStatus: "Include",
                    Note: note),
                actor,
                cancellationToken);
        }
        else if (isAp && line.Flow == ForecastFlow.Outflow)
        {
            await overrides.UpsertApAsync(
                new UpsertApOverrideRequest(
                    line.InvoiceNumber,
                    PayDate: cashDate,
                    PayStatus: "Pay",
                    Note: note),
                actor,
                cancellationToken);
        }
    }

    public async Task<IReadOnlyList<ForecastAdjustment>> ListAdjustmentsAsync(CancellationToken cancellationToken = default) =>
        await db.ForecastAdjustments
            .AsNoTracking()
            .OrderByDescending(a => a.AdjustedAt)
            .Take(200)
            .ToListAsync(cancellationToken);

    private async Task<ForecastRun?> LatestRunAsync(CancellationToken cancellationToken) =>
        await db.ForecastRuns.AsNoTracking().OrderByDescending(r => r.CreatedAt).FirstOrDefaultAsync(cancellationToken);

    private async Task<List<ForecastLineDto>> LoadLinesAsync(
        Guid runId, ForecastScenario? scenario, CancellationToken cancellationToken)
    {
        var lines = await db.ForecastLines
            .AsNoTracking()
            .Where(l => l.ForecastRunId == runId)
            .Where(l => scenario == null || l.Scenario == scenario)
            .OrderBy(l => l.WeekNumber)
            .ThenBy(l => l.Flow)
            .ThenBy(l => l.PartyName)
            .ToListAsync(cancellationToken);

        var adjustments = await db.ForecastAdjustments
            .AsNoTracking()
            .Where(a => a.ForecastRunId == runId)
            .OrderByDescending(a => a.AdjustedAt)
            .ToListAsync(cancellationToken);

        var latestByLine = adjustments
            .GroupBy(a => a.ForecastLineId)
            .ToDictionary(g => g.Key, g => g.First());

        return lines.Select(l =>
        {
            latestByLine.TryGetValue(l.Id, out var adj);
            var effective = adj?.NewAmount ?? l.Amount;
            return new ForecastLineDto(
                l.Id, l.PeriodEnd, l.HorizonDays, l.WeekNumber, l.Category, l.Scenario, l.Flow,
                l.Amount, effective, adj is not null, l.PartyName, l.InvoiceNumber,
                l.Label, l.Explanation, l.SourceType, l.SourceId, false);
        }).ToList();
    }

    private ForecastSheetDto BuildSheet(ForecastRun run, ForecastScenario scenario, List<ForecastLineDto> lines)
    {
        var weeks = Enumerable.Range(1, 13)
            .Select(w => new ForecastWeekColumnDto(w, run.AsOfDate.AddDays((w - 1) * 7 + 6)))
            .ToList();

        var itemLines = lines.Where(l => l.Flow is ForecastFlow.Inflow or ForecastFlow.Outflow).ToList();

        var rows = itemLines
            .GroupBy(l => new { l.Flow, l.PartyName, l.InvoiceNumber, l.SourceId })
            .Select(g =>
            {
                var historicalAmount = g.Sum(x => x.BaseAmount);
                var historicalLine = g.OrderByDescending(x => x.BaseAmount).FirstOrDefault();
                var cells = weeks.Select(w =>
                {
                    var weekLines = g.Where(x => x.WeekNumber == w.Week).ToList();
                    var cellLine = weekLines.FirstOrDefault(x => x.HasAdjustment) ?? weekLines.FirstOrDefault();
                    return new ForecastSheetCellDto(
                        w.Week,
                        weekLines.Sum(x => x.BaseAmount),
                        weekLines.Sum(x => x.EffectiveAmount),
                        cellLine?.Id ?? historicalLine?.Id ?? Guid.Empty,
                        weekLines.Any(x => x.HasAdjustment),
                        false);
                }).ToList();

                var rowKey = g.Key.SourceId is { } sid
                    ? $"{g.Key.Flow}:{g.Key.InvoiceNumber}:{sid}"
                    : $"{g.Key.Flow}:{g.Key.PartyName}:{g.Key.InvoiceNumber}";

                return new ForecastSheetRowDto(
                    rowKey, g.Key.Flow, g.Key.PartyName, g.Key.InvoiceNumber,
                    g.Select(x => x.SourceType).FirstOrDefault(),
                    g.Key.SourceId, cells, cells.Sum(c => c.EffectiveAmount),
                    historicalAmount, historicalLine?.Id);
            })
            .OrderBy(r => r.Flow)
            .ThenByDescending(r => r.HistoricalAmount)
            .ToList();

        var weeklyTotals = new List<ForecastWeeklyTotalDto>();
        decimal closing = run.OpeningCash;
        foreach (var w in weeks)
        {
            var inflows = itemLines.Where(l => l.WeekNumber == w.Week && l.Flow == ForecastFlow.Inflow).Sum(l => l.EffectiveAmount);
            var outflows = itemLines.Where(l => l.WeekNumber == w.Week && l.Flow == ForecastFlow.Outflow).Sum(l => l.EffectiveAmount);
            closing += inflows - outflows;
            weeklyTotals.Add(new ForecastWeeklyTotalDto(w.Week, w.PeriodEnd, inflows, outflows, inflows - outflows, closing));
        }

        var contributors = itemLines
            .Where(l => l.EffectiveAmount != 0)
            .OrderByDescending(l => Math.Abs(l.EffectiveAmount))
            .Take(80)
            .Select(l => new ForecastContributorDto(l.WeekNumber, l.Flow, l.PartyName, l.InvoiceNumber, l.EffectiveAmount, l.Id))
            .ToList();

        return new ForecastSheetDto(run.Id, run.AsOfDate, run.OpeningCash, scenario, weeks, rows, weeklyTotals, contributors);
    }

    private async Task<CashflowSheetDto> BuildCashflowAsync(
        ForecastRun run,
        ForecastScenario scenario,
        List<ForecastLineDto> lines,
        string layer,
        CancellationToken cancellationToken)
    {
        var setup = await setupService.GetEntityAsync(cancellationToken);
        var categories = await setupService.GetCategorySetAsync(cancellationToken);
        var labels = SetupService.ParseLabels(setup.LineItemLabelsJson);
        var weeks = Enumerable.Range(1, 13)
            .Select(w => new ForecastWeekColumnDto(w, setup.WeekCommencing(w)))
            .ToList();
        var weekClosed = Enumerable.Range(1, 13).Select(w => w <= setup.LastClosedWeek).ToList();

        var itemLines = lines.Where(l => l.Flow is ForecastFlow.Inflow or ForecastFlow.Outflow).ToList();

        static decimal[] Zeros() => new decimal[13];

        static bool IsRecurringLine(ForecastLineDto l) =>
            (l.SourceType?.Equals("Recurring", StringComparison.OrdinalIgnoreCase) ?? false)
            || l.InvoiceNumber.StartsWith(CashflowLineItemCatalog.InvoicePrefix, StringComparison.OrdinalIgnoreCase);

        decimal[] SumCategory(Func<ForecastLineDto, bool> match)
        {
            var amounts = Zeros();
            foreach (var line in itemLines.Where(match))
            {
                if (line.WeekNumber is < 1 or > 13) continue;
                amounts[line.WeekNumber - 1] += line.EffectiveAmount;
            }
            return amounts;
        }

        // A = AR/AP invoice lines only; Recurring = typed Block-B helper (not Excel Base A).
        decimal[] ArAp(string key) =>
            SumCategory(l => LineItemKey(l) == key && !IsRecurringLine(l));
        decimal[] Rec(string key) =>
            SumCategory(l => LineItemKey(l) == key && IsRecurringLine(l));

        decimal[] Add(decimal[] a, decimal[] b)
        {
            var r = Zeros();
            for (var i = 0; i < 13; i++) r[i] = a[i] + b[i];
            return r;
        }

        decimal[] Add3(decimal[] a, decimal[] b, decimal[] c) => Add(Add(a, b), c);

        // A = AR/AP · Recurring (Block B helper) · adjustments log · C/D = A + Recurring + adjustments
        decimal[] Pick(decimal[] arAp, decimal[] recurring, decimal[] adj) => layer switch
        {
            "base" => arAp,
            "recurring" => recurring,
            "adjustments" => adj,
            _ => Add3(arAp, recurring, adj)
        };

        // Keep Base (A) and Manual (B) separate so Combined (C) and Rolling (D) can show Excel formulas.
        var baseByKey = new Dictionary<string, decimal[]>(StringComparer.OrdinalIgnoreCase);
        var manualByKey = new Dictionary<string, decimal[]>(StringComparer.OrdinalIgnoreCase);
        var combinedByKey = new Dictionary<string, decimal[]>(StringComparer.OrdinalIgnoreCase);
        var actualsByKey = new Dictionary<string, decimal[]>(StringComparer.OrdinalIgnoreCase);
        var byKey = new Dictionary<string, decimal[]>(StringComparer.OrdinalIgnoreCase);

        foreach (var key in categories.ForecastKeys)
        {
            var arAp = ArAp(key);
            var rec = Rec(key);
            var adj = await manualAdjustments.SumActiveByLineAsync(key, cancellationToken);
            var manual = Add(rec, adj);
            var combined = Add(arAp, manual);
            baseByKey[key] = arAp;
            manualByKey[key] = manual;
            combinedByKey[key] = combined;
            byKey[key] = Pick(arAp, rec, adj);
        }

        // For rolling: overlay actuals on closed weeks (Excel D).
        if (layer is "rolling")
        {
            try
            {
                var actuals = await actualsService.GetAsync(cancellationToken);
                foreach (var key in categories.ForecastKeys)
                {
                    var row = actuals.Rows.FirstOrDefault(r => r.CategoryKey == key);
                    var actualWeek = Zeros();
                    if (row is not null)
                    {
                        for (var i = 0; i < 13; i++)
                            actualWeek[i] = row.WeekAmounts[i] ?? 0m;
                    }
                    actualsByKey[key] = actualWeek;

                    if (!byKey.TryGetValue(key, out var target)) continue;
                    for (var i = 0; i < 13; i++)
                    {
                        if (!actuals.WeekClosed[i] || row?.WeekAmounts[i] is not decimal v) continue;
                        target[i] = v;
                    }
                }
            }
            catch
            {
                // actuals optional if bank empty
            }
        }

        var totalReceipts = Zeros();
        var totalPayments = Zeros();
        var net = Zeros();
        var opening = Zeros();
        var closing = Zeros();
        decimal running = setup.OpeningCash;

        for (var i = 0; i < 13; i++)
        {
            opening[i] = running;
            totalReceipts[i] = categories.ReceiptKeys.Sum(k => byKey[k][i]);
            totalPayments[i] = categories.PaymentKeys.Sum(k => byKey[k][i]);
            net[i] = totalReceipts[i] - totalPayments[i];
            running += net[i];
            closing[i] = running;
        }

        string L(string key) => categories.Label(key, labels);

        static CashflowCellFormulaDto Cell(string formula, params CashflowFormulaInputDto[] inputs) =>
            new(formula, inputs);

        static CashflowCellFormulaDto[] EmptyFormulas() =>
            Enumerable.Range(0, 13).Select(_ => Cell("")).ToArray();

        CashflowCellFormulaDto[] CategoryFormulas(string key)
        {
            var cells = new CashflowCellFormulaDto[13];
            for (var i = 0; i < 13; i++)
            {
                var baseAmt = baseByKey.TryGetValue(key, out var b) ? b[i] : 0m;
                var manualAmt = manualByKey.TryGetValue(key, out var m) ? m[i] : 0m;
                var combinedAmt = combinedByKey.TryGetValue(key, out var c) ? c[i] : 0m;
                var actualAmt = actualsByKey.TryGetValue(key, out var a) ? a[i] : 0m;
                var closed = weekClosed[i];

                cells[i] = layer switch
                {
                    "base" => Cell(
                        "=Base (AR/AP)",
                        new CashflowFormulaInputDto("Base (AR/AP)", baseAmt, "base")),
                    "recurring" or "adjustments" => Cell(
                        "=Manual (B)",
                        new CashflowFormulaInputDto("Manual (B)", manualAmt, "manual")),
                    "rolling" when closed => Cell(
                        "=IF(Actual, Actuals, Combined)",
                        new CashflowFormulaInputDto("Actuals (bank)", actualAmt, "actuals"),
                        new CashflowFormulaInputDto("Combined (C)", combinedAmt, "combined")),
                    "rolling" => Cell(
                        "=IF(Actual, Actuals, Combined)",
                        new CashflowFormulaInputDto("Combined (C)", combinedAmt, "combined"),
                        new CashflowFormulaInputDto("Actuals (bank)", actualAmt, "actuals")),
                    _ => Cell(
                        "=Base + Manual",
                        new CashflowFormulaInputDto("Base (AR/AP)", baseAmt, "base"),
                        new CashflowFormulaInputDto("Manual (B)", manualAmt, "manual")),
                };
            }
            return cells;
        }

        CashflowCellFormulaDto[] SumFormulas(IReadOnlyList<string> keys, string totalLabel)
        {
            var names = keys.Select(L).ToList();
            var formula = names.Count == 0
                ? $"={totalLabel}"
                : $"=SUM({string.Join(", ", names)})";
            var cells = new CashflowCellFormulaDto[13];
            for (var i = 0; i < 13; i++)
            {
                var inputs = keys
                    .Select(k => new CashflowFormulaInputDto(L(k), byKey[k][i], "row"))
                    .ToArray();
                cells[i] = Cell(formula, inputs);
            }
            return cells;
        }

        CashflowCellFormulaDto[] NetFormulas()
        {
            var cells = new CashflowCellFormulaDto[13];
            for (var i = 0; i < 13; i++)
            {
                cells[i] = Cell(
                    "=Total receipts − Total payments",
                    new CashflowFormulaInputDto("Total receipts", totalReceipts[i], "row"),
                    new CashflowFormulaInputDto("Total payments", totalPayments[i], "row"));
            }
            return cells;
        }

        CashflowCellFormulaDto[] OpeningFormulas()
        {
            var cells = new CashflowCellFormulaDto[13];
            for (var i = 0; i < 13; i++)
            {
                if (i == 0)
                {
                    cells[i] = Cell(
                        "=Setup opening",
                        new CashflowFormulaInputDto("Setup opening cash", setup.OpeningCash, "setup"));
                }
                else
                {
                    cells[i] = Cell(
                        "=Prior closing",
                        new CashflowFormulaInputDto($"Closing W{i}", closing[i - 1], "row"));
                }
            }
            return cells;
        }

        CashflowCellFormulaDto[] ClosingFormulas()
        {
            var cells = new CashflowCellFormulaDto[13];
            for (var i = 0; i < 13; i++)
            {
                cells[i] = Cell(
                    "=Opening + Net",
                    new CashflowFormulaInputDto($"Opening W{i + 1}", opening[i], "row"),
                    new CashflowFormulaInputDto($"Net W{i + 1}", net[i], "row"));
            }
            return cells;
        }

        CashflowRowDto Row(
            string key,
            string label,
            CashflowRowKind kind,
            decimal[] amounts,
            CashflowCellFormulaDto[]? formulas = null,
            bool placeholder = false,
            bool editable = false) =>
            new(
                key,
                label,
                kind,
                placeholder || amounts.All(a => a == 0) && editable,
                editable,
                amounts,
                amounts.Sum(),
                formulas);

        var rows = new List<CashflowRowDto>();

        if (layer == "rolling")
        {
            rows.Add(new CashflowRowDto("basis", "Basis", CashflowRowKind.Basis, false, false,
                weekClosed.Select(c => c ? 1m : 0m).ToArray(), weekClosed.Count(c => c), EmptyFormulas()));
        }

        // Combined (Excel C = A+B): invoice drag + typed/manual edit. Rolling (Excel D) is view-only.
        var flowEditable = layer is "base" or "recurring" or "adjusted";

        rows.Add(Row("opening", "Opening cash", CashflowRowKind.Opening, opening, OpeningFormulas()));
        foreach (var key in categories.ReceiptKeys)
        {
            rows.Add(Row(key, L(key), CashflowRowKind.Inflow, byKey[key], CategoryFormulas(key),
                editable: flowEditable));
        }
        rows.Add(Row(
            "total_receipts",
            "Total receipts",
            CashflowRowKind.InflowTotal,
            totalReceipts,
            SumFormulas(categories.ReceiptKeys, "Total receipts")));
        foreach (var key in categories.PaymentKeys)
        {
            rows.Add(Row(key, L(key), CashflowRowKind.Outflow, byKey[key], CategoryFormulas(key),
                editable: flowEditable));
        }
        rows.Add(Row(
            "total_payments",
            "Total payments",
            CashflowRowKind.OutflowTotal,
            totalPayments,
            SumFormulas(categories.PaymentKeys, "Total payments")));
        rows.Add(Row("net", "Net cash flow", CashflowRowKind.Net, net, NetFormulas()));

        // Closing cash on Combined (C) and Rolling (D) (and base if shown).
        if (layer is "base" or "adjusted" or "rolling")
        {
            rows.Add(Row(
                "closing",
                layer == "rolling" ? "Closing cash (rolling)" : "Closing cash",
                CashflowRowKind.Closing,
                closing,
                ClosingFormulas()));
        }

        IEnumerable<ForecastLineDto> ContributorSource() => layer switch
        {
            "base" => itemLines.Where(l => !IsRecurringLine(l)),
            "recurring" => itemLines.Where(IsRecurringLine),
            "adjustments" => Enumerable.Empty<ForecastLineDto>(),
            _ => itemLines
        };

        // AR/AP invoice contributors must be complete — Cashflow drag/move needs every line in a cell.
        // Recurring lines are preview-only in the drill drawer (capped).
        var source = ContributorSource().Where(l => l.EffectiveAmount != 0).ToList();

        var arSourceIds = source
            .Where(l => l.SourceId is Guid && (l.SourceType?.StartsWith("ArOpenItem", StringComparison.OrdinalIgnoreCase) ?? false))
            .Select(l => l.SourceId!.Value)
            .Distinct()
            .ToList();
        var apSourceIds = source
            .Where(l => l.SourceId is Guid && (l.SourceType?.StartsWith("ApOpenItem", StringComparison.OrdinalIgnoreCase) ?? false))
            .Select(l => l.SourceId!.Value)
            .Distinct()
            .ToList();

        var arById = arSourceIds.Count == 0
            ? new Dictionary<Guid, ArOpenItem>()
            : await db.ArOpenItems.AsNoTracking()
                .Where(i => arSourceIds.Contains(i.Id))
                .ToDictionaryAsync(i => i.Id, cancellationToken);
        var apById = apSourceIds.Count == 0
            ? new Dictionary<Guid, ApOpenItem>()
            : await db.ApOpenItems.AsNoTracking()
                .Where(i => apSourceIds.Contains(i.Id))
                .ToDictionaryAsync(i => i.Id, cancellationToken);

        // Fallback by invoice # when SourceId is missing (older runs).
        var invoiceKeys = source.Select(l => l.InvoiceNumber).Where(n => !string.IsNullOrWhiteSpace(n)).Distinct().ToList();
        var arByInvoice = invoiceKeys.Count == 0
            ? new Dictionary<string, ArOpenItem>(StringComparer.OrdinalIgnoreCase)
            : (await db.ArOpenItems.AsNoTracking()
                .Where(i => invoiceKeys.Contains(i.InvoiceNumber))
                .ToListAsync(cancellationToken))
              .GroupBy(i => i.InvoiceNumber, StringComparer.OrdinalIgnoreCase)
              .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        var apByInvoice = invoiceKeys.Count == 0
            ? new Dictionary<string, ApOpenItem>(StringComparer.OrdinalIgnoreCase)
            : (await db.ApOpenItems.AsNoTracking()
                .Where(i => invoiceKeys.Contains(i.InvoiceNumber))
                .ToListAsync(cancellationToken))
              .GroupBy(i => i.InvoiceNumber, StringComparer.OrdinalIgnoreCase)
              .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        CashflowContributorDto? ToContributor(ForecastLineDto l)
        {
            var key = LineItemKey(l);
            if (key is null) return null;

            DateOnly? invoiceDate = null;
            DateOnly? dueDate = null;
            string? reviewSide = null;
            string? partyExternalId = null;
            string? currency = null;
            decimal? fxRateToAud = null;
            int? daysUntilDue = null;
            int? daysOutstanding = null;
            var party = l.PartyName;

            var isAr = l.SourceType?.StartsWith("ArOpenItem", StringComparison.OrdinalIgnoreCase) == true
                       || l.Flow == ForecastFlow.Inflow;
            var isAp = l.SourceType?.StartsWith("ApOpenItem", StringComparison.OrdinalIgnoreCase) == true
                       || (l.Flow == ForecastFlow.Outflow && !IsRecurringLine(l));

            if (isAr && !IsRecurringLine(l))
            {
                reviewSide = "ar";
                ArOpenItem? ar = null;
                if (l.SourceId is Guid sid) arById.TryGetValue(sid, out ar);
                if (ar is null) arByInvoice.TryGetValue(l.InvoiceNumber, out ar);
                if (ar is not null)
                {
                    invoiceDate = ar.InvoiceDate;
                    dueDate = ar.DueDate;
                    partyExternalId = ar.CustomerExternalId;
                    currency = ar.Currency ?? "AUD";
                    fxRateToAud = ar.FxRateToAud ?? 1m;
                    daysUntilDue = ar.DaysUntilDue;
                    daysOutstanding = ar.DaysOutstanding;
                    if (!string.IsNullOrWhiteSpace(ar.CustomerName))
                        party = ar.CustomerName;
                }
            }
            else if (isAp && !IsRecurringLine(l))
            {
                reviewSide = "ap";
                ApOpenItem? ap = null;
                if (l.SourceId is Guid sid) apById.TryGetValue(sid, out ap);
                if (ap is null) apByInvoice.TryGetValue(l.InvoiceNumber, out ap);
                if (ap is not null)
                {
                    invoiceDate = ap.InvoiceDate;
                    dueDate = ap.DueDate;
                    partyExternalId = ap.VendorExternalId;
                    currency = ap.Currency ?? "AUD";
                    fxRateToAud = ap.FxRateToAud ?? 1m;
                    daysUntilDue = ap.DaysUntilDue;
                    daysOutstanding = ap.DaysOutstanding;
                    if (!string.IsNullOrWhiteSpace(ap.VendorName))
                        party = ap.VendorName;
                }
            }

            return new CashflowContributorDto(
                key, l.WeekNumber, l.Flow, party, l.InvoiceNumber,
                l.EffectiveAmount, l.Id, l.HasAdjustment,
                invoiceDate, dueDate, reviewSide,
                partyExternalId, currency, fxRateToAud, daysUntilDue, daysOutstanding);
        }

        var arApContributors = source
            .Where(l => !IsRecurringLine(l))
            .Select(ToContributor)
            .Where(c => c is not null)
            .Cast<CashflowContributorDto>();
        var recurringPreview = source
            .Where(IsRecurringLine)
            .Select(ToContributor)
            .Where(c => c is not null)
            .Cast<CashflowContributorDto>()
            .OrderByDescending(c => Math.Abs(c.Amount))
            .Take(50);
        // Named typed rows (Manual Adjustments log) show as party children on Adjusted / Rolling.
        var manualNamed = new List<CashflowContributorDto>();
        if (layer is "adjusted" or "rolling" or "adjustments")
        {
            foreach (var row in await manualAdjustments.ListNamedLinesAsync(cancellationToken))
            {
                var item = categories.Find(row.LineItemKey);
                var flow = item?.Flow ?? ForecastFlow.Outflow;
                for (var i = 0; i < 13; i++)
                {
                    var amt = row.WeekAmounts[i];
                    if (amt == 0) continue;
                    manualNamed.Add(new CashflowContributorDto(
                        row.LineItemKey,
                        i + 1,
                        flow,
                        row.Name,
                        "MANUAL",
                        amt,
                        Guid.Empty,
                        false));
                }
            }
        }

        var contributors = arApContributors
            .Concat(recurringPreview)
            .Concat(manualNamed)
            .OrderByDescending(c => Math.Abs(c.Amount))
            .ToList();

        return new CashflowSheetDto(
            run.Id,
            run.AsOfDate,
            setup.Week1Commencing,
            setup.OpeningCash,
            setup.MinimumCashBuffer,
            scenario,
            layer,
            "excel_v22_combined_C_equals_A_plus_B_rolling_D_actuals_if_closed",
            weeks,
            weekClosed,
            rows,
            contributors);
    }

    internal static string? LineItemKey(ForecastLineDto line)
    {
        var fromInvoice = CashflowLineItemCatalog.KeyFromInvoice(line.InvoiceNumber);
        if (fromInvoice is not null) return fromInvoice;

        // Encoded on SourceType as "ApOpenItem|vendor_payments"
        if (line.SourceType is { } st && st.Contains('|'))
        {
            var key = CashflowLineItemCatalog.MigrateLegacyKey(st.Split('|')[^1]);
            if (!string.IsNullOrWhiteSpace(key)
                && key is not ("opening" or "closing" or "net" or "total_receipts" or "total_payments" or "basis"))
                return key;
        }

        if (line.Flow == ForecastFlow.Inflow) return "customer_receipts";
        if (line.Flow == ForecastFlow.Outflow) return CashflowLineItemCatalog.ApDefaultKey;
        return null;
    }

    private async Task EnsureWindowAsync(CancellationToken cancellationToken)
    {
        var roll = services.GetRequiredService<IWeekWindowRollService>();
        await roll.EnsureWindowCurrentAsync("system.roll", rebuildForecast: true, cancellationToken);
    }
}
