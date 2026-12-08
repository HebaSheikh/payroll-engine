using PayrollEngine.Domain;

namespace PayrollEngine.Application;

/// <summary>
/// Fictional staff used by the demo, the API and the tests.
/// </summary>
/// <remarks>
/// Every name, salary, department and attendance figure here is invented for this repository.
/// Nothing in this file comes from a real employer, a real client or a real person.
/// </remarks>
public static class SampleData
{
    public const string Period = "2026-12";

    public static IReadOnlyList<Employee> Employees { get; } = new List<Employee>
    {
        new()
        {
            Id = "EMP-001",
            FullName = "Nour Adel",
            JobTitle = "Payroll Accountant",
            Department = "Finance",
            BasicSalary = 14_000m,
            HousingAllowance = 2_100m,
            TransportAllowance = 900m,
        },
        new()
        {
            Id = "EMP-002",
            FullName = "Karim Fouad",
            JobTitle = "Recruitment Coordinator",
            Department = "People",
            BasicSalary = 9_500m,
            HousingAllowance = 1_425m,
            TransportAllowance = 700m,
        },
        new()
        {
            Id = "EMP-003",
            FullName = "Salma Hosny",
            JobTitle = "Operations Supervisor",
            Department = "Operations",
            BasicSalary = 18_000m,
            HousingAllowance = 2_700m,
            TransportAllowance = 1_000m,
        },
        new()
        {
            Id = "EMP-004",
            FullName = "Youssef Amin",
            JobTitle = "Junior Data Analyst",
            Department = "Analytics",
            BasicSalary = 7_200m,
            HousingAllowance = 1_080m,
            TransportAllowance = 600m,
        },
        new()
        {
            Id = "EMP-005",
            FullName = "Mariam Sami",
            JobTitle = "Customer Success Lead",
            Department = "Sales",
            BasicSalary = 21_000m,
            HousingAllowance = 3_150m,
            TransportAllowance = 1_200m,
        },
        new()
        {
            Id = "EMP-006",
            FullName = "Omar Tarek",
            JobTitle = "Warehouse Team Lead",
            Department = "Logistics",
            BasicSalary = 6_400m,
            HousingAllowance = 960m,
            TransportAllowance = 550m,
        },
    };

    /// <summary>The attendance sheet as it arrives from time-keeping, for the December run.</summary>
    public const string AttendanceCsv =
        """
        EmployeeId,OvertimeHours,UnpaidAbsenceDays,LateMinutes
        EMP-001,10,0,25
        EMP-002,6.5,1,60
        EMP-003,0,0,0
        EMP-004,14,2,15
        EMP-005,4,0,90
        EMP-006,22.5,0,120
        """;

    public static IReadOnlyDictionary<string, AttendanceSummary> Attendance { get; } =
        AttendanceCsvParser.Parse(AttendanceCsv).Attendance;
}
