namespace PayrollEngine.Domain;

/// <summary>
/// One employee's pay for one month, broken down line by line so a human can check it.
/// </summary>
public sealed record Payslip
{
    public required string EmployeeId { get; init; }

    public required string FullName { get; init; }

    public required string Department { get; init; }

    public decimal BasicSalary { get; init; }

    public decimal Allowances { get; init; }

    /// <summary>Overtime hours this payslip was worked out from, kept so the figure can be checked later.</summary>
    public decimal OvertimeHours { get; init; }

    /// <summary>Unpaid absence days this payslip was worked out from.</summary>
    public int UnpaidAbsenceDays { get; init; }

    /// <summary>Late minutes this payslip was worked out from.</summary>
    public int LateMinutes { get; init; }

    public decimal OvertimePay { get; init; }

    public decimal AbsenceDeduction { get; init; }

    public decimal LatenessDeduction { get; init; }

    /// <summary>Pay before any deduction.</summary>
    public decimal GrossPay { get; init; }

    /// <summary>Employee share of social insurance.</summary>
    public decimal EmployeeInsurance { get; init; }

    /// <summary>Employer share of social insurance: a cost to the employer, never deducted from pay.</summary>
    public decimal EmployerInsurance { get; init; }

    public decimal IncomeTax { get; init; }

    /// <summary>What the employee actually receives.</summary>
    public decimal NetPay { get; init; }

    public decimal TotalDeductions => EmployeeInsurance + IncomeTax;

    /// <summary>What the month costs the employer: gross pay plus the employer's insurance share.</summary>
    public decimal EmployerCost => GrossPay + EmployerInsurance;
}
