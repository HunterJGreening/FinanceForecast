namespace DynamicForecastHub.Application.Abstractions;

public interface IBankService
{
    Task<IReadOnlyList<BankTransactionDto>> ListAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<BankTransactionDto>> ImportAsync(IReadOnlyList<ImportBankLineRequest> lines, string actor, CancellationToken cancellationToken = default);
    /// <summary>Import Bank Extract rows (multi-currency CR/DR → AUD).</summary>
    Task<IReadOnlyList<BankTransactionDto>> ImportExtractAsync(IReadOnlyList<ImportBankExtractLineRequest> lines, string actor, CancellationToken cancellationToken = default);
    Task<BankTransactionDto> SetOverrideAsync(Guid id, string? categoryOverride, string actor, CancellationToken cancellationToken = default);
    Task ClearAsync(string actor, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<BankRuleDto>> ListRulesAsync(CancellationToken cancellationToken = default);
    Task<BankRuleDto> UpsertRuleAsync(UpsertBankRuleRequest request, string actor, CancellationToken cancellationToken = default);
    Task DeleteRuleAsync(Guid id, string actor, CancellationToken cancellationToken = default);
    Task EnsureDefaultRulesAsync(CancellationToken cancellationToken = default);
    Task<(string CategoryKey, string Flags, int? WeekNumber, int? RuleRow)> CategoriseAsync(
        Domain.Entities.BankTransaction tx,
        Domain.Entities.ForecastSetup setup,
        IReadOnlyList<Domain.Entities.BankCategorisationRule> rules);
    Task<BankReconciliationDto> GetReconciliationAsync(CancellationToken cancellationToken = default);
}

public sealed record ImportBankLineRequest(
    DateOnly Date,
    string Description,
    decimal Amount,
    string? Reference = null,
    string? CategoryOverride = null);

/// <summary>Bank Extract paste columns (workbook Bank Extract A:X).</summary>
public sealed record ImportBankExtractLineRequest(
    DateOnly TransactionDate,
    string Narrative,
    decimal AbsoluteAmount,
    string TransactionIndicator,
    string? Account = null,
    string? Currency = null,
    string? BankReference = null,
    string? CategoryOverride = null,
    decimal? FxRateOverride = null);

public sealed record BankTransactionDto(
    Guid Id,
    DateOnly Date,
    string Description,
    decimal Amount,
    string? Reference,
    string? CategoryOverride,
    string FinalCategoryKey,
    string FinalCategoryLabel,
    int? WeekNumber,
    string Flags,
    bool MatchedByRule,
    string? Account = null,
    string? Currency = null,
    decimal? OriginalAmount = null,
    decimal? FxRateToAud = null,
    string? Source = null,
    int? ExtractRow = null,
    int? RuleRow = null);

public sealed record UpsertBankRuleRequest(
    string Keyword,
    string LineItemKey,
    string? Note = null,
    int? SortOrder = null,
    Guid? Id = null);

public sealed record BankRuleDto(
    Guid Id,
    string Keyword,
    string LineItemKey,
    string Label,
    string? Note,
    int SortOrder);

public sealed record BankReconciliationDto(
    decimal OpeningCash,
    decimal NetBankWeeks1To13,
    decimal CalculatedClosing,
    decimal? StatementClosingBalance,
    decimal? Difference,
    int DefaultedCount,
    int OutsideWindowCount,
    int PossibleDuplicateCount,
    int NoAudAmountCount);
