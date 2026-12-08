namespace PayrollEngine.Domain;

/// <summary>
/// One employee's attendance for one month, as read from the attendance sheet.
/// </summary>
public sealed record AttendanceSummary
{
    /// <summary>A month with nothing to adjust: no overtime, no unpaid absence, no lateness.</summary>
    public static AttendanceSummary None { get; } = new();

    public decimal OvertimeHours { get; init; }

    public int UnpaidAbsenceDays { get; init; }

    public int LateMinutes { get; init; }

    public static AttendanceSummary Of(decimal overtimeHours = 0m, int unpaidAbsenceDays = 0, int lateMinutes = 0) =>
        new()
        {
            OvertimeHours = overtimeHours,
            UnpaidAbsenceDays = unpaidAbsenceDays,
            LateMinutes = lateMinutes,
        };
}
