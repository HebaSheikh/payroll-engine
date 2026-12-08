using PayrollEngine.Domain;

namespace PayrollEngine.Application;

/// <summary>
/// A whole month's payroll: every payslip plus the totals finance needs to post the journal.
/// </summary>
public sealed record PayrollRun(string Period, IReadOnlyList<Payslip> Payslips)
{
    public int HeadCount => Payslips.Count;

    public decimal TotalGross => Payslips.Sum(p => p.GrossPay);

    public decimal TotalNet => Payslips.Sum(p => p.NetPay);

    public decimal TotalIncomeTax => Payslips.Sum(p => p.IncomeTax);

    public decimal TotalEmployeeInsurance => Payslips.Sum(p => p.EmployeeInsurance);

    public decimal TotalEmployerInsurance => Payslips.Sum(p => p.EmployerInsurance);

    /// <summary>Gross pay plus the employer's own insurance share: the real monthly cost of the team.</summary>
    public decimal TotalEmployerCost => Payslips.Sum(p => p.EmployerCost);
}
