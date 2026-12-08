namespace PayrollEngine.Domain;

/// <summary>
/// A salaried employee on a monthly contract. All amounts are monthly and in EGP.
/// </summary>
public sealed record Employee
{
    /// <summary>Payroll reference, unique inside one employer (for example "EMP-001").</summary>
    public required string Id { get; init; }

    public required string FullName { get; init; }

    public required string JobTitle { get; init; }

    public required string Department { get; init; }

    /// <summary>Base monthly salary, before allowances.</summary>
    public required decimal BasicSalary { get; init; }

    /// <summary>Monthly housing allowance. Taxable in this model.</summary>
    public decimal HousingAllowance { get; init; }

    /// <summary>Monthly transport allowance. Taxable in this model.</summary>
    public decimal TransportAllowance { get; init; }

    /// <summary>Basic salary plus allowances: the figure absence and overtime are measured against.</summary>
    public decimal ContractedMonthlyPay => BasicSalary + HousingAllowance + TransportAllowance;
}
