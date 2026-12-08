using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PayrollEngine.Application;
using PayrollEngine.Application.Export;
using PayrollEngine.Data;
using PayrollEngine.Domain;

var builder = WebApplication.CreateBuilder(args);

// One ruleset for the whole process. Swap this line to load rates from configuration or a table.
builder.Services.AddSingleton(new PayrollCalculator(PayrollRules.Illustrative));
builder.Services.AddSingleton<PayrollRunService>();

// Runs are stored in SQLite so the project runs with nothing installed. Point the connection
// string at SQL Server and the same schema and code apply.
var connectionString = builder.Configuration.GetConnectionString("Payroll")
    ?? $"Data Source={Path.Combine(builder.Environment.ContentRootPath, "payroll.db")}";

builder.Services.AddDbContext<PayrollDbContext>(options => options.UseSqlite(connectionString));
builder.Services.AddScoped<PayrollRunStore>();

// The browser demo is a separate origin, so it needs CORS to call this API.
builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
    policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();
app.UseCors();

// Create or upgrade the database on start, so a fresh clone runs with one command.
using (var scope = app.Services.CreateScope())
{
    scope.ServiceProvider.GetRequiredService<PayrollDbContext>().Database.Migrate();
}

app.MapGet("/", () => Results.Ok(new
{
    service = "PayrollEngine API",
    note = "All employees and attendance figures served here are fictional sample data.",
    endpoints = new[]
    {
        "GET    /api/health",
        "GET    /api/rules",
        "GET    /api/employees",
        "POST   /api/payroll/calculate       { employeeId, overtimeHours, unpaidAbsenceDays, lateMinutes }",
        "POST   /api/payroll/run             { period, attendanceCsv } - calculate without storing",
        "POST   /api/runs                    { period, attendanceCsv } - calculate and store the month",
        "GET    /api/runs                    stored runs, newest month first",
        "GET    /api/runs/{id}               one stored run with every payslip and the rules used",
        "GET    /api/runs/{id}/export.xlsx   the run as an Excel workbook",
        "GET    /api/runs/{id}/export.pdf    the run as a printable PDF",
        "DELETE /api/runs/{id}               remove a run, so the sample month can be re-run",
    },
}));

app.MapGet("/api/health", () => Results.Ok(new { status = "ok", utc = DateTimeOffset.UtcNow }));

app.MapGet("/api/rules", (PayrollCalculator calculator) => Results.Ok(calculator.Rules));

app.MapGet("/api/employees", () => Results.Ok(SampleData.Employees));

app.MapPost("/api/payroll/calculate", ([FromBody] CalculateRequest request, PayrollCalculator calculator) =>
{
    var employee = FindEmployee(request.EmployeeId);
    if (employee is null)
    {
        return Results.NotFound(new { error = $"No employee with id '{request.EmployeeId}'." });
    }

    try
    {
        var payslip = calculator.Calculate(
            employee,
            AttendanceSummary.Of(request.OvertimeHours, request.UnpaidAbsenceDays, request.LateMinutes));

        return Results.Ok(payslip);
    }
    catch (ArgumentOutOfRangeException exception)
    {
        return Results.BadRequest(new { error = exception.Message });
    }
});

// Stateless: calculates the month and hands it back without storing anything.
app.MapPost("/api/payroll/run", ([FromBody] RunRequest? request, PayrollRunService service) =>
{
    var resolved = Resolve(request, out var problem);
    if (problem is not null)
    {
        return problem;
    }

    return Results.Ok(service.Run(resolved.Period, SampleData.Employees, resolved.Attendance));
});

// Stored: calculates the month, saves it and returns the stored run.
app.MapPost("/api/runs", async (
    [FromBody] RunRequest? request,
    PayrollRunService service,
    PayrollCalculator calculator,
    PayrollRunStore store,
    CancellationToken cancellationToken) =>
{
    var resolved = Resolve(request, out var problem);
    if (problem is not null)
    {
        return problem;
    }

    var run = service.Run(resolved.Period, SampleData.Employees, resolved.Attendance);

    try
    {
        var stored = await store.SaveAsync(run, calculator.Rules, cancellationToken: cancellationToken);
        return Results.Created($"/api/runs/{stored.Id}", Detail(stored));
    }
    catch (PeriodAlreadyRunException exception)
    {
        return Results.Conflict(new { error = exception.Message, existingRunId = exception.ExistingRunId });
    }
});

app.MapGet("/api/runs", async (PayrollRunStore store, CancellationToken cancellationToken) =>
    Results.Ok(await store.ListAsync(cancellationToken)));

app.MapGet("/api/runs/{id:int}", async (int id, PayrollRunStore store, CancellationToken cancellationToken) =>
{
    var stored = await store.FindAsync(id, cancellationToken);
    return stored is null
        ? Results.NotFound(new { error = $"No payroll run with id {id}." })
        : Results.Ok(Detail(stored));
});

app.MapGet("/api/runs/{id:int}/export.xlsx", async (int id, PayrollRunStore store, CancellationToken cancellationToken) =>
{
    var stored = await store.FindAsync(id, cancellationToken);
    return stored is null
        ? Results.NotFound(new { error = $"No payroll run with id {id}." })
        : Results.File(
            PayrollXlsxWriter.Write(stored.Run),
            PayrollXlsxWriter.ContentType,
            PayrollXlsxWriter.FileName(stored.Run));
});

app.MapGet("/api/runs/{id:int}/export.pdf", async (int id, PayrollRunStore store, CancellationToken cancellationToken) =>
{
    var stored = await store.FindAsync(id, cancellationToken);
    return stored is null
        ? Results.NotFound(new { error = $"No payroll run with id {id}." })
        : Results.File(
            PayrollPdfWriter.Write(stored.Run),
            PayrollPdfWriter.ContentType,
            PayrollPdfWriter.FileName(stored.Run));
});

app.MapDelete("/api/runs/{id:int}", async (int id, PayrollRunStore store, CancellationToken cancellationToken) =>
    await store.DeleteAsync(id, cancellationToken)
        ? Results.NoContent()
        : Results.NotFound(new { error = $"No payroll run with id {id}." }));

app.Run();

/// <summary>
/// Works out which period and which attendance sheet a request means, or the error to return.
/// </summary>
static (string Period, IReadOnlyDictionary<string, AttendanceSummary> Attendance) Resolve(
    RunRequest? request, out IResult? problem)
{
    problem = null;

    var period = string.IsNullOrWhiteSpace(request?.Period) ? SampleData.Period : request!.Period!.Trim();

    if (period.Length != 7 || period[4] != '-' ||
        !int.TryParse(period[..4], out var year) || year < 2000 ||
        !int.TryParse(period[5..], out var month) || month is < 1 or > 12)
    {
        problem = Results.BadRequest(new { error = $"'{period}' is not a payroll period. Use the form 2026-12." });
        return default;
    }

    var attendance = SampleData.Attendance;

    if (!string.IsNullOrWhiteSpace(request?.AttendanceCsv))
    {
        var import = AttendanceCsvParser.Parse(request.AttendanceCsv);
        if (!import.IsValid)
        {
            problem = Results.BadRequest(new { errors = import.Errors });
            return default;
        }

        attendance = import.Attendance;
    }

    return (period, attendance);
}

static Employee? FindEmployee(string? id) => string.IsNullOrWhiteSpace(id)
    ? null
    : SampleData.Employees.FirstOrDefault(candidate =>
        string.Equals(candidate.Id, id, StringComparison.OrdinalIgnoreCase));

static object Detail(StoredPayrollRun stored) => new
{
    id = stored.Id,
    period = stored.Run.Period,
    createdAt = stored.CreatedAt,
    rules = stored.Rules,
    totals = new
    {
        headCount = stored.Run.HeadCount,
        grossPay = stored.Run.TotalGross,
        netPay = stored.Run.TotalNet,
        incomeTax = stored.Run.TotalIncomeTax,
        employeeInsurance = stored.Run.TotalEmployeeInsurance,
        employerInsurance = stored.Run.TotalEmployerInsurance,
        employerCost = stored.Run.TotalEmployerCost,
    },
    payslips = stored.Run.Payslips,
};

/// <summary>One payslip request: which employee, and what the attendance sheet says about them.</summary>
public sealed record CalculateRequest(
    string EmployeeId,
    decimal OvertimeHours = 0m,
    int UnpaidAbsenceDays = 0,
    int LateMinutes = 0);

/// <summary>A whole payroll run. Omit the CSV to use the sample attendance sheet.</summary>
public sealed record RunRequest(string? Period = null, string? AttendanceCsv = null);
