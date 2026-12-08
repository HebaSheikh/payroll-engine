using Microsoft.EntityFrameworkCore;
using PayrollEngine.Application;
using PayrollEngine.Data;
using PayrollEngine.Domain;

namespace PayrollEngine.Tests;

/// <summary>
/// The stored payroll: what goes into the database, what comes back out, and the rules the
/// database itself enforces. Each test gets its own SQLite file and runs the real migration,
/// so a broken migration fails here rather than on someone's machine.
/// </summary>
public sealed class PayrollPersistenceTests : IDisposable
{
    private readonly string _databasePath;
    private readonly PayrollDbContext _db;
    private readonly PayrollRunStore _store;
    private readonly PayrollRunService _runs;
    private readonly PayrollCalculator _calculator;

    public PayrollPersistenceTests()
    {
        _databasePath = Path.Combine(Path.GetTempPath(), $"payroll-test-{Guid.NewGuid():N}.db");

        _db = new PayrollDbContext(new DbContextOptionsBuilder<PayrollDbContext>()
            .UseSqlite($"Data Source={_databasePath}")
            .Options);

        _db.Database.Migrate();

        _store = new PayrollRunStore(_db);
        _calculator = new PayrollCalculator(PayrollRules.Illustrative);
        _runs = new PayrollRunService(_calculator);
    }

    public void Dispose()
    {
        _db.Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (File.Exists(_databasePath))
        {
            File.Delete(_databasePath);
        }
    }

    private PayrollRun SampleRun(string period = SampleData.Period) =>
        _runs.Run(period, SampleData.Employees, SampleData.Attendance);

    [Fact]
    public async Task A_stored_run_comes_back_with_every_payslip_and_the_same_figures()
    {
        var run = SampleRun();

        var stored = await _store.SaveAsync(run, _calculator.Rules);
        var found = await _store.FindAsync(stored.Id);

        Assert.NotNull(found);
        Assert.Equal(SampleData.Period, found!.Run.Period);
        Assert.Equal(run.HeadCount, found.Run.HeadCount);
        Assert.Equal(run.TotalNet, found.Run.TotalNet);
        Assert.Equal(run.TotalEmployerCost, found.Run.TotalEmployerCost);

        foreach (var payslip in run.Payslips)
        {
            var reloaded = found.Run.Payslips.Single(p => p.EmployeeId == payslip.EmployeeId);
            Assert.Equal(payslip.GrossPay, reloaded.GrossPay);
            Assert.Equal(payslip.IncomeTax, reloaded.IncomeTax);
            Assert.Equal(payslip.NetPay, reloaded.NetPay);
        }
    }

    [Fact]
    public async Task A_stored_payslip_keeps_the_attendance_it_was_worked_out_from()
    {
        var run = SampleRun();
        var stored = await _store.SaveAsync(run, _calculator.Rules);

        var found = await _store.FindAsync(stored.Id);
        var karim = found!.Run.Payslips.Single(p => p.EmployeeId == "EMP-002");

        Assert.Equal(6.5m, karim.OvertimeHours);
        Assert.Equal(1, karim.UnpaidAbsenceDays);
        Assert.Equal(60, karim.LateMinutes);
    }

    [Fact]
    public async Task A_month_is_never_run_twice()
    {
        var run = SampleRun();
        var first = await _store.SaveAsync(run, _calculator.Rules);

        var refusal = await Assert.ThrowsAsync<PeriodAlreadyRunException>(
            () => _store.SaveAsync(run, _calculator.Rules));

        Assert.Equal(SampleData.Period, refusal.Period);
        Assert.Equal(first.Id, refusal.ExistingRunId);
        Assert.Contains("already run", refusal.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task The_rules_in_force_are_stored_with_the_run()
    {
        var rules = PayrollRules.Illustrative with { InsuranceCeiling = 15_000m, OvertimeMultiplier = 2m };

        var stored = await _store.SaveAsync(SampleRun(), rules);
        var found = await _store.FindAsync(stored.Id);

        Assert.Equal(15_000m, found!.Rules.InsuranceCeiling);
        Assert.Equal(2m, found.Rules.OvertimeMultiplier);
        Assert.Equal(rules.TaxBrackets.Count, found.Rules.TaxBrackets.Count);
    }

    [Fact]
    public async Task The_list_shows_the_newest_month_first_with_its_totals()
    {
        var november = _runs.Run("2026-11", SampleData.Employees, SampleData.Attendance);
        var december = SampleRun();

        await _store.SaveAsync(november, _calculator.Rules);
        await _store.SaveAsync(december, _calculator.Rules);

        var list = await _store.ListAsync();

        Assert.Equal(2, list.Count);
        Assert.Equal("2026-12", list[0].Period);
        Assert.Equal("2026-11", list[1].Period);
        Assert.Equal(december.HeadCount, list[0].HeadCount);
        Assert.Equal(december.TotalNet, list[0].TotalNet);
        Assert.Equal(december.TotalEmployerCost, list[0].TotalEmployerCost);
    }

    [Fact]
    public async Task Deleting_a_run_lets_the_month_be_run_again()
    {
        var stored = await _store.SaveAsync(SampleRun(), _calculator.Rules);

        Assert.True(await _store.DeleteAsync(stored.Id));
        Assert.Null(await _store.FindAsync(stored.Id));

        var rerun = await _store.SaveAsync(SampleRun(), _calculator.Rules);
        Assert.True(rerun.Id > stored.Id);
    }

    [Fact]
    public async Task Finding_a_run_that_does_not_exist_returns_nothing()
    {
        Assert.Null(await _store.FindAsync(9_999));
        Assert.False(await _store.DeleteAsync(9_999));
    }

    [Fact]
    public void A_ruleset_survives_being_stored_as_json()
    {
        var rules = PayrollRules.Illustrative;

        var restored = PayrollRulesJson.Deserialize(PayrollRulesJson.Serialize(rules));

        Assert.Equal(rules.EmployeeInsuranceRate, restored.EmployeeInsuranceRate);
        Assert.Equal(rules.EmployerInsuranceRate, restored.EmployerInsuranceRate);
        Assert.Equal(rules.InsuranceFloor, restored.InsuranceFloor);
        Assert.Equal(rules.InsuranceCeiling, restored.InsuranceCeiling);
        Assert.Equal(rules.PersonalAnnualExemption, restored.PersonalAnnualExemption);
        Assert.Equal(rules.StandardMonthlyHours, restored.StandardMonthlyHours);
        Assert.Equal(rules.TaxBrackets.Count, restored.TaxBrackets.Count);
        Assert.Equal(rules.TaxBrackets[^1].UpToAnnual, restored.TaxBrackets[^1].UpToAnnual);
    }
}
