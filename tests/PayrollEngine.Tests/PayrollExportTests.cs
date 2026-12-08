using System.IO.Compression;
using System.Text;
using PayrollEngine.Application;
using PayrollEngine.Application.Export;
using PayrollEngine.Domain;

namespace PayrollEngine.Tests;

/// <summary>
/// The two files an accountant actually receives. Both are written by hand, so the tests open
/// them the way a reader would: the workbook as a zip of XML parts, the PDF through its own
/// cross-reference table.
/// </summary>
public sealed class PayrollExportTests
{
    private static PayrollRun SampleRun() =>
        new PayrollRunService(new PayrollCalculator(PayrollRules.Illustrative))
            .Run(SampleData.Period, SampleData.Employees, SampleData.Attendance);

    private static PayrollRun RunWith(int employees, string fullName = "Nour Adel")
    {
        var roster = Enumerable.Range(1, employees)
            .Select(index => new Employee
            {
                Id = $"EMP-{index:000}",
                FullName = fullName,
                JobTitle = "Analyst",
                Department = "Finance",
                BasicSalary = 10_000m,
                HousingAllowance = 1_000m,
                TransportAllowance = 500m,
            })
            .ToList();

        return new PayrollRunService(new PayrollCalculator(PayrollRules.Illustrative))
            .Run("2026-12", roster);
    }

    private static Dictionary<string, string> ReadWorkbook(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes);
        using var package = new ZipArchive(stream, ZipArchiveMode.Read);

        return package.Entries.ToDictionary(
            entry => entry.FullName,
            entry =>
            {
                using var reader = new StreamReader(entry.Open(), Encoding.UTF8);
                return reader.ReadToEnd();
            });
    }

    private static string ReadPdf(byte[] bytes) => Encoding.Latin1.GetString(bytes);

    [Fact]
    public void The_workbook_contains_the_parts_a_spreadsheet_reader_expects()
    {
        var parts = ReadWorkbook(PayrollXlsxWriter.Write(SampleRun()));

        Assert.Contains("[Content_Types].xml", parts.Keys);
        Assert.Contains("_rels/.rels", parts.Keys);
        Assert.Contains("xl/workbook.xml", parts.Keys);
        Assert.Contains("xl/_rels/workbook.xml.rels", parts.Keys);
        Assert.Contains("xl/styles.xml", parts.Keys);
        Assert.Contains("xl/worksheets/sheet1.xml", parts.Keys);
        Assert.Contains("spreadsheetml.sheet.main", parts["[Content_Types].xml"]);
    }

    [Fact]
    public void The_sheet_has_a_row_per_payslip_and_a_totals_row()
    {
        var run = SampleRun();
        var sheet = ReadWorkbook(PayrollXlsxWriter.Write(run))["xl/worksheets/sheet1.xml"];

        var rows = sheet.Split("<row ").Length - 1;
        Assert.Equal(run.HeadCount + 2, rows);
        Assert.Contains(">Total<", sheet);
        Assert.Contains($"{run.HeadCount} employees", sheet);
    }

    [Fact]
    public void Money_is_written_as_a_number_so_excel_can_add_it_up()
    {
        var run = SampleRun();
        var sheet = ReadWorkbook(PayrollXlsxWriter.Write(run))["xl/worksheets/sheet1.xml"];

        var gross = run.Payslips[0].GrossPay.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
        Assert.Contains($"<v>{gross}</v>", sheet);
        Assert.Contains("formatCode=\"#,##0.00\"", ReadWorkbook(PayrollXlsxWriter.Write(run))["xl/styles.xml"]);
    }

    [Fact]
    public void A_name_with_markup_cannot_break_the_sheet()
    {
        var sheet = ReadWorkbook(PayrollXlsxWriter.Write(RunWith(1, "A & B <Ltd>")))[ "xl/worksheets/sheet1.xml"];

        Assert.Contains("A &amp; B &lt;Ltd&gt;", sheet);
        Assert.DoesNotContain("<Ltd>", sheet);
    }

    [Theory]
    [InlineData(1, "A")]
    [InlineData(17, "Q")]
    [InlineData(26, "Z")]
    [InlineData(27, "AA")]
    public void Columns_are_named_the_way_spreadsheets_name_them(int index, string expected) =>
        Assert.Equal(expected, PayrollXlsxWriter.ColumnName(index));

    [Fact]
    public void The_sheet_is_named_after_the_month_and_stays_inside_the_31_character_limit()
    {
        Assert.Equal("Payroll 2026-12", PayrollXlsxWriter.SheetName("2026-12"));
        Assert.Equal("Payroll 202612", PayrollXlsxWriter.SheetName("2026/12"));
        Assert.DoesNotContain("/", PayrollXlsxWriter.SheetName("2026/12"));
        Assert.True(PayrollXlsxWriter.SheetName(new string('9', 60)).Length <= 31);
    }

    [Fact]
    public void The_pdf_starts_with_a_header_and_ends_with_an_end_of_file_marker()
    {
        var pdf = ReadPdf(PayrollPdfWriter.Write(SampleRun()));

        Assert.StartsWith("%PDF-1.4", pdf, StringComparison.Ordinal);
        Assert.EndsWith("%%EOF\n", pdf, StringComparison.Ordinal);
        Assert.Contains("/Type /Catalog", pdf);
        Assert.Contains("/Type /Page ", pdf);
    }

    [Fact]
    public void The_pdf_cross_reference_table_points_at_the_objects_it_promises()
    {
        var pdf = ReadPdf(PayrollPdfWriter.Write(SampleRun()));

        var startXref = pdf.LastIndexOf("startxref", StringComparison.Ordinal);
        Assert.True(startXref > 0);

        var offsetText = pdf[(startXref + "startxref\n".Length)..].Split('\n')[0];
        var xrefOffset = int.Parse(offsetText, System.Globalization.CultureInfo.InvariantCulture);

        Assert.Equal("xref", pdf.Substring(xrefOffset, 4));

        var entries = pdf[xrefOffset..].Split('\n')
            .Where(line => line.Length == 19 && line.EndsWith("n ", StringComparison.Ordinal))
            .ToList();

        Assert.NotEmpty(entries);

        for (var index = 0; index < entries.Count; index++)
        {
            var objectOffset = int.Parse(entries[index][..10], System.Globalization.CultureInfo.InvariantCulture);
            Assert.Equal($"{index + 1} 0 obj", pdf.Substring(objectOffset, $"{index + 1} 0 obj".Length));
        }
    }

    [Fact]
    public void A_single_page_run_says_page_one_of_one()
    {
        var pdf = ReadPdf(PayrollPdfWriter.Write(SampleRun()));

        Assert.Contains("/Count 1", pdf);
        Assert.Contains("Page 1 of 1", pdf);
        Assert.Contains("Nour Adel", pdf);
    }

    [Fact]
    public void A_long_run_spills_onto_a_second_page_and_says_so()
    {
        var pdf = ReadPdf(PayrollPdfWriter.Write(RunWith(40)));

        Assert.Contains("/Count 2", pdf);
        Assert.Contains("Page 1 of 2", pdf);
        Assert.Contains("Page 2 of 2", pdf);
        Assert.Contains("continued", pdf);
    }

    [Fact]
    public void Brackets_in_a_name_cannot_break_the_pdf_text()
    {
        var pdf = ReadPdf(PayrollPdfWriter.Write(RunWith(1, "A (B) \\ C")));

        Assert.Contains("A \\(B\\) \\\\ C", pdf);
    }

    [Fact]
    public void The_pdf_totals_match_the_run_totals()
    {
        var run = SampleRun();
        var pdf = ReadPdf(PayrollPdfWriter.Write(run));

        var expected = run.TotalNet.ToString("N2", System.Globalization.CultureInfo.InvariantCulture);
        Assert.Contains(expected, pdf);
        Assert.Contains("Total cost to the employer", pdf);
    }

    [Fact]
    public void The_file_names_carry_the_month()
    {
        var run = SampleRun();

        Assert.Equal("payroll-2026-12.xlsx", PayrollXlsxWriter.FileName(run));
        Assert.Equal("payroll-2026-12.pdf", PayrollPdfWriter.FileName(run));
    }
}
