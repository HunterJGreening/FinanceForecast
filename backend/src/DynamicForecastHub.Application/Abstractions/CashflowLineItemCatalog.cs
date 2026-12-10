using DynamicForecastHub.Domain.Enums;

namespace DynamicForecastHub.Application.Abstractions;

/// <summary>
/// Excel Setup line items for workbook 13-week-cashflow-forecast_v2.2_AP_FX
/// (Setup!A21:A35).
/// </summary>
public static partial class CashflowLineItemCatalog
{
    public const string InvoicePrefix = "REC-";

    public static readonly IReadOnlyList<CashflowLineItemDto> Items =
    [
        new("customer_receipts", "Customer receipts", ForecastFlow.Inflow, "Receipt", false, Required: true),
        new("other_receipts", "Other receipts", ForecastFlow.Inflow, "Receipt", false),
        new("vendor_payments", "Vendor Payments", ForecastFlow.Outflow, "Payment", false, Required: true),
        new("sundry_payments", "Sundry Payments", ForecastFlow.Outflow, "Payment", false),
        new("amex_visa", "AMEX/ANZ VISA", ForecastFlow.Outflow, "Payment", false),
        new("payroll", "Payroll", ForecastFlow.Outflow, "Payment", false),
        new("payg", "PAYG", ForecastFlow.Outflow, "Payment", false),
        new("super", "Super", ForecastFlow.Outflow, "Payment", false),
        new("rent", "Rent", ForecastFlow.Outflow, "Payment", false),
        new("gst_bas", "GST/BAS", ForecastFlow.Outflow, "Payment", false),
        new("payroll_tax", "Payroll Tax", ForecastFlow.Outflow, "Payment", false),
        new("interest", "Interest", ForecastFlow.Outflow, "Payment", false),
        new("loan", "Loan", ForecastFlow.Outflow, "Payment", false),
        new("other_payments", "Other Payments", ForecastFlow.Outflow, "Payment", false),
        new("ignore", "Ignore (internal transfer)", ForecastFlow.Cash, "Ignore", true),
    ];

    public static readonly IReadOnlyList<string> ForecastKeys =
    [
        "customer_receipts", "other_receipts",
        "vendor_payments", "sundry_payments", "amex_visa",
        "payroll", "payg", "super", "rent", "gst_bas", "payroll_tax", "interest", "loan", "other_payments",
    ];

    public static readonly IReadOnlyList<string> ReceiptKeys = ["customer_receipts", "other_receipts"];

    public static readonly IReadOnlyList<string> PaymentKeys =
    [
        "vendor_payments", "sundry_payments", "amex_visa",
        "payroll", "payg", "super", "rent", "gst_bas", "payroll_tax", "interest", "loan", "other_payments",
    ];

    public static CashflowLineItemDto? Find(string key) =>
        Items.FirstOrDefault(i => i.Key.Equals(MigrateLegacyKey(key), StringComparison.OrdinalIgnoreCase));

    public static string Label(string key, IReadOnlyDictionary<string, string>? overrides = null)
    {
        var normalized = MigrateLegacyKey(key);
        if (overrides is not null && overrides.TryGetValue(normalized, out var custom) && !string.IsNullOrWhiteSpace(custom))
            return custom;
        // Also allow override keyed by legacy name
        if (overrides is not null && overrides.TryGetValue(key, out var legacyCustom) && !string.IsNullOrWhiteSpace(legacyCustom))
            return legacyCustom;
        return Find(normalized)?.DefaultLabel ?? key;
    }

    public static string InvoiceNumber(string key) =>
        $"{InvoicePrefix}{MigrateLegacyKey(key).Trim().ToUpperInvariant()}";

    public static string? KeyFromInvoice(string invoiceNumber)
    {
        if (!invoiceNumber.StartsWith(InvoicePrefix, StringComparison.OrdinalIgnoreCase)
            && !invoiceNumber.StartsWith("PLAN-", StringComparison.OrdinalIgnoreCase)
            && !invoiceNumber.Equals("PAYROLL", StringComparison.OrdinalIgnoreCase)
            && !invoiceNumber.Equals("RENT", StringComparison.OrdinalIgnoreCase))
            return null;

        if (invoiceNumber.Equals("PAYROLL", StringComparison.OrdinalIgnoreCase)) return "payroll";
        if (invoiceNumber.Equals("RENT", StringComparison.OrdinalIgnoreCase)) return "rent";

        var prefix = invoiceNumber.StartsWith(InvoicePrefix, StringComparison.OrdinalIgnoreCase)
            ? InvoicePrefix
            : "PLAN-";
        var raw = invoiceNumber[prefix.Length..].Trim().ToLowerInvariant();
        raw = MigrateLegacyKey(raw);
        if (string.IsNullOrWhiteSpace(raw)
            || raw is "ignore" or "opening" or "closing" or "net"
                or "total_receipts" or "total_payments" or "basis")
            return null;
        // Built-in or user-defined category (custom keys are not in the static catalogue).
        return raw;
    }

    /// <summary>Maps legacy app keys and workbook label-ish tokens onto v2.2 keys.</summary>
    public static string MigrateLegacyKey(string key)
    {
        var k = key.Trim().ToLowerInvariant().Replace(' ', '_').Replace('-', '_').Replace('&', '_');
        while (k.Contains("__", StringComparison.Ordinal))
            k = k.Replace("__", "_", StringComparison.Ordinal);

        return k switch
        {
            "other_operating_income" or "financing_inflows" or "other_inflows" => "other_receipts",
            "supplier_ap" or "suppliers" or "vendor_payment" or "vendorpayments" => "vendor_payments",
            "sundry" or "sundry_payment" => "sundry_payments",
            "amex" or "anz_visa" or "amex_anz_visa" or "card" => "amex_visa",
            "utilities" or "insurance" or "capex" or "other_outflows" => "other_payments",
            "tax" or "tax_bas" or "gst" or "bas" or "gst_bas_payg" => "gst_bas",
            "debt" or "loan_repayments" => "loan",
            "payroll_super" or "payroll_and_super" => "payroll",
            "superann" or "superannuation" => "super",
            "payg_withholding" => "payg",
            "payrolltax" => "payroll_tax",
            "rent_occupancy" or "rent_and_occupancy" => "rent",
            "other_payment" => "other_payments",
            "customer_receipt" => "customer_receipts",
            "other_receipt" => "other_receipts",
            _ => k
        };
    }

    /// <summary>Resolve a category from a workbook Setup label (e.g. "Vendor Payments").</summary>
    public static string? KeyFromLabel(string label)
    {
        if (string.IsNullOrWhiteSpace(label)) return null;
        var exact = Items.FirstOrDefault(i =>
            i.DefaultLabel.Equals(label.Trim(), StringComparison.OrdinalIgnoreCase));
        if (exact is not null) return exact.Key;
        return MigrateLegacyKey(label) is { } migrated && Find(migrated) is not null
            ? migrated
            : null;
    }

    public static string ApDefaultKey => "vendor_payments";
    public static string ArDefaultKey => "customer_receipts";

    public static bool IsRequiredKey(string key) =>
        Items.Any(i => i.Required && i.Key.Equals(MigrateLegacyKey(key), StringComparison.OrdinalIgnoreCase));
}

public sealed record CashflowLineItemDto(
    string Key,
    string DefaultLabel,
    ForecastFlow Flow,
    string Type,
    bool BankOnly,
    bool IsCustom = false,
    bool Hidden = false,
    bool Required = false);

/// <summary>User-defined forecast category (persisted in setup/AppSettings).</summary>
public sealed record CustomCashflowLineItemDto(
    string Key,
    string Label,
    ForecastFlow Flow);

/// <summary>Effective catalogue after custom adds + hidden defaults.</summary>
public sealed class CashflowCategorySet
{
    public CashflowCategorySet(IReadOnlyList<CashflowLineItemDto> items)
    {
        All = items;
        ForecastItems = items.Where(i => !i.BankOnly && !i.Hidden).ToList();
        ForecastKeys = ForecastItems.Select(i => i.Key).ToList();
        ReceiptKeys = ForecastItems.Where(i => i.Flow == ForecastFlow.Inflow).Select(i => i.Key).ToList();
        PaymentKeys = ForecastItems.Where(i => i.Flow == ForecastFlow.Outflow).Select(i => i.Key).ToList();
    }

    public IReadOnlyList<CashflowLineItemDto> All { get; }
    public IReadOnlyList<CashflowLineItemDto> ForecastItems { get; }
    public IReadOnlyList<string> ForecastKeys { get; }
    public IReadOnlyList<string> ReceiptKeys { get; }
    public IReadOnlyList<string> PaymentKeys { get; }

    public CashflowLineItemDto? Find(string key)
    {
        var normalized = CashflowLineItemCatalog.MigrateLegacyKey(key);
        return All.FirstOrDefault(i => i.Key.Equals(normalized, StringComparison.OrdinalIgnoreCase));
    }

    public string Label(string key, IReadOnlyDictionary<string, string>? overrides = null)
    {
        var normalized = CashflowLineItemCatalog.MigrateLegacyKey(key);
        if (overrides is not null && overrides.TryGetValue(normalized, out var custom) && !string.IsNullOrWhiteSpace(custom))
            return custom;
        if (Find(normalized) is { } item)
            return item.DefaultLabel;
        return CashflowLineItemCatalog.Label(key, overrides);
    }

    /// <summary>
    /// Prefer the requested AP key when it is an active payment category; otherwise the first
    /// visible payment key (or the static default when none are visible).
    /// </summary>
    public string ResolveApLineKey(string? requested)
    {
        var key = CashflowLineItemCatalog.MigrateLegacyKey(
            string.IsNullOrWhiteSpace(requested) ? CashflowLineItemCatalog.ApDefaultKey : requested);
        if (PaymentKeys.Contains(key, StringComparer.OrdinalIgnoreCase))
            return PaymentKeys.First(k => k.Equals(key, StringComparison.OrdinalIgnoreCase));
        if (PaymentKeys.Contains(CashflowLineItemCatalog.ApDefaultKey, StringComparer.OrdinalIgnoreCase))
            return CashflowLineItemCatalog.ApDefaultKey;
        return PaymentKeys.FirstOrDefault() ?? CashflowLineItemCatalog.ApDefaultKey;
    }

    /// <summary>
    /// Prefer the requested AR key when it is an active receipt category; otherwise the first
    /// visible receipt key (or the static default when none are visible).
    /// </summary>
    public string ResolveArLineKey(string? requested)
    {
        var key = CashflowLineItemCatalog.MigrateLegacyKey(
            string.IsNullOrWhiteSpace(requested) ? CashflowLineItemCatalog.ArDefaultKey : requested);
        if (ReceiptKeys.Contains(key, StringComparer.OrdinalIgnoreCase))
            return ReceiptKeys.First(k => k.Equals(key, StringComparison.OrdinalIgnoreCase));
        if (ReceiptKeys.Contains(CashflowLineItemCatalog.ArDefaultKey, StringComparer.OrdinalIgnoreCase))
            return CashflowLineItemCatalog.ArDefaultKey;
        return ReceiptKeys.FirstOrDefault() ?? CashflowLineItemCatalog.ArDefaultKey;
    }
}

public static partial class CashflowLineItemCatalog
{
    public static CashflowCategorySet BuildSet(
        IEnumerable<CustomCashflowLineItemDto>? custom = null,
        IEnumerable<string>? hiddenKeys = null)
    {
        var hidden = new HashSet<string>(
            (hiddenKeys ?? []).Select(MigrateLegacyKey),
            StringComparer.OrdinalIgnoreCase);

        var list = new List<CashflowLineItemDto>();
        foreach (var item in Items)
        {
            // Required rows (e.g. vendor_payments) cannot be hidden.
            list.Add(item with
            {
                Hidden = !item.Required && !item.BankOnly && hidden.Contains(item.Key),
            });
        }

        foreach (var c in custom ?? [])
        {
            if (string.IsNullOrWhiteSpace(c.Key) || string.IsNullOrWhiteSpace(c.Label)) continue;
            var key = MigrateLegacyKey(c.Key);
            if (string.IsNullOrWhiteSpace(key) || key is "ignore" or "opening" or "closing" or "net"
                or "total_receipts" or "total_payments" or "basis")
                continue;
            if (list.Any(i => i.Key.Equals(key, StringComparison.OrdinalIgnoreCase)))
                continue;

            var flow = c.Flow is ForecastFlow.Inflow ? ForecastFlow.Inflow : ForecastFlow.Outflow;
            list.Add(new CashflowLineItemDto(
                key,
                c.Label.Trim(),
                flow,
                flow == ForecastFlow.Inflow ? "Receipt" : "Payment",
                BankOnly: false,
                IsCustom: true,
                Hidden: hidden.Contains(key)));
        }

        return new CashflowCategorySet(list);
    }
}
