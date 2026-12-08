using PayrollEngine.Application;

namespace PayrollEngine.Tests;

public sealed class AttendanceCsvParserTests
{
    [Fact]
    public void Reads_one_row_per_employee()
    {
        var result = AttendanceCsvParser.Parse(
            """
            EmployeeId,OvertimeHours,UnpaidAbsenceDays,LateMinutes
            EMP-001,12.5,1,45
            EMP-002,0,0,0
            """);

        Assert.True(result.IsValid);
        Assert.Equal(2, result.Attendance.Count);
        Assert.Equal(12.5m, result.Attendance["EMP-001"].OvertimeHours);
        Assert.Equal(1, result.Attendance["EMP-001"].UnpaidAbsenceDays);
        Assert.Equal(45, result.Attendance["EMP-001"].LateMinutes);
    }

    [Fact]
    public void A_wrong_header_stops_the_import()
    {
        var result = AttendanceCsvParser.Parse("Name,Hours\nEMP-001,10");

        Assert.False(result.IsValid);
        Assert.Empty(result.Attendance);
    }

    [Fact]
    public void A_bad_row_is_reported_and_the_rest_still_load()
    {
        var result = AttendanceCsvParser.Parse(
            """
            EmployeeId,OvertimeHours,UnpaidAbsenceDays,LateMinutes
            EMP-001,10,0,0
            EMP-002,many,0,0
            EMP-003,5,0,0
            """);

        Assert.False(result.IsValid);
        Assert.Single(result.Errors);
        Assert.Equal(2, result.Attendance.Count);
    }

    [Fact]
    public void Negative_values_are_rejected()
    {
        var result = AttendanceCsvParser.Parse(
            """
            EmployeeId,OvertimeHours,UnpaidAbsenceDays,LateMinutes
            EMP-001,-4,0,0
            """);

        Assert.False(result.IsValid);
        Assert.Empty(result.Attendance);
    }

    [Fact]
    public void The_sample_sheet_used_by_the_demo_is_valid()
    {
        var result = AttendanceCsvParser.Parse(SampleData.AttendanceCsv);

        Assert.True(result.IsValid);
        Assert.Equal(SampleData.Employees.Count, result.Attendance.Count);
    }
}
