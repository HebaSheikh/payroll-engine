namespace PayrollEngine.Domain;

/// <summary>
/// Turns one employee's contract and one month of attendance into a payslip.
/// </summary>
/// <remarks>
/// Pure calculation: no database, no clock, no file system, no framework. That is what makes every
/// rule here cheap to test and safe to reuse from an API, a console job or a browser demo.
/// </remarks>
public sealed class PayrollCalculator
{
    private readonly PayrollRules _rules;

    public PayrollCalculator(PayrollRules rules) =>
        _rules = rules ?? throw new ArgumentNullException(nameof(rules));

    public PayrollRules Rules => _rules;

    /// <summary>Basic salary divided by the contracted monthly hours.</summary>
    public decimal HourlyRate(decimal basicSalary) => basicSalary / _rules.StandardMonthlyHours;

    /// <summary>Basic salary divided by the contracted monthly days.</summary>
    public decimal DailyRate(decimal basicSalary) => basicSalary / _rules.StandardMonthlyDays;

    public Payslip Calculate(Employee employee, AttendanceSummary attendance)
    {
        ArgumentNullException.ThrowIfNull(employee);
        ArgumentNullException.ThrowIfNull(attendance);

        if (employee.BasicSalary <= 0m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(employee), employee.BasicSalary, "Basic salary must be greater than zero.");
        }

        if (attendance.OvertimeHours < 0m || attendance.UnpaidAbsenceDays < 0 || attendance.LateMinutes < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(attendance), "Attendance figures cannot be negative.");
        }

        var allowances = employee.HousingAllowance + employee.TransportAllowance;

        var overtimePay = Round(HourlyRate(employee.BasicSalary) * _rules.OvertimeMultiplier * attendance.OvertimeHours);
        var absenceDeduction = Round(DailyRate(employee.BasicSalary) * attendance.UnpaidAbsenceDays);
        var latenessDeduction = Round(HourlyRate(employee.BasicSalary) / 60m * attendance.LateMinutes);

        var grossPay = employee.BasicSalary + allowances + overtimePay - absenceDeduction - latenessDeduction;
        if (grossPay < 0m)
        {
            grossPay = 0m;
        }

        var insuranceBase = Math.Clamp(grossPay, _rules.InsuranceFloor, _rules.InsuranceCeiling);
        var employeeInsurance = Round(insuranceBase * _rules.EmployeeInsuranceRate);
        var employerInsurance = Round(insuranceBase * _rules.EmployerInsuranceRate);

        var monthlyTaxable = Math.Max(0m, grossPay - employeeInsurance);
        var incomeTax = Round(CalculateAnnualTax(monthlyTaxable * 12m) / 12m);
        var netPay = Round(grossPay - employeeInsurance - incomeTax);

        return new Payslip
        {
            EmployeeId = employee.Id,
            FullName = employee.FullName,
            Department = employee.Department,
            BasicSalary = employee.BasicSalary,
            Allowances = allowances,
            OvertimeHours = attendance.OvertimeHours,
            UnpaidAbsenceDays = attendance.UnpaidAbsenceDays,
            LateMinutes = attendance.LateMinutes,
            OvertimePay = overtimePay,
            AbsenceDeduction = absenceDeduction,
            LatenessDeduction = latenessDeduction,
            GrossPay = grossPay,
            EmployeeInsurance = employeeInsurance,
            EmployerInsurance = employerInsurance,
            IncomeTax = incomeTax,
            NetPay = netPay,
        };
    }

    /// <summary>
    /// Tax on a whole year of taxable income: exemption first, then each band in turn,
    /// charging the band's rate only on the part of income that falls inside it.
    /// </summary>
    public decimal CalculateAnnualTax(decimal annualTaxableIncome)
    {
        var taxable = annualTaxableIncome - _rules.PersonalAnnualExemption;
        if (taxable <= 0m)
        {
            return 0m;
        }

        var tax = 0m;
        var previousTop = 0m;

        foreach (var bracket in _rules.TaxBrackets)
        {
            if (taxable <= previousTop)
            {
                break;
            }

            var slice = Math.Min(taxable, bracket.UpToAnnual) - previousTop;
            if (slice > 0m)
            {
                tax += slice * bracket.Rate;
            }

            previousTop = bracket.UpToAnnual;
        }

        return Round(tax);
    }

    /// <summary>Money is rounded to piastres, half away from zero, at every step that produces money.</summary>
    private static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
