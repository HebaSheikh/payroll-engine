using System.Globalization;
using System.IO.Compression;
using System.Text;

namespace PayrollEngine.Application.Export;

/// <summary>
/// Writes a payroll run as a real .xlsx workbook: one sheet, a header row, a row per payslip and
/// a totals row, with money cells formatted as numbers rather than text.
/// </summary>
/// <remarks>
/// The file is assembled from the Open XML parts directly, so the engine needs no spreadsheet
/// library and the same code runs inside the browser demo. Excel, LibreOffice, Numbers and
/// Google Sheets all open the result.
/// </remarks>
public static class PayrollXlsxWriter
{
    public const string ContentType =
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    private static readonly (string Header, double Width)[] Columns =
    {
        ("Employee ID", 13),
        ("Employee", 22),
        ("Department", 15),
        ("Basic salary", 13),
        ("Allowances", 12),
        ("Overtime hours", 10),
        ("Overtime pay", 12),
        ("Unpaid days", 10),
        ("Absence deduction", 13),
        ("Late minutes", 10),
        ("Lateness deduction", 13),
        ("Gross pay", 13),
        ("Employee insurance", 13),
        ("Income tax", 12),
        ("Net pay", 13),
        ("Employer insurance", 13),
        ("Employer cost", 13),
    };

    /// <summary>Suggested file name for a run, for example "payroll-2026-12.xlsx".</summary>
    public static string FileName(PayrollRun run)
    {
        ArgumentNullException.ThrowIfNull(run);
        return $"payroll-{run.Period}.xlsx";
    }

    /// <summary>The workbook as bytes, ready to write to a file or send over HTTP.</summary>
    public static byte[] Write(PayrollRun run)
    {
        ArgumentNullException.ThrowIfNull(run);

        using var buffer = new MemoryStream();

        using (var package = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            Add(package, "[Content_Types].xml", ContentTypes);
            Add(package, "_rels/.rels", PackageRelationships);
            Add(package, "xl/workbook.xml", Workbook(run.Period));
            Add(package, "xl/_rels/workbook.xml.rels", WorkbookRelationships);
            Add(package, "xl/styles.xml", Styles);
            Add(package, "xl/worksheets/sheet1.xml", Worksheet(run));
        }

        return buffer.ToArray();
    }

    private static string Worksheet(PayrollRun run)
    {
        var xml = new StringBuilder();
        xml.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
        xml.Append("<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">");

        var lastColumn = ColumnName(Columns.Length);
        xml.Append($"<dimension ref=\"A1:{lastColumn}{run.Payslips.Count + 2}\"/>");

        xml.Append("<sheetViews><sheetView workbookViewId=\"0\" tabSelected=\"1\">");
        xml.Append("<pane ySplit=\"1\" topLeftCell=\"A2\" activePane=\"bottomLeft\" state=\"frozen\"/>");
        xml.Append("</sheetView></sheetViews>");

        xml.Append("<cols>");
        for (var index = 0; index < Columns.Length; index++)
        {
            xml.Append($"<col min=\"{index + 1}\" max=\"{index + 1}\" " +
                       $"width=\"{Columns[index].Width.ToString("0.##", CultureInfo.InvariantCulture)}\" customWidth=\"1\"/>");
        }
        xml.Append("</cols>");

        xml.Append("<sheetData>");

        // Header row.
        xml.Append("<row r=\"1\" ht=\"18\" customHeight=\"1\">");
        for (var index = 0; index < Columns.Length; index++)
        {
            xml.Append(TextCell(1, index + 1, Columns[index].Header, bold: true));
        }
        xml.Append("</row>");

        // One row per payslip.
        var row = 2;
        foreach (var payslip in run.Payslips)
        {
            xml.Append($"<row r=\"{row}\">");
            xml.Append(TextCell(row, 1, payslip.EmployeeId));
            xml.Append(TextCell(row, 2, payslip.FullName));
            xml.Append(TextCell(row, 3, payslip.Department));
            xml.Append(MoneyCell(row, 4, payslip.BasicSalary));
            xml.Append(MoneyCell(row, 5, payslip.Allowances));
            xml.Append(NumberCell(row, 6, payslip.OvertimeHours));
            xml.Append(MoneyCell(row, 7, payslip.OvertimePay));
            xml.Append(NumberCell(row, 8, payslip.UnpaidAbsenceDays));
            xml.Append(MoneyCell(row, 9, payslip.AbsenceDeduction));
            xml.Append(NumberCell(row, 10, payslip.LateMinutes));
            xml.Append(MoneyCell(row, 11, payslip.LatenessDeduction));
            xml.Append(MoneyCell(row, 12, payslip.GrossPay));
            xml.Append(MoneyCell(row, 13, payslip.EmployeeInsurance));
            xml.Append(MoneyCell(row, 14, payslip.IncomeTax));
            xml.Append(MoneyCell(row, 15, payslip.NetPay));
            xml.Append(MoneyCell(row, 16, payslip.EmployerInsurance));
            xml.Append(MoneyCell(row, 17, payslip.GrossPay + payslip.EmployerInsurance));
            xml.Append("</row>");
            row++;
        }

        // Totals row: what finance posts for the month.
        xml.Append($"<row r=\"{row}\">");
        xml.Append(TextCell(row, 1, "Total", bold: true));
        xml.Append(TextCell(row, 2, $"{run.HeadCount} employees", bold: true));
        xml.Append(TextCell(row, 3, run.Period, bold: true));
        xml.Append(MoneyCell(row, 4, run.Payslips.Sum(p => p.BasicSalary), bold: true));
        xml.Append(MoneyCell(row, 5, run.Payslips.Sum(p => p.Allowances), bold: true));
        xml.Append(NumberCell(row, 6, run.Payslips.Sum(p => p.OvertimeHours), bold: true));
        xml.Append(MoneyCell(row, 7, run.Payslips.Sum(p => p.OvertimePay), bold: true));
        xml.Append(NumberCell(row, 8, run.Payslips.Sum(p => p.UnpaidAbsenceDays), bold: true));
        xml.Append(MoneyCell(row, 9, run.Payslips.Sum(p => p.AbsenceDeduction), bold: true));
        xml.Append(NumberCell(row, 10, run.Payslips.Sum(p => p.LateMinutes), bold: true));
        xml.Append(MoneyCell(row, 11, run.Payslips.Sum(p => p.LatenessDeduction), bold: true));
        xml.Append(MoneyCell(row, 12, run.TotalGross, bold: true));
        xml.Append(MoneyCell(row, 13, run.TotalEmployeeInsurance, bold: true));
        xml.Append(MoneyCell(row, 14, run.TotalIncomeTax, bold: true));
        xml.Append(MoneyCell(row, 15, run.TotalNet, bold: true));
        xml.Append(MoneyCell(row, 16, run.TotalEmployerInsurance, bold: true));
        xml.Append(MoneyCell(row, 17, run.TotalEmployerCost, bold: true));
        xml.Append("</row>");

        xml.Append("</sheetData>");
        xml.Append($"<autoFilter ref=\"A1:{lastColumn}{run.Payslips.Count + 1}\"/>");
        xml.Append("</worksheet>");
        return xml.ToString();
    }

    private static string TextCell(int row, int column, string text, bool bold = false)
    {
        var style = bold ? " s=\"1\"" : string.Empty;
        return $"<c r=\"{ColumnName(column)}{row}\" t=\"inlineStr\"{style}>" +
               $"<is><t xml:space=\"preserve\">{Escape(text)}</t></is></c>";
    }

    private static string MoneyCell(int row, int column, decimal value, bool bold = false)
    {
        var style = bold ? " s=\"3\"" : " s=\"2\"";
        return $"<c r=\"{ColumnName(column)}{row}\"{style}>" +
               $"<v>{value.ToString("0.00", CultureInfo.InvariantCulture)}</v></c>";
    }

    private static string NumberCell(int row, int column, decimal value, bool bold = false)
    {
        var style = bold ? " s=\"4\"" : string.Empty;
        return $"<c r=\"{ColumnName(column)}{row}\"{style}>" +
               $"<v>{value.ToString("0.####", CultureInfo.InvariantCulture)}</v></c>";
    }

    /// <summary>Spreadsheet column name for a 1-based index: 1 is A, 27 is AA.</summary>
    internal static string ColumnName(int column)
    {
        if (column < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(column), column, "Columns start at 1.");
        }

        var name = string.Empty;
        while (column > 0)
        {
            var remainder = (column - 1) % 26;
            name = (char)('A' + remainder) + name;
            column = (column - 1) / 26;
        }

        return name;
    }

    internal static string SheetName(string period)
    {
        var cleaned = new string((period ?? string.Empty)
            .Where(c => c is not ('\\' or '/' or '?' or '*' or '[' or ']' or ':'))
            .ToArray());

        var name = $"Payroll {cleaned}".Trim();
        return name.Length <= 31 ? name : name[..31];
    }

    private static string Workbook(string period) =>
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
        "<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" " +
        "xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\">" +
        $"<sheets><sheet name=\"{Escape(SheetName(period))}\" sheetId=\"1\" r:id=\"rId1\"/></sheets>" +
        "</workbook>";

    private static string Escape(string? text) => (text ?? string.Empty)
        .Replace("&", "&amp;", StringComparison.Ordinal)
        .Replace("<", "&lt;", StringComparison.Ordinal)
        .Replace(">", "&gt;", StringComparison.Ordinal)
        .Replace("\"", "&quot;", StringComparison.Ordinal)
        .Replace("'", "&apos;", StringComparison.Ordinal);

    private static void Add(ZipArchive package, string path, string content)
    {
        var entry = package.CreateEntry(path, CompressionLevel.Optimal);
        using var stream = entry.Open();
        var bytes = Encoding.UTF8.GetBytes(content);
        stream.Write(bytes, 0, bytes.Length);
    }

    private const string ContentTypes =
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
        "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">" +
        "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>" +
        "<Default Extension=\"xml\" ContentType=\"application/xml\"/>" +
        "<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/>" +
        "<Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>" +
        "<Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/>" +
        "</Types>";

    private const string PackageRelationships =
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
        "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
        "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/>" +
        "</Relationships>";

    private const string WorkbookRelationships =
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
        "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
        "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/>" +
        "<Relationship Id=\"rId2\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/>" +
        "</Relationships>";

    // Styles: 0 plain, 1 bold (header), 2 money, 3 bold money (totals), 4 bold number.
    private const string Styles =
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
        "<styleSheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">" +
        "<numFmts count=\"1\"><numFmt numFmtId=\"164\" formatCode=\"#,##0.00\"/></numFmts>" +
        "<fonts count=\"2\">" +
        "<font><sz val=\"11\"/><name val=\"Calibri\"/></font>" +
        "<font><b/><sz val=\"11\"/><name val=\"Calibri\"/></font>" +
        "</fonts>" +
        "<fills count=\"2\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill></fills>" +
        "<borders count=\"1\"><border/></borders>" +
        "<cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs>" +
        "<cellXfs count=\"5\">" +
        "<xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\"/>" +
        "<xf numFmtId=\"0\" fontId=\"1\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyFont=\"1\"/>" +
        "<xf numFmtId=\"164\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\"/>" +
        "<xf numFmtId=\"164\" fontId=\"1\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\" applyFont=\"1\"/>" +
        "<xf numFmtId=\"0\" fontId=\"1\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyFont=\"1\"/>" +
        "</cellXfs>" +
        "<cellStyles count=\"1\"><cellStyle name=\"Normal\" xfId=\"0\" builtinId=\"0\"/></cellStyles>" +
        "</styleSheet>";
}
