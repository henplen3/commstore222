# Cosmetics Store Sales Management System

A C# Windows Forms and SQL Server coursework project for Unit 04 Database Design and Development, Parts 1 and 2.

## Features

- Staff sign-in, mandatory initial password change and Admin, Sales and Warehouse roles.
- Product catalogue, image validation and product, customer and employee maintenance.
- Stock receipts with moving weighted-average cost.
- Transactional counter sales, stock checks, invoices and customer purchase history.
- Revenue by day, month and year; gross profit by product and employee; stock intake reports.
- CSV export, audit events, integrity checks and backup/restore scripts.

## Requirements

- Windows and Visual Studio with the .NET desktop development workload.
- .NET Framework 4.8 targeting pack.
- SQL Server 2022 Express or a compatible SQL Server instance and SQL Server Management Studio.
- `sqlcmd` for the command-line test and maintenance scripts.

No external NuGet packages are required.

## Database setup

1. Open SQL Server Management Studio and connect to your development instance with Windows Authentication.
2. Run `Database/01_CreateDatabase.sql`, then `Database/02_SeedDemo.sql` on a fresh database.
3. The scripts create `CosmeticsStoreDB`, ten related tables, constraints, reporting views and synthetic demonstration records. They refuse to overwrite an existing database or seed.
4. If your instance is not `.\SQLEXPRESS`, update the `Data Source` in `CosmeticsStore/App.config` and the `$server` value in `RunTests.ps1` before using them.

## Build and run

Open `CosmeticsStore.sln` in Visual Studio, choose **Release / Any CPU**, build the solution and start the project.

From a Visual Studio Developer PowerShell prompt:

```powershell
MSBuild.exe CosmeticsStore.sln /t:Build /p:Configuration=Release '/p:Platform=Any CPU'
.\CosmeticsStore\bin\Release\CosmeticsStore.exe
```

The demo usernames are `admin`, `sales` and `warehouse`. Each starts with the temporary demonstration password `Welcome@7407` and must change it at first sign-in. These are synthetic classroom accounts. New passwords require 10–100 characters, including uppercase, lowercase, a digit and a symbol.

## Tests

Build the Release executable, then run:

```powershell
.\RunTests.ps1
```

The script creates a fresh timestamped test database, uses the application's service layer and records results and form captures in a local `Evidence` folder. It leaves the demonstration database unchanged and retains the test database for inspection. Update the local SQL instance setting before running on another machine.

The recorded verification on 10 December 2026 passed **34/34 application integration cases** and **12/12 additional SQL checks**. The SQL checks are in `Database/05_IntegrityTests.sql`. These results cover the supplied classroom dataset and test cases; they are not a production load benchmark.

## Project files

- `CosmeticsStore/Program.cs`: startup, login, password-change forms and demo seeding helper.
- `CosmeticsStore/MainForm.cs`: module navigation, maintenance forms, grids and CSV export.
- `CosmeticsStore/StoreService.cs`: authentication, validation, data access and transactions.
- `CosmeticsStore/IntegrationTests.cs`: integration cases and actual form captures.
- `Database/`: schema, demo seed, management queries, SQL checks and maintenance scripts.
- `Design/`: editable SVG diagrams and BMML wireframe source files.

Use the numbered SQL scripts for the documented demonstration baseline. The optional executable `--seed` helper is an alternative seeding path; do not mix both approaches on the same database.

## Scope and deployment limits

Complete sale represents staff confirmation that payment has already been collected at the counter; there is no bank or payment-gateway integration. Reported profit is gross product margin before operating costs, returns and tax.

The development connection uses the current Windows SQL identity. Service-level role checks do not prevent someone with the same privileged SQL identity from bypassing the application through SSMS. A production deployment requires a restricted database identity and an authenticated service boundary. The local `TrustServerCertificate=True` setting is for development; production requires proper certificate validation.

`Database/Maintenance.ps1` creates and verifies timestamped backups. Scheduling, off-device retention and real-user acceptance remain deployment tasks. BMML wireframes are supplied as source files; they have not been verified in the Balsamiq application.

## Source and assistance

Prepared for the Hoang Ngoc Hien Unit 04 assignment. AI assistance was used for implementation, review, test orchestration and documentation. The Word/PDF submission, database backup, local test data and build outputs are maintained separately from this source repository.
