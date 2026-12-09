# PayrollEngine

**Egyptian payroll, calculated in C#.** A monthly contract and an attendance sheet go in; a payslip comes out, with overtime, unpaid absence, lateness, social insurance and progressive income tax worked out line by line, in piastres.

[![Live demo](https://img.shields.io/badge/live_demo-hebasheikh.github.io%2Fpayroll--engine-2563eb?style=flat-square&logo=githubpages&logoColor=white)](https://hebasheikh.github.io/payroll-engine/) [![CI](https://github.com/HebaSheikh/payroll-engine/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/HebaSheikh/payroll-engine/actions/workflows/ci.yml) [![Deploy demo](https://github.com/HebaSheikh/payroll-engine/actions/workflows/deploy-demo.yml/badge.svg?branch=main)](https://github.com/HebaSheikh/payroll-engine/actions/workflows/deploy-demo.yml)
![.NET 8](https://img.shields.io/badge/.NET-8-512BD4?style=flat-square&logo=dotnet&logoColor=white) ![C#](https://img.shields.io/badge/C%23-239120?style=flat-square&logo=csharp&logoColor=white) ![License: MIT](https://img.shields.io/badge/license-MIT-2563eb?style=flat-square)

[![The overview page](docs/screenshot-overview.png)](https://hebasheikh.github.io/payroll-engine/)

The demo is this same C# engine compiled to WebAssembly, running in the browser on fictional sample staff: no server, no sign-in, and the workbook and the PDF are built in the browser too. The published site and the two files it produces are the real thing, not a mock-up.

## Both halves, in one repo

| Part | What is in it |
| --- | --- |
| **UI** — `src/PayrollEngine.Demo` | Blazor WebAssembly app with three screens: overview, payslip calculator, payroll run. It runs the same engine the API runs, in the browser, over the sample staff. |
| **API** — `src/PayrollEngine.Api` | Minimal-API endpoints over the same application services: `POST /api/payroll/calculate`, `POST /api/payroll/run`, `GET /api/runs`, `GET /api/runs/{id}`, `GET /api/runs/{id}/export.xlsx`, `GET /api/runs/{id}/export.pdf`, `GET /api/employees`, `GET /api/rules`, `GET /api/health`. |
| **Data** — `src/PayrollEngine.Data` | EF Core over SQLite: `PayrollRunEntity` and `PayslipEntity`, so a month that has been run is stored with the attendance it was worked out from. |
| **Domain and application** — `src/PayrollEngine.Domain`, `src/PayrollEngine.Application` | `PayrollCalculator`, the payslip and run models, and the rates as data rather than code (`PayrollRulesJson`). |
| **Tests** — `tests/PayrollEngine.Tests` | xUnit over the calculation, the rules and the stored run. |

GitHub Pages can only serve static files, so the demo is the UI half compiled to WebAssembly: the same engine and services, running in the browser. The API is real and runs locally with `dotnet run --project src/PayrollEngine.Api`; it is not hosted anywhere.

```
contract + attendance  ->  PayrollCalculator  ->  Payslip  ->  PayrollRun  ->  EF Core (SQLite)
                                                                       |
                                                          .xlsx workbook, .pdf report
```

![The overview page](docs/screenshot-overview.png)

On a phone the calculator and the payslip it produces stack into one column, so nothing has to be
scrolled sideways:

<img src="docs/screenshot-phone.png" alt="The payslip calculator on a phone, the payslip below the inputs" width="320">

## What it does

Given an employee (basic salary plus allowances) and one month of attendance (overtime hours,
unpaid absence days, late minutes), `PayrollCalculator` produces a payslip with:

| Line | How it is worked out |
| --- | --- |
| Overtime | hourly rate x multiplier x overtime hours |
| Absence | one thirtieth of basic salary per unpaid day |
| Lateness | hourly rate / 60 per late minute |
| Gross pay | basic + allowances + overtime - absence - lateness |
| Social insurance | gross pay clamped between the insured floor and ceiling, x employee share |
| Income tax | monthly taxable pay annualised, exemption removed, then each tax band charged only on the part of income inside it |
| Net pay | gross pay - employee insurance - income tax |

The employer's insurance share is reported separately as `EmployerCost`; it is never deducted
from anyone's pay. Money is rounded to two decimals, half away from zero, at every step that
produces money. Each payslip also keeps the attendance figures it was worked out from, so a
figure can be checked later without the original attendance sheet.

## Quick start

Requires the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

```bash
git clone https://github.com/HebaSheikh/payroll-engine.git
cd payroll-engine

dotnet test                                  # 47 tests
dotnet run --project src/PayrollEngine.Api   # http://localhost:5080
```

The API creates its SQLite database on first run (`payroll.db`, ignored by git) and applies the
migrations itself, so there is nothing to set up.

```bash
# Run and store the sample month, then fetch the two files it produced
curl -s -X POST http://localhost:5080/api/runs -H 'Content-Type: application/json' -d '{"period":"2026-12"}'
curl -s -o payroll.xlsx http://localhost:5080/api/runs/1/export.xlsx
curl -s -o payroll.pdf  http://localhost:5080/api/runs/1/export.pdf
```

`src/PayrollEngine.Api/PayrollEngine.Api.http` has the same calls ready to run from an IDE.

To run the browser demo locally:

```bash
dotnet run --project src/PayrollEngine.Demo
```

## API

| Method | Route | Body | Returns |
| --- | --- | --- | --- |
| GET | `/api/health` | - | service status |
| GET | `/api/rules` | - | the active `PayrollRules` |
| GET | `/api/employees` | - | the fictional sample staff |
| POST | `/api/payroll/calculate` | `{ employeeId, overtimeHours, unpaidAbsenceDays, lateMinutes }` | one `Payslip`, nothing stored |
| POST | `/api/payroll/run` | `{ period, attendanceCsv }` | a `PayrollRun` with every payslip and the month totals, nothing stored |
| POST | `/api/runs` | `{ period, attendanceCsv }` | the stored run; `409` if the month has already been run |
| GET | `/api/runs` | - | stored runs, newest month first, with totals |
| GET | `/api/runs/{id}` | - | one stored run: every payslip and the rules it was calculated with |
| GET | `/api/runs/{id}/export.xlsx` | - | the run as an Excel workbook |
| GET | `/api/runs/{id}/export.pdf` | - | the run as a printable PDF |
| DELETE | `/api/runs/{id}` | - | removes a run, so the sample month can be run again |

## Storing a month

Runs are stored with EF Core. SQLite is the default so a fresh clone runs with one command; the
schema and the code are provider-agnostic, so moving to SQL Server means changing the connection
string and the one `UseSqlite` call.

A stored run is a snapshot, not a pointer at the current rules:

- every money line and the attendance figures behind it are stored per payslip, so a payslip that
  has been paid cannot be rewritten by a later change to the tax bands;
- the ruleset in force is stored with the run as JSON, so the month can be explained a year later;
- the database itself refuses a second run of the same period with a unique index on the period,
  and the API answers `409 Conflict` with the id of the run that already exists.

Migrations live in `src/PayrollEngine.Data/Migrations`. To add one:

```bash
dotnet tool restore
dotnet ef migrations add YourChange --project src/PayrollEngine.Data
```

`DELETE /api/runs/{id}` exists so the sample month can be re-run from a clean state. A real
payroll system would keep a closed month and correct it with an adjustment run, not delete it.

## Excel and PDF

Both files are written by the engine itself, with no spreadsheet or PDF library, so the same code
runs in the API and in the browser demo.

- **`payroll-2026-12.xlsx`** — one sheet, a frozen header row, a row per payslip with every money
  line as a number (so Excel can add it up), a bold totals row and an auto-filter. Cells are
  formatted `#,##0.00`.
- **`payroll-2026-12.pdf`** — an A4 report set in Courier so the columns line up to the character:
  the month totals at the end, the total cost to the employer, the header repeated on each page
  and a page number on every page.

The tests open both the way a reader would: the workbook as a zip of Open XML parts, the PDF
through its own cross-reference table, checking that every offset in it points at the object it
promises.

## Layout

```
src/PayrollEngine.Domain         Employee, AttendanceSummary, PayrollRules, Payslip, PayrollCalculator
src/PayrollEngine.Application    PayrollRun, PayrollRunService, AttendanceCsvParser, SampleData,
                                 Export/PayrollXlsxWriter, Export/PayrollPdfWriter
src/PayrollEngine.Data           EF Core DbContext, entities, migrations, PayrollRunStore
src/PayrollEngine.Api            minimal ASP.NET Core API over the engine
src/PayrollEngine.Demo           Blazor WebAssembly demo (the live link above)
tests/PayrollEngine.Tests        xUnit tests: the rules, the storage and the two exported files
```

`PayrollEngine.Domain` has no dependencies at all: no database, no clock, no framework. That is
what makes each rule cheap to test, and lets the same code run in the API and in the browser demo.
`PayrollEngine.Data` is the only project that knows about a database, and the demo does not
reference it.

## Rules are data, not code

Insurance rates, the insured floor and ceiling, the personal exemption and the tax bands live in
`PayrollRules`, so a new year is a new ruleset rather than a change to the calculator:

```csharp
var rules = PayrollRules.Illustrative with { InsuranceCeiling = 15_000m };
var calculator = new PayrollCalculator(rules);
```

> **The defaults are illustrative placeholders, not a statement of current Egyptian law.**
> Insurance rates, ceilings and tax bands change. Confirm them with a payroll accountant for the
> period you are running and pass the real ones in.

## Data in this repository is fictional

Every employee, salary, department and attendance figure in `SampleData` and in the demo is
invented for this project. Nothing here comes from a real employer, a real client or a real
person. The repository is a personal portfolio project, not a payroll system in production, and
no client work or production figures appear anywhere in it.

## Tests

```bash
dotnet test
```

The tests are written as sentences an accountant can read, for example
`An_unpaid_absence_day_costs_one_thirtieth_of_basic_salary`, `Social_insurance_is_capped_at_the_ceiling`,
`A_month_is_never_run_twice` and `The_pdf_cross_reference_table_points_at_the_objects_it_promises`.
The storage tests each get their own SQLite file and run the real migration, so a broken
migration fails in the test run rather than on someone's machine.

## Where this could go next

- Load `PayrollRules` from configuration or a table, versioned by year, instead of code.
- A month-close approval step, with an audit trail of who closed which period.
- One PDF payslip per employee, next to the month report.
- Loans, advances and end-of-service settlement.

## Author

Heba Elsheikh - [github.com/HebaSheikh](https://github.com/HebaSheikh)

MIT licensed.
