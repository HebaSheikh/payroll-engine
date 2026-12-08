using Microsoft.EntityFrameworkCore;
using PayrollEngine.Data.Entities;

namespace PayrollEngine.Data;

/// <summary>
/// The database the API keeps its payroll runs in. SQLite by default so the project runs with
/// nothing installed; the schema is plain EF Core and moves to SQL Server by changing one line.
/// </summary>
public sealed class PayrollDbContext : DbContext
{
    public PayrollDbContext(DbContextOptions<PayrollDbContext> options) : base(options)
    {
    }

    public DbSet<PayrollRunEntity> Runs => Set<PayrollRunEntity>();

    public DbSet<PayslipEntity> Payslips => Set<PayslipEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var run = modelBuilder.Entity<PayrollRunEntity>();
        run.ToTable("PayrollRuns");
        run.HasKey(r => r.Id);
        run.Property(r => r.Period).HasMaxLength(7).IsRequired();
        run.Property(r => r.RulesJson).IsRequired();
        // A payroll month is closed once: the database itself refuses a second run of the same period.
        run.HasIndex(r => r.Period).IsUnique();
        run.HasMany(r => r.Payslips)
            .WithOne()
            .HasForeignKey(p => p.PayrollRunId)
            .OnDelete(DeleteBehavior.Cascade);

        var payslip = modelBuilder.Entity<PayslipEntity>();
        payslip.ToTable("Payslips");
        payslip.HasKey(p => p.Id);
        payslip.Property(p => p.EmployeeId).HasMaxLength(32).IsRequired();
        payslip.Property(p => p.FullName).HasMaxLength(120).IsRequired();
        payslip.Property(p => p.Department).HasMaxLength(60).IsRequired();
        payslip.HasIndex(p => new { p.PayrollRunId, p.EmployeeId }).IsUnique();

        payslip.Property(p => p.OvertimeHours).HasPrecision(6, 2);
        foreach (var money in new[]
                 {
                     nameof(PayslipEntity.BasicSalary), nameof(PayslipEntity.Allowances),
                     nameof(PayslipEntity.OvertimePay), nameof(PayslipEntity.AbsenceDeduction),
                     nameof(PayslipEntity.LatenessDeduction), nameof(PayslipEntity.GrossPay),
                     nameof(PayslipEntity.EmployeeInsurance), nameof(PayslipEntity.EmployerInsurance),
                     nameof(PayslipEntity.IncomeTax), nameof(PayslipEntity.NetPay),
                 })
        {
            payslip.Property(money).HasPrecision(18, 2);
        }
    }
}
