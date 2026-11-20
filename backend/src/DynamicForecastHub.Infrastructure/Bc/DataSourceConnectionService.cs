using DynamicForecastHub.Application.Abstractions;
using DynamicForecastHub.Domain.Entities;
using DynamicForecastHub.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DynamicForecastHub.Infrastructure.Bc;

public sealed class DataSourceConnectionService(
    AppDbContext db,
    IOpenItemImportWriter writer,
    IBusinessCentralSettingsStore bcSettings,
    IAuditService audit) : IDataSourceConnectionService
{
    private const string ActiveKey = "DataSource:Active";
    private const string CsvFileKey = "DataSource:CsvFileName";
    private const string CsvArFileKey = "DataSource:CsvArFileName";
    private const string CsvApFileKey = "DataSource:CsvApFileName";
    private const string CsvAtKey = "DataSource:CsvConnectedAt";
    private const string ExcelFileKey = "DataSource:ExcelFileName";

    public async Task<DataSourceStatusDto> GetStatusAsync(CancellationToken cancellationToken = default)
    {
        var map = await db.AppSettings.AsNoTracking()
            .Where(s => s.Key.StartsWith("DataSource:"))
            .ToDictionaryAsync(s => s.Key, s => s.Value, cancellationToken);

        var active = map.GetValueOrDefault(ActiveKey, "None");
        var legacyCsvFile = map.GetValueOrDefault(CsvFileKey);
        var csvArFile = map.GetValueOrDefault(CsvArFileKey);
        var csvApFile = map.GetValueOrDefault(CsvApFileKey);
        DateTimeOffset? csvAt = null;
        if (map.TryGetValue(CsvAtKey, out var atRaw) && DateTimeOffset.TryParse(atRaw, out var parsed))
            csvAt = parsed;

        var csvSales = await db.BcSalesInvoices.AsNoTracking()
            .CountAsync(x => x.ExternalId.StartsWith("CSV-"), cancellationToken);
        var csvPurchases = await db.BcPurchaseInvoices.AsNoTracking()
            .CountAsync(x => x.ExternalId.StartsWith("CSV-"), cancellationToken);
        var hasCsvData = csvSales + csvPurchases > 0;
        var csvConnected = string.Equals(active, "PaymentHistoryCsv", StringComparison.OrdinalIgnoreCase)
                           || (hasCsvData && (!string.IsNullOrWhiteSpace(legacyCsvFile)
                                             || !string.IsNullOrWhiteSpace(csvArFile)
                                             || !string.IsNullOrWhiteSpace(csvApFile)));

        // Legacy single-filename installs: infer side from counts and/or file name.
        if (string.IsNullOrWhiteSpace(csvArFile) && string.IsNullOrWhiteSpace(csvApFile)
            && !string.IsNullOrWhiteSpace(legacyCsvFile))
        {
            var lower = legacyCsvFile.ToLowerInvariant();
            var looksAp = lower.Contains("ap_") || lower.Contains("payable") || lower.Contains("vendor")
                          || lower.Contains("bill");
            var looksAr = lower.Contains("ar_") || lower.Contains("receivable") || lower.Contains("customer")
                          || lower.Contains("sales");
            if (csvSales > 0 && csvPurchases == 0) csvArFile = legacyCsvFile;
            else if (csvPurchases > 0 && csvSales == 0) csvApFile = legacyCsvFile;
            else if (looksAp && !looksAr) csvApFile = legacyCsvFile;
            else if (looksAr && !looksAp) csvArFile = legacyCsvFile;
            // Both sides present with an ambiguous legacy name: leave slots empty so push asks for both.
        }

        var displayName = FormatCsvDisplayName(csvArFile, csvApFile, legacyCsvFile);

        var bc = await bcSettings.GetAsync(cancellationToken);
        var bcConfigured = !string.IsNullOrWhiteSpace(bc.TenantId)
                           && !string.IsNullOrWhiteSpace(bc.ClientId)
                           && !string.IsNullOrWhiteSpace(bc.CompanyId);
        var bcConnected = string.Equals(active, "BusinessCentral", StringComparison.OrdinalIgnoreCase);

        var latest = await db.ImportBatches.AsNoTracking()
            .OrderByDescending(b => b.StartedAt)
            .FirstOrDefaultAsync(cancellationToken);

        var excelFile = map.GetValueOrDefault(ExcelFileKey);
        if (string.IsNullOrWhiteSpace(excelFile)
            && string.Equals(active, "ExcelUpload", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(legacyCsvFile))
            excelFile = legacyCsvFile;

        var bankCount = await db.BankTransactions.AsNoTracking().CountAsync(cancellationToken);

        return new DataSourceStatusDto(
            string.IsNullOrWhiteSpace(active) ? "None" : active,
            csvConnected,
            displayName,
            string.IsNullOrWhiteSpace(csvArFile) ? null : csvArFile,
            string.IsNullOrWhiteSpace(csvApFile) ? null : csvApFile,
            csvAt,
            csvSales,
            csvPurchases,
            bcConfigured,
            bcConnected,
            string.IsNullOrWhiteSpace(bc.TenantId) ? null : bc.TenantId,
            string.IsNullOrWhiteSpace(bc.CompanyId) ? null : bc.CompanyId,
            latest,
            string.IsNullOrWhiteSpace(excelFile) ? null : excelFile,
            bankCount);
    }

    public async Task MarkActiveAsync(
        string source,
        string? fileName = null,
        PaymentCsvSide? csvSide = null,
        bool clearOtherCsvSide = false,
        CancellationToken cancellationToken = default)
    {
        await Upsert(ActiveKey, source, cancellationToken);
        if (string.Equals(source, "ExcelUpload", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(fileName))
        {
            await Upsert(ExcelFileKey, fileName, cancellationToken);
        }

        if (string.Equals(source, "PaymentHistoryCsv", StringComparison.OrdinalIgnoreCase))
        {
            if (!string.IsNullOrWhiteSpace(fileName))
            {
                var side = csvSide ?? PaymentCsvSide.Both;
                var existing = await db.AppSettings.AsNoTracking()
                    .Where(s => s.Key == CsvArFileKey || s.Key == CsvApFileKey)
                    .ToDictionaryAsync(s => s.Key, s => s.Value, cancellationToken);
                var arName = existing.GetValueOrDefault(CsvArFileKey);
                var apName = existing.GetValueOrDefault(CsvApFileKey);

                if (side is PaymentCsvSide.Ar or PaymentCsvSide.Both)
                {
                    arName = fileName;
                    await Upsert(CsvArFileKey, fileName, cancellationToken);
                }

                if (side is PaymentCsvSide.Ap or PaymentCsvSide.Both)
                {
                    apName = fileName;
                    await Upsert(CsvApFileKey, fileName, cancellationToken);
                }

                if (clearOtherCsvSide && side == PaymentCsvSide.Ar)
                {
                    apName = null;
                    await ClearKey(CsvApFileKey, cancellationToken);
                }
                else if (clearOtherCsvSide && side == PaymentCsvSide.Ap)
                {
                    arName = null;
                    await ClearKey(CsvArFileKey, cancellationToken);
                }

                // Keep legacy single key as a compact display fallback.
                await Upsert(
                    CsvFileKey,
                    FormatCsvDisplayName(arName, apName, fileName) ?? fileName,
                    cancellationToken);
            }

            await Upsert(CsvAtKey, DateTimeOffset.UtcNow.ToString("O"), cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<DataSourceStatusDto> DisconnectCsvAsync(
        string actor, CancellationToken cancellationToken = default)
    {
        // Wipe AR/AP, parties, GL, hist averages, forecasts — nothing left on screen.
        await writer.ClearOperationalDatasetAsync(cancellationToken);
        await ClearImportBatchesAsync(cancellationToken);
        await ClearSourceMetaAsync(cancellationToken);

        await audit.WriteAsync(actor, "DataSource.Disconnect", "PaymentHistoryCsv", null,
            new { clearedAll = true }, cancellationToken);

        return await GetStatusAsync(cancellationToken);
    }

    public async Task<DataSourceStatusDto> DisconnectBusinessCentralAsync(
        string actor, CancellationToken cancellationToken = default)
    {
        var active = await db.AppSettings.AsNoTracking()
            .FirstOrDefaultAsync(s => s.Key == ActiveKey, cancellationToken);
        var wasActive = active is not null
            && string.Equals(active.Value, "BusinessCentral", StringComparison.OrdinalIgnoreCase);

        await bcSettings.ClearAsync(cancellationToken);

        if (wasActive)
        {
            await writer.ClearOperationalDatasetAsync(cancellationToken);
            await ClearImportBatchesAsync(cancellationToken);
        }

        await ClearActiveIfAsync("BusinessCentral", cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(actor, "DataSource.Disconnect", "BusinessCentral", null,
            new { cleared = true, clearedData = wasActive }, cancellationToken);

        return await GetStatusAsync(cancellationToken);
    }

    private static string? FormatCsvDisplayName(string? ar, string? ap, string? legacy)
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(ar)) parts.Add(ar!);
        if (!string.IsNullOrWhiteSpace(ap) && !string.Equals(ap, ar, StringComparison.OrdinalIgnoreCase))
            parts.Add(ap!);
        if (parts.Count > 0) return string.Join(" · ", parts);
        return string.IsNullOrWhiteSpace(legacy) ? null : legacy;
    }

    private async Task ClearImportBatchesAsync(CancellationToken cancellationToken)
    {
        db.ImportBatches.RemoveRange(db.ImportBatches);
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task ClearSourceMetaAsync(CancellationToken cancellationToken)
    {
        var meta = await db.AppSettings
            .Where(s => s.Key == ActiveKey
                        || s.Key == CsvFileKey
                        || s.Key == CsvArFileKey
                        || s.Key == CsvApFileKey
                        || s.Key == CsvAtKey)
            .ToListAsync(cancellationToken);
        foreach (var row in meta)
        {
            if (row.Key == ActiveKey) row.Value = "None";
            else db.AppSettings.Remove(row);
        }
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task ClearActiveIfAsync(string source, CancellationToken cancellationToken)
    {
        var active = await db.AppSettings.FirstOrDefaultAsync(s => s.Key == ActiveKey, cancellationToken);
        if (active is not null
            && string.Equals(active.Value, source, StringComparison.OrdinalIgnoreCase))
            active.Value = "None";
    }

    private async Task ClearKey(string key, CancellationToken ct)
    {
        var existing = await db.AppSettings.FirstOrDefaultAsync(s => s.Key == key, ct);
        if (existing is not null)
            db.AppSettings.Remove(existing);
    }

    private async Task Upsert(string key, string value, CancellationToken ct)
    {
        var existing = await db.AppSettings.FirstOrDefaultAsync(s => s.Key == key, ct);
        if (existing is null)
            db.AppSettings.Add(new AppSetting { Key = key, Value = value });
        else
            existing.Value = value;
    }
}
