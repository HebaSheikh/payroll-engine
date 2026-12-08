using PayrollEngine.Domain;

namespace PayrollEngine.Tests;

/// <summary>
/// The rules that decide what someone is paid. Each test states a rule in one sentence so a
/// payroll accountant can read it without reading the code.
/// </summary>
public sealed class PayrollCalculatorTests
{
    private readonly PayrollCalculator _calculator = new(PayrollRules.Illustrative);

    private static Employee Employee(decimal basic, decimal housing = 0m, decimal transport = 0m) => new()
    {
        Id = "EMP-T1",
        FullName = "Test Employee",
        JobTitle = "Tester",
        Department = "Quality",
        BasicSalary = basic,
        HousingAllowance = housing,
        TransportAllowance = transport,
    };

    [Fact]
    public void A_quiet_month_pays_basic_plus_allowances_minus_insurance_and_tax()
    {
        var payslip = _calculator.Calculate(Employee(10_000m, 2_000m, 500m), AttendanceSummary.None);

        Assert.Equal(12_500m, payslip.GrossPay);
        Assert.Equal(1_375.00m, payslip.EmployeeInsurance);
        Assert.Equal(1_037.50m, payslip.IncomeTax);
        Assert.Equal(10_087.50m, payslip.NetPay);
    }

    [Fact]
    public void Net_pay_is_always_gross_minus_the_two_deductions()
    {
        var payslip = _calculator.Calculate(Employee(14_000m, 2_100m, 900m), AttendanceSummary.Of(10m, 1, 45));

        Assert.Equal(payslip.GrossPay - payslip.EmployeeInsurance - payslip.IncomeTax, payslip.NetPay);
    }

    [Fact]
    public void Overtime_is_paid_at_the_hourly_rate_times_the_multiplier()
    {
        var payslip = _calculator.Calculate(Employee(12_000m), AttendanceSummary.Of(overtimeHours: 10m));

        // 12,000 / 208 hours = 57.6923 per hour, times 1.5, times 10 hours.
        Assert.Equal(865.38m, payslip.OvertimePay);
    }

    [Fact]
    public void An_unpaid_absence_day_costs_one_thirtieth_of_basic_salary()
    {
        var payslip = _calculator.Calculate(Employee(9_000m), AttendanceSummary.Of(unpaidAbsenceDays: 2));

        Assert.Equal(600.00m, payslip.AbsenceDeduction);
    }

    [Fact]
    public void Late_minutes_are_deducted_at_the_minute_rate()
    {
        var payslip = _calculator.Calculate(Employee(12_000m), AttendanceSummary.Of(lateMinutes: 90));

        // 57.6923 per hour / 60 = 0.9615 per minute, times 90.
        Assert.Equal(86.54m, payslip.LatenessDeduction);
    }

    [Fact]
    public void Social_insurance_is_capped_at_the_ceiling()
    {
        var payslip = _calculator.Calculate(Employee(30_000m), AttendanceSummary.None);

        // Gross is 30,000 but only the 12,600 ceiling is insured: 12,600 x 11%.
        Assert.Equal(1_386.00m, payslip.EmployeeInsurance);
    }

    [Fact]
    public void Social_insurance_is_charged_on_the_floor_even_below_it()
    {
        var payslip = _calculator.Calculate(Employee(1_000m), AttendanceSummary.None);

        // Gross is 1,000 but the floor is 2,000: 2,000 x 11%.
        Assert.Equal(220.00m, payslip.EmployeeInsurance);
    }

    [Fact]
    public void The_employer_share_is_a_cost_on_top_and_never_deducted_from_pay()
    {
        var payslip = _calculator.Calculate(Employee(10_000m), AttendanceSummary.None);

        Assert.Equal(payslip.GrossPay + payslip.EmployerInsurance, payslip.EmployerCost);
        Assert.Equal(payslip.GrossPay - payslip.EmployeeInsurance - payslip.IncomeTax, payslip.NetPay);
    }

    [Fact]
    public void Income_below_the_annual_exemption_is_not_taxed()
    {
        Assert.Equal(0m, _calculator.CalculateAnnualTax(60_000m));
        Assert.Equal(0m, _calculator.CalculateAnnualTax(10_000m));
    }

    [Fact]
    public void Only_the_part_inside_a_band_is_charged_at_that_bands_rate()
    {
        // 60,000 is fully exempt. The next 1,000 falls in the 10% band.
        Assert.Equal(100.00m, _calculator.CalculateAnnualTax(61_000m));
    }

    [Fact]
    public void Tax_rises_with_income_and_never_falls()
    {
        var previous = 0m;

        for (var annual = 60_000m; annual <= 900_000m; annual += 5_000m)
        {
            var tax = _calculator.CalculateAnnualTax(annual);
            Assert.True(tax >= previous, $"Tax fell at {annual}: {tax} < {previous}");
            previous = tax;
        }
    }

    [Fact]
    public void Different_rules_produce_different_pay_without_touching_the_calculator()
    {
        var noInsurance = new PayrollCalculator(PayrollRules.Illustrative with { EmployeeInsuranceRate = 0m });
        var employee = Employee(10_000m);

        Assert.Equal(0m, noInsurance.Calculate(employee, AttendanceSummary.None).EmployeeInsurance);
        Assert.True(_calculator.Calculate(employee, AttendanceSummary.None).EmployeeInsurance > 0m);
    }

    [Fact]
    public void A_basic_salary_of_zero_is_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            _calculator.Calculate(Employee(0m), AttendanceSummary.None));
    }

    [Fact]
    public void Negative_attendance_is_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            _calculator.Calculate(Employee(10_000m), AttendanceSummary.Of(overtimeHours: -1m)));
    }
}
