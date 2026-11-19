using DynamicForecastHub.Application.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DynamicForecastHub.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/pivot")]
public sealed class PivotController(IAppDbContext db, ISetupService setup, IOverrideService overrides) : ControllerBase
{
    [HttpGet("ap")]
    public async Task<IActionResult> ApPivot(CancellationToken ct)
    {
        var setupEntity = await setup.GetEntityAsync(ct);
        var apOverrides = (await overrides.ListApAsync(ct))
            .ToDictionary(o => o.InvoiceNumber, StringComparer.OrdinalIgnoreCase);
        var items = await db.ApOpenItems.AsNoTracking().ToListAsync(ct);

        var vendors = new Dictionary<string, decimal[]>(StringComparer.OrdinalIgnoreCase);
        var beyond = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);

        foreach (var item in items)
        {
            apOverrides.TryGetValue(item.InvoiceNumber, out var ov);
            if (ov?.PayStatus == "Hold") continue;

            var cashDate = ov?.PayDate ?? item.DueDate.AddDays(setupEntity.ApLagDays);
            if (cashDate < setupEntity.Week1Commencing) cashDate = setupEntity.Week1Commencing;
            var week = setupEntity.WeekForCashDate(cashDate);
            var aud = item.OutstandingAud ?? item.RemainingAmount;

            if (!vendors.TryGetValue(item.VendorName, out var arr))
            {
                arr = new decimal[13];
                vendors[item.VendorName] = arr;
            }

            if (week is null)
                beyond[item.VendorName] = beyond.GetValueOrDefault(item.VendorName) + aud;
            else
                arr[week.Value - 1] += aud;
        }

        var rows = vendors
            .Select(kv => new
            {
                vendorName = kv.Key,
                weeks = kv.Value,
                beyond = beyond.GetValueOrDefault(kv.Key),
                total = kv.Value.Sum() + beyond.GetValueOrDefault(kv.Key)
            })
            .OrderByDescending(r => r.total)
            .ToList();

        return Ok(new
        {
            week1Commencing = setupEntity.Week1Commencing,
            weekCommencingDates = Enumerable.Range(1, 13).Select(setupEntity.WeekCommencing),
            rows
        });
    }

    [HttpGet("ar")]
    public async Task<IActionResult> ArPivot(CancellationToken ct)
    {
        var setupEntity = await setup.GetEntityAsync(ct);
        var arOverrides = (await overrides.ListArAsync(ct))
            .ToDictionary(o => o.InvoiceNumber, StringComparer.OrdinalIgnoreCase);
        var items = await db.ArOpenItems.AsNoTracking().ToListAsync(ct);

        var customers = new Dictionary<string, decimal[]>(StringComparer.OrdinalIgnoreCase);
        var beyond = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);

        foreach (var item in items)
        {
            arOverrides.TryGetValue(item.InvoiceNumber, out var ov);
            if (ov?.IncludeStatus == "Exclude") continue;

            var cashDate = ov?.ExpectedReceiptDate ?? item.DueDate.AddDays(setupEntity.ArLagDays);
            if (cashDate < setupEntity.Week1Commencing) cashDate = setupEntity.Week1Commencing;
            var week = setupEntity.WeekForCashDate(cashDate);

            if (!customers.TryGetValue(item.CustomerName, out var arr))
            {
                arr = new decimal[13];
                customers[item.CustomerName] = arr;
            }

            if (week is null)
                beyond[item.CustomerName] = beyond.GetValueOrDefault(item.CustomerName) + item.RemainingAmount;
            else
                arr[week.Value - 1] += item.RemainingAmount;
        }

        var rows = customers
            .Select(kv => new
            {
                customerName = kv.Key,
                weeks = kv.Value,
                beyond = beyond.GetValueOrDefault(kv.Key),
                total = kv.Value.Sum() + beyond.GetValueOrDefault(kv.Key)
            })
            .OrderByDescending(r => r.total)
            .ToList();

        return Ok(new
        {
            week1Commencing = setupEntity.Week1Commencing,
            weekCommencingDates = Enumerable.Range(1, 13).Select(setupEntity.WeekCommencing),
            rows
        });
    }
}
