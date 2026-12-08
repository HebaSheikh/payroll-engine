using System.Globalization;
using PayrollEngine.Domain;

namespace PayrollEngine.Application;

/// <summary>The attendance rows that could be read, plus a plain-English reason for every row that could not.</summary>
public sealed record AttendanceImport(
    IReadOnlyDictionary<string, AttendanceSummary> Attendance,
    IReadOnlyList<string> Errors)
{
    public bool IsValid => Errors.Count == 0;
}

/// <summary>
/// Reads the monthly attendance sheet exported by the time-keeping system.
/// The shape is fixed and small, so it is parsed by hand rather than with a CSV library:
/// </summary>
/// <code>
/// EmployeeId,OvertimeHours,UnpaidAbsenceDays,LateMinutes
/// EMP-001,12.5,1,45
/// </code>
public static class AttendanceCsvParser
{
    public const string ExpectedHeader = "EmployeeId,OvertimeHours,UnpaidAbsenceDays,LateMinutes";

    public static AttendanceImport Parse(string csv)
    {
        var attendance = new Dictionary<string, AttendanceSummary>(StringComparer.OrdinalIgnoreCase);
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(csv))
        {
            errors.Add("The attendance sheet is empty.");
            return new AttendanceImport(attendance, errors);
        }

        var lines = csv
            .Replace("\r\n", "\n")
            .Replace('\r', '\n')
            .Split('\n')
            .Where(line => !string.IsNullOrWhiteSpace(line))
            .ToList();

        if (!string.Equals(lines[0].Trim(), ExpectedHeader, StringComparison.OrdinalIgnoreCase))
        {
            errors.Add($"The first line must be the header \"{ExpectedHeader}\".");
            return new AttendanceImport(attendance, errors);
        }

        for (var index = 1; index < lines.Count; index++)
        {
            var lineNumber = index + 1;
            var cells = lines[index].Split(',');

            if (cells.Length != 4)
            {
                errors.Add($"Line {lineNumber}: expected 4 values, found {cells.Length}.");
                continue;
            }

            var employeeId = cells[0].Trim();
            if (employeeId.Length == 0)
            {
                errors.Add($"Line {lineNumber}: the employee id is missing.");
                continue;
            }

            if (!TryReadDecimal(cells[1], out var overtimeHours) ||
                !TryReadInt(cells[2], out var unpaidAbsenceDays) ||
                !TryReadInt(cells[3], out var lateMinutes))
            {
                errors.Add($"Line {lineNumber}: hours, absence days and late minutes must all be numbers.");
                continue;
            }

            if (overtimeHours < 0m || unpaidAbsenceDays < 0 || lateMinutes < 0)
            {
                errors.Add($"Line {lineNumber}: attendance figures cannot be negative.");
                continue;
            }

            attendance[employeeId] = AttendanceSummary.Of(overtimeHours, unpaidAbsenceDays, lateMinutes);
        }

        return new AttendanceImport(attendance, errors);
    }

    private static bool TryReadDecimal(string value, out decimal result) =>
        decimal.TryParse(value.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out result);

    private static bool TryReadInt(string value, out int result) =>
        int.TryParse(value.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out result);
}
