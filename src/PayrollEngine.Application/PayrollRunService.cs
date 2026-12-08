using PayrollEngine.Domain;

namespace PayrollEngine.Application;

/// <summary>
/// Runs a payroll period for a roster: pair every employee with their attendance, calculate,
/// and return the run with its totals.
/// </summary>
public sealed class PayrollRunService
{
    private readonly PayrollCalculator _calculator;

    public PayrollRunService(PayrollCalculator calculator) =>
        _calculator = calculator ?? throw new ArgumentNullException(nameof(calculator));

    public PayrollRun Run(
        string period,
        IEnumerable<Employee> employees,
        IReadOnlyDictionary<string, AttendanceSummary>? attendance = null)
    {
        ArgumentNullException.ThrowIfNull(employees);

        if (string.IsNullOrWhiteSpace(period))
        {
            throw new ArgumentException("A payroll period is required, for example \"2026-12\".", nameof(period));
        }

        var slips = new List<Payslip>();

        foreach (var employee in employees)
        {
            var summary = attendance is not null && attendance.TryGetValue(employee.Id, out var found)
                ? found
                : AttendanceSummary.None;

            slips.Add(_calculator.Calculate(employee, summary));
        }

        return new PayrollRun(period, slips);
    }
}
