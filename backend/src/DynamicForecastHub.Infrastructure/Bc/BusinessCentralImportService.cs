using System.Net.Http.Headers;
using System.Text.Json;
using DynamicForecastHub.Application.Abstractions;
using DynamicForecastHub.Domain.Entities;

namespace DynamicForecastHub.Infrastructure.Bc;

public sealed class BusinessCentralImportService(
    IOpenItemImportWriter writer,
    BusinessCentralSettingsStore settingsStore,
    IDataSourceConnectionService connections,
    IHttpClientFactory httpClientFactory) : IBusinessCentralImportService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public BcFieldMapResponse GetFieldMap() =>
        new(
            "Open salesInvoices and purchaseInvoices from Business Central API v2.0 map into AR/AP rows, then into the 13-week cashflow by due date and remaining amount.",
            [
                Map("id / number", "ExternalId", "Stable source key", true),
                Map("number", "InvoiceNumber", "Invoice id on cashflow line", true),
                Map("customerNumber", "CustomerExternalId", "Customer id", false),
                Map("customerName", "CustomerName", "Party name on cashflow (inflow)", true),
                Map("invoiceDate", "InvoiceDate", "Invoice date (aging)", true),
                Map("dueDate", "DueDate", "Cash date → 13-week column", true),
                Map("totalAmountIncludingTax", "Amount", "Invoice total", false),
                Map("remainingAmount", "RemainingAmount", "Amount placed into forecast weeks", true),
            ],
            [
                Map("id / number", "ExternalId", "Stable source key", true),
                Map("number", "InvoiceNumber", "Invoice id on cashflow line", true),
                Map("vendorNumber", "VendorExternalId", "Vendor id", false),
                Map("vendorName", "VendorName", "Party name on cashflow (outflow)", true),
                Map("invoiceDate", "InvoiceDate", "Invoice date (aging)", true),
                Map("dueDate", "DueDate", "Cash date → 13-week column", true),
                Map("totalAmountIncludingTax", "Amount", "Invoice total", false),
                Map("remainingAmount", "RemainingAmount", "Amount placed into forecast weeks", true),
            ]);

    private static FieldMappingDto Map(string source, string target, string role, bool required) =>
        new(target, role, source, null, required, Mapped: true);

    public async Task<BusinessCentralTestResult> TestConnectionAsync(CancellationToken cancellationToken = default)
    {
        var (settings, secret) = await settingsStore.GetWithSecretAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(settings.TenantId) ||
            string.IsNullOrWhiteSpace(settings.ClientId) ||
            string.IsNullOrWhiteSpace(secret))
        {
            return new BusinessCentralTestResult(false,
                "Missing Tenant ID, Client ID, or Client Secret. Save settings or set BusinessCentral:ClientSecret in env.");
        }

        try
        {
            var token = await GetTokenAsync(settings.TenantId, settings.ClientId, secret!, cancellationToken);
            return new BusinessCentralTestResult(true, $"Connected. Token acquired for tenant {settings.TenantId}.");
        }
        catch (Exception ex)
        {
            return new BusinessCentralTestResult(false, ex.Message);
        }
    }

    public async Task<ImportBatch> ImportAsync(string actor, CancellationToken cancellationToken = default)
    {
        var (settings, secret) = await settingsStore.GetWithSecretAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(settings.TenantId) ||
            string.IsNullOrWhiteSpace(settings.Environment) ||
            string.IsNullOrWhiteSpace(settings.CompanyId) ||
            string.IsNullOrWhiteSpace(settings.ClientId) ||
            string.IsNullOrWhiteSpace(secret))
        {
            throw new InvalidOperationException(
                "Business Central is not configured. Save Tenant ID, Environment, Company ID, Client ID, and Client Secret first.");
        }

        await writer.ClearOperationalDatasetAsync(cancellationToken);

        var batch = await writer.BeginBatchAsync("BusinessCentral", cancellationToken: cancellationToken);
        try
        {
            var token = await GetTokenAsync(settings.TenantId, settings.ClientId, secret!, cancellationToken);
            var baseUrl =
                $"https://api.businesscentral.dynamics.com/v2.0/{settings.TenantId}/{settings.Environment}/api/v2.0/companies({settings.CompanyId})";

            var client = httpClientFactory.CreateClient("BusinessCentral");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var sales = await FetchSalesInvoicesAsync(client, baseUrl, cancellationToken);
            var purchases = await FetchPurchaseInvoicesAsync(client, baseUrl, cancellationToken);
            var asOf = DateOnly.FromDateTime(DateTime.UtcNow.Date);

            batch.SalesInvoiceCount = await writer.UpsertSalesAsync(sales, batch.Id, asOf, cancellationToken);
            batch.PurchaseInvoiceCount = await writer.UpsertPurchasesAsync(purchases, batch.Id, asOf, cancellationToken);

            await writer.CompleteBatchAsync(batch, actor,
                $"Business Central import: {batch.SalesInvoiceCount} sales, {batch.PurchaseInvoiceCount} purchase invoices.",
                cancellationToken);
            await connections.MarkActiveAsync("BusinessCentral", cancellationToken: cancellationToken);
            return batch;
        }
        catch (Exception ex)
        {
            await writer.FailBatchAsync(batch, ex.Message, cancellationToken);
            throw;
        }
    }

    private async Task<string> GetTokenAsync(string tenantId, string clientId, string clientSecret, CancellationToken ct)
    {
        var client = httpClientFactory.CreateClient("BusinessCentral");
        using var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "client_credentials",
            ["client_id"] = clientId,
            ["client_secret"] = clientSecret,
            ["scope"] = "https://api.businesscentral.dynamics.com/.default"
        });

        var res = await client.PostAsync($"https://login.microsoftonline.com/{tenantId}/oauth2/v2.0/token", content, ct);
        var body = await res.Content.ReadAsStringAsync(ct);
        if (!res.IsSuccessStatusCode)
            throw new InvalidOperationException($"Token request failed ({(int)res.StatusCode}): {body}");

        using var doc = JsonDocument.Parse(body);
        if (!doc.RootElement.TryGetProperty("access_token", out var tokenProp))
            throw new InvalidOperationException("Token response missing access_token.");
        return tokenProp.GetString()!;
    }

    private static async Task<List<BcSalesInvoice>> FetchSalesInvoicesAsync(
        HttpClient client, string baseUrl, CancellationToken ct)
    {
        // Prefer open invoices with remaining amount
        var url = $"{baseUrl}/salesInvoices?$filter=status eq 'Open'&$top=200";
        using var res = await client.GetAsync(url, ct);
        var body = await res.Content.ReadAsStringAsync(ct);
        if (!res.IsSuccessStatusCode)
            throw new InvalidOperationException($"salesInvoices failed ({(int)res.StatusCode}): {body}");

        using var doc = JsonDocument.Parse(body);
        var list = new List<BcSalesInvoice>();
        if (!doc.RootElement.TryGetProperty("value", out var values)) return list;

        foreach (var item in values.EnumerateArray())
        {
            var id = GetString(item, "id") ?? GetString(item, "number") ?? Guid.NewGuid().ToString("N");
            var number = GetString(item, "number") ?? id;
            var remaining = GetDecimal(item, "remainingAmount") ?? GetDecimal(item, "totalAmountIncludingTax") ?? 0m;
            var total = GetDecimal(item, "totalAmountIncludingTax") ?? remaining;
            list.Add(new BcSalesInvoice
            {
                ExternalId = id,
                InvoiceNumber = number,
                CustomerExternalId = GetString(item, "customerNumber") ?? "",
                CustomerName = GetString(item, "customerName") ?? "",
                InvoiceDate = ParseDate(GetString(item, "invoiceDate")),
                DueDate = ParseDate(GetString(item, "dueDate")),
                Amount = total,
                RemainingAmount = remaining,
                SourcePayloadJson = item.GetRawText()
            });
        }
        return list;
    }

    private static async Task<List<BcPurchaseInvoice>> FetchPurchaseInvoicesAsync(
        HttpClient client, string baseUrl, CancellationToken ct)
    {
        var url = $"{baseUrl}/purchaseInvoices?$filter=status eq 'Open'&$top=200";
        using var res = await client.GetAsync(url, ct);
        var body = await res.Content.ReadAsStringAsync(ct);
        if (!res.IsSuccessStatusCode)
            throw new InvalidOperationException($"purchaseInvoices failed ({(int)res.StatusCode}): {body}");

        using var doc = JsonDocument.Parse(body);
        var list = new List<BcPurchaseInvoice>();
        if (!doc.RootElement.TryGetProperty("value", out var values)) return list;

        foreach (var item in values.EnumerateArray())
        {
            var id = GetString(item, "id") ?? GetString(item, "number") ?? Guid.NewGuid().ToString("N");
            var number = GetString(item, "number") ?? id;
            var remaining = GetDecimal(item, "remainingAmount") ?? GetDecimal(item, "totalAmountIncludingTax") ?? 0m;
            var total = GetDecimal(item, "totalAmountIncludingTax") ?? remaining;
            list.Add(new BcPurchaseInvoice
            {
                ExternalId = id,
                InvoiceNumber = number,
                VendorExternalId = GetString(item, "vendorNumber") ?? "",
                VendorName = GetString(item, "vendorName") ?? "",
                InvoiceDate = ParseDate(GetString(item, "invoiceDate")),
                DueDate = ParseDate(GetString(item, "dueDate")),
                Amount = total,
                RemainingAmount = remaining,
                SourcePayloadJson = item.GetRawText()
            });
        }
        return list;
    }

    private static string? GetString(JsonElement el, string name) =>
        el.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;

    private static decimal? GetDecimal(JsonElement el, string name)
    {
        if (!el.TryGetProperty(name, out var p)) return null;
        if (p.ValueKind == JsonValueKind.Number && p.TryGetDecimal(out var d)) return d;
        if (p.ValueKind == JsonValueKind.String && decimal.TryParse(p.GetString(), out var s)) return s;
        return null;
    }

    private static DateOnly ParseDate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return DateOnly.FromDateTime(DateTime.UtcNow.Date);
        return DateOnly.TryParse(value, out var d) ? d : DateOnly.FromDateTime(DateTime.UtcNow.Date);
    }
}
