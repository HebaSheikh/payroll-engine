namespace PayrollEngine.Data.Entities;

/// <summary>
/// One stored payslip: the attendance it was worked out from and every money line on it.
/// Every amount is stored rather than recalculated on read, because a stored payslip must not
/// change when the rules change.
/// </summary>
public sealed class PayslipEntity
{
    public int Id { get; set; }

    public int PayrollRunId { get; set; }

    public string EmployeeId { get; set; } = string.Empty;

    public string FullName { get; set; } = string.Empty;

    public string Department { get; set; } = string.Empty;

    public decimal OvertimeHours { get; set; }

    public int UnpaidAbsenceDays { get; set; }

    public int LateMinutes { get; set; }

    public decimal BasicSalary { get; set; }

    public decimal Allowances { get; set; }

    public decimal OvertimePay { get; set; }

    public decimal AbsenceDeduction { get; set; }

    public decimal LatenessDeduction { get; set; }

    public decimal GrossPay { get; set; }

    public decimal EmployeeInsurance { get; set; }

    public decimal EmployerInsurance { get; set; }

    public decimal IncomeTax { get; set; }

    public decimal NetPay { get; set; }
}
