using Microsoft.EntityFrameworkCore;
using PayrollEngine.Application;
using PayrollEngine.Data.Entities;
using PayrollEngine.Domain;

namespace PayrollEngine.Data;

/// <summary>A stored run, handed back with the rules that produced it.</summary>
public sealed record StoredPayrollRun(
    int Id,
    DateTimeOffset CreatedAt,
    PayrollRules Rules,
    PayrollRun Run);

/// <summary>One line of the run list: enough for a screen without loading every payslip.</summary>
public sealed record PayrollRunSummary(
    int Id,
    string Period,
    DateTimeOffset CreatedAt,
    int HeadCount,
    decimal TotalGross,
    decimal TotalNet,
    decimal TotalEmployerCost);

/// <summary>Thrown when a period has already been run: a closed month is not overwritten.</summary>
public sealed class PeriodAlreadyRunException : Exception
{
    public PeriodAlreadyRunException(string period, int existingRunId)
        : base($"Payroll for {period} was already run (run {existingRunId}). A closed month is not run twice.")
    {
        Period = period;
        ExistingRunId = existingRunId;
    }

    public string Period { get; }

    public int ExistingRunId { get; }
}

/// <summary>
/// Reads and writes payroll runs. It stores the run it is given and never recalculates a stored
/// one: what was paid stays what was paid.
/// </summary>
public sealed class PayrollRunStore
{
    private readonly PayrollDbContext _db;

    public PayrollRunStore(PayrollDbContext db) =>
        _db = db ?? throw new ArgumentNullException(nameof(db));

    /// <summary>
    /// Stores a run and returns it with its new id. A period that has already been stored is
    /// refused with <see cref="PeriodAlreadyRunException"/>.
    /// </summary>
    public async Task<StoredPayrollRun> SaveAsync(
        PayrollRun run,
        PayrollRules rules,
        DateTimeOffset? createdAt = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(rules);

        var existing = await _db.Runs
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Period == run.Period, cancellationToken);

        if (existing is not null)
        {
            throw new PeriodAlreadyRunException(run.Period, existing.Id);
        }

        var entity = new PayrollRunEntity
        {
            Period = run.Period,
            CreatedAt = createdAt ?? DateTimeOffset.UtcNow,
            RulesJson = PayrollRulesJson.Serialize(rules),
            Payslips = run.Payslips.Select(ToEntity).ToList(),
        };

        _db.Runs.Add(entity);
        await _db.SaveChangesAsync(cancellationToken);

        return new StoredPayrollRun(entity.Id, entity.CreatedAt, rules, run);
    }

    /// <summary>Every stored run, newest first, without the payslips.</summary>
    public async Task<IReadOnlyList<PayrollRunSummary>> ListAsync(CancellationToken cancellationToken = default)
    {
        var rows = await _db.Runs
            .AsNoTracking()
            .Include(r => r.Payslips)
            .OrderByDescending(r => r.Period)
            .ToListAsync(cancellationToken);

        return rows
            .Select(r => new PayrollRunSummary(
                r.Id,
                r.Period,
                r.CreatedAt,
                r.Payslips.Count,
                r.Payslips.Sum(p => p.GrossPay),
                r.Payslips.Sum(p => p.NetPay),
                r.Payslips.Sum(p => p.GrossPay + p.EmployerInsurance)))
            .ToList();
    }

    /// <summary>One stored run with every payslip, or null when there is no such run.</summary>
    public async Task<StoredPayrollRun?> FindAsync(int id, CancellationToken cancellationToken = default)
    {
        var entity = await _db.Runs
            .AsNoTracking()
            .Include(r => r.Payslips)
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

        if (entity is null)
        {
            return null;
        }

        var slips = entity.Payslips
            .OrderBy(p => p.EmployeeId, StringComparer.Ordinal)
            .Select(ToPayslip)
            .ToList();

        return new StoredPayrollRun(
            entity.Id,
            entity.CreatedAt,
            PayrollRulesJson.Deserialize(entity.RulesJson),
            new PayrollRun(entity.Period, slips));
    }

    /// <summary>
    /// Removes a run. A real payroll system keeps a closed month forever; this exists so the
    /// sample month can be run again from a clean state.
    /// </summary>
    public async Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        var entity = await _db.Runs.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (entity is null)
        {
            return false;
        }

        _db.Runs.Remove(entity);
        await _db.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static PayslipEntity ToEntity(Payslip payslip) => new()
    {
        EmployeeId = payslip.EmployeeId,
        FullName = payslip.FullName,
        Department = payslip.Department,
        OvertimeHours = payslip.OvertimeHours,
        UnpaidAbsenceDays = payslip.UnpaidAbsenceDays,
        LateMinutes = payslip.LateMinutes,
        BasicSalary = payslip.BasicSalary,
        Allowances = payslip.Allowances,
        OvertimePay = payslip.OvertimePay,
        AbsenceDeduction = payslip.AbsenceDeduction,
        LatenessDeduction = payslip.LatenessDeduction,
        GrossPay = payslip.GrossPay,
        EmployeeInsurance = payslip.EmployeeInsurance,
        EmployerInsurance = payslip.EmployerInsurance,
        IncomeTax = payslip.IncomeTax,
        NetPay = payslip.NetPay,
    };

    private static Payslip ToPayslip(PayslipEntity entity) => new()
    {
        EmployeeId = entity.EmployeeId,
        FullName = entity.FullName,
        Department = entity.Department,
        OvertimeHours = entity.OvertimeHours,
        UnpaidAbsenceDays = entity.UnpaidAbsenceDays,
        LateMinutes = entity.LateMinutes,
        BasicSalary = entity.BasicSalary,
        Allowances = entity.Allowances,
        OvertimePay = entity.OvertimePay,
        AbsenceDeduction = entity.AbsenceDeduction,
        LatenessDeduction = entity.LatenessDeduction,
        GrossPay = entity.GrossPay,
        EmployeeInsurance = entity.EmployeeInsurance,
        EmployerInsurance = entity.EmployerInsurance,
        IncomeTax = entity.IncomeTax,
        NetPay = entity.NetPay,
    };
}
