using DynamicForecastHub.Application.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DynamicForecastHub.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/bank")]
public sealed class BankController(IBankService bank) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) => Ok(await bank.ListAsync(ct));

    [HttpPost("import")]
    public async Task<IActionResult> Import([FromBody] IReadOnlyList<ImportBankLineRequest> lines, CancellationToken ct)
    {
        if (lines is null || lines.Count == 0)
            return BadRequest(new { message = "No bank lines provided." });
        return Ok(await bank.ImportAsync(lines, User.Identity?.Name ?? "unknown", ct));
    }

    [HttpPost("import-extract")]
    public async Task<IActionResult> ImportExtract([FromBody] IReadOnlyList<ImportBankExtractLineRequest> lines, CancellationToken ct)
    {
        if (lines is null || lines.Count == 0)
            return BadRequest(new { message = "No bank extract lines provided." });
        return Ok(await bank.ImportExtractAsync(lines, User.Identity?.Name ?? "unknown", ct));
    }

    [HttpGet("reconciliation")]
    public async Task<IActionResult> Reconciliation(CancellationToken ct) =>
        Ok(await bank.GetReconciliationAsync(ct));

    [HttpPost("{id:guid}/override")]
    public async Task<IActionResult> Override(Guid id, [FromBody] OverrideBody body, CancellationToken ct)
    {
        try
        {
            return Ok(await bank.SetOverrideAsync(id, body.CategoryOverride, User.Identity?.Name ?? "unknown", ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpDelete]
    public async Task<IActionResult> Clear(CancellationToken ct)
    {
        await bank.ClearAsync(User.Identity?.Name ?? "unknown", ct);
        return NoContent();
    }

    [HttpGet("rules")]
    public async Task<IActionResult> Rules(CancellationToken ct) => Ok(await bank.ListRulesAsync(ct));

    [HttpPost("rules")]
    public async Task<IActionResult> UpsertRule([FromBody] UpsertBankRuleRequest request, CancellationToken ct)
    {
        try
        {
            return Ok(await bank.UpsertRuleAsync(request, User.Identity?.Name ?? "unknown", ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpDelete("rules/{id:guid}")]
    public async Task<IActionResult> DeleteRule(Guid id, CancellationToken ct)
    {
        await bank.DeleteRuleAsync(id, User.Identity?.Name ?? "unknown", ct);
        return NoContent();
    }

    public sealed record OverrideBody(string? CategoryOverride);
}
