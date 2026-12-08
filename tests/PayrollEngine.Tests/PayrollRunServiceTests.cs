using PayrollEngine.Application;
using PayrollEngine.Domain;

namespace PayrollEngine.Tests;

public sealed class PayrollRunServiceTests
{
    private readonly PayrollRunService _service = new(new PayrollCalculator(PayrollRules.Illustrative));

    [Fact]
    public void A_run_pays_every_employee_on_the_roster()
    {
        var run = _service.Run(SampleData.Period, SampleData.Employees, SampleData.Attendance);

        Assert.Equal(SampleData.Employees.Count, run.HeadCount);
        Assert.All(run.Payslips, slip => Assert.True(slip.NetPay > 0m));
    }

    [Fact]
    public void Employees_missing_from_the_attendance_sheet_are_paid_a_quiet_month()
    {
        var run = _service.Run(SampleData.Period, SampleData.Employees);

        Assert.All(run.Payslips, slip =>
        {
            Assert.Equal(0m, slip.OvertimePay);
            Assert.Equal(0m, slip.AbsenceDeduction);
            Assert.Equal(0m, slip.LatenessDeduction);
        });
    }

    [Fact]
    public void Totals_are_the_sum_of_the_payslips()
    {
        var run = _service.Run(SampleData.Period, SampleData.Employees, SampleData.Attendance);

        Assert.Equal(run.Payslips.Sum(p => p.NetPay), run.TotalNet);
        Assert.Equal(run.Payslips.Sum(p => p.GrossPay) + run.TotalEmployerInsurance, run.TotalEmployerCost);
        Assert.True(run.TotalNet < run.TotalGross);
    }

    [Fact]
    public void A_period_is_required()
    {
        Assert.Throws<ArgumentException>(() => _service.Run(" ", SampleData.Employees));
    }
}
