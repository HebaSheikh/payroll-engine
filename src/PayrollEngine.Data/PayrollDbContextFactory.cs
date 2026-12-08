using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace PayrollEngine.Data;

/// <summary>
/// Lets the EF Core command line tools build the model without starting the API:
/// <c>dotnet ef migrations add Name --project src/PayrollEngine.Data</c>.
/// </summary>
/// <remarks>
/// The connection string is only used to choose the provider; creating a migration never opens
/// the database, so no file is created.
/// </remarks>
public sealed class PayrollDbContextFactory : IDesignTimeDbContextFactory<PayrollDbContext>
{
    public PayrollDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<PayrollDbContext>()
            .UseSqlite("Data Source=design-time.db")
            .Options;

        return new PayrollDbContext(options);
    }
}
