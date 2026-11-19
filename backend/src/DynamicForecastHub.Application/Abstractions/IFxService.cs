namespace DynamicForecastHub.Application.Abstractions;

public interface IFxService
{
    Task EnsureDefaultsAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<FxRateDto>> ListRatesAsync(CancellationToken cancellationToken = default);
    Task<FxRateDto> UpsertRateAsync(UpsertFxRateRequest request, string actor, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<SupplierCurrencyRuleDto>> ListSupplierCurrenciesAsync(CancellationToken cancellationToken = default);
    Task<SupplierCurrencyRuleDto> UpsertSupplierCurrencyAsync(UpsertSupplierCurrencyRequest request, string actor, CancellationToken cancellationToken = default);
    Task DeleteSupplierCurrencyAsync(Guid id, string actor, CancellationToken cancellationToken = default);
    Task<decimal?> GetRateToAudAsync(string currency, CancellationToken cancellationToken = default);
    Task<string?> GetSupplierCurrencyAsync(string supplierName, CancellationToken cancellationToken = default);
    /// <summary>Apply Rules supplier currency + Bank FX rates onto all AP open items (Outstanding AUD).</summary>
    Task RefreshApFxAsync(string actor, CancellationToken cancellationToken = default);
    /// <summary>Apply Currency on AR open items × FX rates → Outstanding AUD.</summary>
    Task RefreshArFxAsync(string actor, CancellationToken cancellationToken = default);
    Task RefreshAllOpenItemFxAsync(string actor, CancellationToken cancellationToken = default);
    Task<(decimal? AudAmount, string? Currency, decimal? Rate, string Status)> ConvertToAudAsync(
        string? supplierName, decimal remainingAmount, CancellationToken cancellationToken = default);
    Task<(decimal? AudAmount, string? Currency, decimal? Rate, string Status)> ConvertCurrencyToAudAsync(
        string? currency, decimal remainingAmount, CancellationToken cancellationToken = default);
}

public sealed record FxRateDto(Guid Id, string Currency, decimal RateToAud, DateTimeOffset? UpdatedAt, string? SourceNote);
public sealed record UpsertFxRateRequest(string Currency, decimal RateToAud, string? SourceNote = null, Guid? Id = null);

public sealed record SupplierCurrencyRuleDto(Guid Id, string SupplierName, string Currency, string? Note);
public sealed record UpsertSupplierCurrencyRequest(string SupplierName, string Currency, string? Note = null, Guid? Id = null);
