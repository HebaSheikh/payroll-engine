namespace PayrollEngine.Data.Entities;

/// <summary>
/// One payroll period as it was stored. A run is a snapshot: the payslips below it keep the
/// figures and the rules that produced them, so a later change to the tax bands cannot rewrite
/// a month that has already been paid.
/// </summary>
public sealed class PayrollRunEntity
{
    public int Id { get; set; }

    /// <summary>The payroll month, in the form "2026-12". One run per period.</summary>
    public string Period { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>The ruleset in force when the run was made, as JSON.</summary>
    public string RulesJson { get; set; } = string.Empty;

    public List<PayslipEntity> Payslips { get; set; } = new();
}
