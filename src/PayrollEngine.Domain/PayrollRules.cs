namespace PayrollEngine.Domain;

/// <summary>One band of a progressive annual income-tax scale.</summary>
/// <param name="UpToAnnual">Top of the band, inclusive, in EGP per year.</param>
/// <param name="Rate">Marginal rate charged inside the band, as a fraction (0.10 = 10%).</param>
public sealed record TaxBracket(decimal UpToAnnual, decimal Rate);

/// <summary>
/// The numbers the engine multiplies by. Nothing here is hard-coded inside the calculator:
/// pass a different instance and the same engine produces a different payroll.
/// </summary>
/// <remarks>
/// The defaults are <b>illustrative placeholders</b>, not a statement of current Egyptian law.
/// Insurance rates, ceilings and tax bands change; confirm them with the payroll accountant for
/// the period you are running and pass them in.
/// </remarks>
public sealed record PayrollRules
{
    /// <summary>Employee share of social insurance, deducted from pay.</summary>
    public decimal EmployeeInsuranceRate { get; init; } = 0.11m;

    /// <summary>Employer share of social insurance, a cost on top of gross pay.</summary>
    public decimal EmployerInsuranceRate { get; init; } = 0.1875m;

    /// <summary>Gross pay below this is insured at the floor rather than at the real figure.</summary>
    public decimal InsuranceFloor { get; init; } = 2_000m;

    /// <summary>Gross pay above this is insured up to the ceiling only.</summary>
    public decimal InsuranceCeiling { get; init; } = 12_600m;

    /// <summary>Annual amount removed from taxable income before the scale is applied.</summary>
    public decimal PersonalAnnualExemption { get; init; } = 20_000m;

    /// <summary>Pay multiplier for an overtime hour.</summary>
    public decimal OvertimeMultiplier { get; init; } = 1.5m;

    /// <summary>Hours a full month is paid for: the divisor behind the hourly rate.</summary>
    public decimal StandardMonthlyHours { get; init; } = 208m;

    /// <summary>Days a full month is paid for: the divisor behind the daily rate.</summary>
    public decimal StandardMonthlyDays { get; init; } = 30m;

    /// <summary>Progressive annual bands, lowest first. The last band should have no upper limit.</summary>
    public IReadOnlyList<TaxBracket> TaxBrackets { get; init; } = DefaultTaxBrackets;

    private static readonly TaxBracket[] DefaultTaxBrackets =
    {
        new(40_000m, 0.000m),
        new(55_000m, 0.100m),
        new(70_000m, 0.150m),
        new(200_000m, 0.200m),
        new(400_000m, 0.225m),
        new(1_200_000m, 0.250m),
        new(decimal.MaxValue, 0.275m),
    };

    /// <summary>A ready-made ruleset with the illustrative defaults above.</summary>
    public static PayrollRules Illustrative { get; } = new();
}
