using System.Text.Json;
using DynamicForecastHub.Domain.Entities;

namespace DynamicForecastHub.Infrastructure.Bc;

internal static class DemoBcData
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public sealed record Bundle(
        IReadOnlyList<BcCustomer> Customers,
        IReadOnlyList<BcVendor> Vendors,
        IReadOnlyList<BcSalesInvoice> SalesInvoices,
        IReadOnlyList<BcPurchaseInvoice> PurchaseInvoices,
        IReadOnlyList<BcGlEntry> GlEntries);

    public static Bundle Build(DateOnly asOf)
    {
        var customers = new List<BcCustomer>
        {
            Cust("C-1001", "Harbour Bridge Contractors", "Net 45", 750_000m, 42),
            Cust("C-1002", "Pacific Civil Group", "Net 30", 500_000m, 35),
            Cust("C-1003", "Summit Structural Pty Ltd", "Net 60", 900_000m, 51),
            Cust("C-1004", "Redrock Fit-Outs", "Net 30", 250_000m, 28),
            Cust("C-1005", "Metro Rail Alliance", "Net 45", 1_200_000m, 40),
            Cust("C-1006", "Coastal Formwork Co", "Net 30", 180_000m, 33)
        };

        var vendors = new List<BcVendor>
        {
            Vend("V-2001", "Aussie Steel Supply", "Net 30", 30),
            Vend("V-2002", "Concrete Partners AU", "Net 45", 38),
            Vend("V-2003", "SiteSafe Equipment Hire", "Net 14", 18),
            Vend("V-2004", "Northern Aggregate Mills", "Net 30", 29),
            Vend("V-2005", "BuildPro Payroll Services", "Net 7", 7),
            Vend("V-2006", "Urban Crane Logistics", "Net 30", 31)
        };

        var sales = new List<BcSalesInvoice>
        {
            Sale("SI-90001", "INV-AR-2401", customers[0], asOf.AddDays(-52), asOf.AddDays(-7), 186_500m, 186_500m),
            Sale("SI-90002", "INV-AR-2402", customers[1], asOf.AddDays(-28), asOf.AddDays(2), 94_200m, 94_200m),
            Sale("SI-90003", "INV-AR-2403", customers[2], asOf.AddDays(-75), asOf.AddDays(-15), 312_000m, 210_000m),
            Sale("SI-90004", "INV-AR-2404", customers[3], asOf.AddDays(-12), asOf.AddDays(18), 41_750m, 41_750m),
            Sale("SI-90005", "INV-AR-2405", customers[4], asOf.AddDays(-40), asOf.AddDays(5), 425_000m, 425_000m),
            Sale("SI-90006", "INV-AR-2406", customers[5], asOf.AddDays(-8), asOf.AddDays(22), 27_900m, 27_900m),
            Sale("SI-90007", "INV-AR-2407", customers[0], asOf.AddDays(-95), asOf.AddDays(-50), 68_400m, 68_400m),
            Sale("SI-90008", "INV-AR-2408", customers[1], asOf.AddDays(-5), asOf.AddDays(25), 155_000m, 155_000m),
            // Intentionally odd rows for validation demos
            Sale("SI-90009", "INV-AR-2409", customers[2], asOf.AddDays(-20), asOf.AddDays(-30), 12_000m, 12_000m), // invalid dates
            Sale("SI-90010", "INV-AR-DUP", customers[3], asOf.AddDays(-18), asOf.AddDays(12), 9_500m, 9_500m),
            Sale("SI-90011", "INV-AR-DUP", customers[4], asOf.AddDays(-16), asOf.AddDays(14), 8_200m, 8_200m), // duplicate number
            Sale("SI-90012", "INV-AR-2410", new BcCustomer { ExternalId = "", Name = "" }, asOf.AddDays(-10), asOf.AddDays(20), 15_000m, 15_000m) // missing party
        };

        var purchases = new List<BcPurchaseInvoice>
        {
            Purchase("PI-80001", "INV-AP-1101", vendors[0], asOf.AddDays(-21), asOf.AddDays(9), 142_000m, 142_000m),
            Purchase("PI-80002", "INV-AP-1102", vendors[1], asOf.AddDays(-35), asOf.AddDays(-5), 88_600m, 88_600m),
            Purchase("PI-80003", "INV-AP-1103", vendors[2], asOf.AddDays(-6), asOf.AddDays(8), 19_400m, 19_400m),
            Purchase("PI-80004", "INV-AP-1104", vendors[3], asOf.AddDays(-14), asOf.AddDays(16), 63_250m, 63_250m),
            Purchase("PI-80005", "INV-AP-1105", vendors[5], asOf.AddDays(-3), asOf.AddDays(4), 76_800m, 76_800m),
            Purchase("PI-80006", "INV-AP-1106", vendors[0], asOf.AddDays(-45), asOf.AddDays(-15), 54_000m, 20_000m),
            Purchase("PI-80007", "INV-AP-1107", vendors[1], asOf.AddDays(-2), asOf.AddDays(28), 210_000m, 210_000m),
            Purchase("PI-80008", "INV-AP-NEG", vendors[2], asOf.AddDays(-9), asOf.AddDays(5), 4_000m, -500m), // negative
            Purchase("PI-80009", "INV-AP-DUP", vendors[3], asOf.AddDays(-11), asOf.AddDays(19), 11_000m, 11_000m),
            Purchase("PI-80010", "INV-AP-DUP", vendors[4], asOf.AddDays(-10), asOf.AddDays(20), 7_500m, 7_500m)
        };

        var gl = new List<BcGlEntry>();
        for (var m = 5; m >= 0; m--)
        {
            var month = asOf.AddMonths(-m);
            var season = 1m + 0.08m * (decimal)Math.Sin(m);
            gl.Add(Gl($"GL-REV-{m}", month.AddDays(25), "4000", "Construction Revenue", "Revenue", 420_000m * season));
            gl.Add(Gl($"GL-COGS-{m}", month.AddDays(26), "5000", "Materials & Subcontract", "Expense", 245_000m * season));
            gl.Add(Gl($"GL-PAY-{m}", month.AddDays(27), "6100", "Payroll", "Expense", 185_000m));
            gl.Add(Gl($"GL-RENT-{m}", month.AddDays(1), "6200", "Site & Office Rent", "Expense", 42_000m));
        }
        gl.Add(Gl("GL-CASH-0", asOf, "1000", "Operating Cash", "Cash", 1_250_000m));

        return new Bundle(customers, vendors, sales, purchases, gl);
    }

    private static BcCustomer Cust(string id, string name, string terms, decimal limit, int avg) => new()
    {
        ExternalId = id,
        Name = name,
        PaymentTerms = terms,
        CreditLimit = limit,
        AvgPaymentDays = avg,
        SourcePayloadJson = JsonSerializer.Serialize(new { id, name, terms }, JsonOptions)
    };

    private static BcVendor Vend(string id, string name, string terms, int avg) => new()
    {
        ExternalId = id,
        Name = name,
        PaymentTerms = terms,
        AvgPaymentDays = avg,
        SourcePayloadJson = JsonSerializer.Serialize(new { id, name, terms }, JsonOptions)
    };

    private static BcSalesInvoice Sale(string ext, string number, BcCustomer c, DateOnly inv, DateOnly due, decimal amt, decimal rem) => new()
    {
        ExternalId = ext,
        InvoiceNumber = number,
        CustomerExternalId = c.ExternalId,
        CustomerName = c.Name,
        InvoiceDate = inv,
        DueDate = due,
        Amount = amt,
        RemainingAmount = rem,
        SourcePayloadJson = JsonSerializer.Serialize(new { ext, number, c.ExternalId, amt, rem }, JsonOptions)
    };

    private static BcPurchaseInvoice Purchase(string ext, string number, BcVendor v, DateOnly inv, DateOnly due, decimal amt, decimal rem) => new()
    {
        ExternalId = ext,
        InvoiceNumber = number,
        VendorExternalId = v.ExternalId,
        VendorName = v.Name,
        InvoiceDate = inv,
        DueDate = due,
        Amount = amt,
        RemainingAmount = rem,
        SourcePayloadJson = JsonSerializer.Serialize(new { ext, number, v.ExternalId, amt, rem }, JsonOptions)
    };

    private static BcGlEntry Gl(string ext, DateOnly date, string code, string name, string cat, decimal amt) => new()
    {
        ExternalId = ext,
        PostingDate = date,
        AccountCode = code,
        AccountName = name,
        Category = cat,
        Amount = Math.Round(amt, 2),
        SourcePayloadJson = JsonSerializer.Serialize(new { ext, code, cat, amt }, JsonOptions)
    };
}
