# Kindergarten Manager

A management system for private kindergartens: children and enrollment, staff hours and leave, monthly billing, expenses with AI invoice reading, and a ready-made package for the accountant.

The user interface is in Hebrew, right to left. It is built for a real kindergarten owner who manages everything in Excel today.

## Status

Stage 3 of 11: an ASP.NET Core Web API over SQL Server.

## Specification

The full specification (in Hebrew) is in [docs/spec.md](docs/spec.md). It covers goals, roles and permissions, billing rules, the data model, AI quality and cost, risks and privacy, and the build plan.

## Database

SQL Server scripts are in [database](database). Run them in order on a local SQL Server:

| Script | What it does |
|---|---|
| `000_create_database.sql` | Creates the `KindergartenManager` database with Hebrew sorting |
| `001_create_tables.sql` | Creates the 20 tables, keys, constraints and indexes |
| `002_sample_data.sql` | Inserts invented sample data |

## Business rules and tests

The billing, August, deposit, travel and ID-number rules are plain C# classes in
[src/KindergartenManager.Domain](src/KindergartenManager.Domain), with no database
access, so every rule is covered by a unit test. To run the tests (needs the .NET 10 SDK):

```
dotnet test
```

## API

`src/KindergartenManager.Api` is an ASP.NET Core Web API (.NET 10, Entity Framework Core).
It reads from SQL Server and uses the domain rules for charges and travel.

| Endpoint | Returns |
|---|---|
| `GET /api/kindergartens` | Kindergartens, with the number of children enrolled |
| `GET /api/kindergartens/{id}/children` | The children of one kindergarten |
| `GET /api/children/{id}` | One child, with parents and price (ID number masked) |
| `POST /api/children`, `PUT /api/children/{id}` | Add or update a child, with validation |
| `GET /api/children/{id}/charge-preview?month=2026-11-01` | The month's charge lines, calculated by the billing rules |
| `GET /api/employees` | Employees and the kindergartens they work in |
| `GET /api/employees/{id}/travel?kindergartenId=1&month=2026-11-01` | Travel reimbursement and how it was chosen |

Example requests are in `src/KindergartenManager.Api/KindergartenManager.Api.http`.

**Running it.** On the development machine, Windows Smart App Control blocks the locally built
server, so it runs in Ubuntu (WSL) and connects to SQL Server on Windows over TCP with a
dedicated SQL login that can only read and write data:

```
./scripts/run-api-wsl.sh
```

Then open http://localhost:5298/api/kindergartens. The password is kept in
`~/.config/kindergarten-manager/db-password` in WSL, outside the repository.

The differences between .NET Framework and .NET, and how this project shows them, are in
[docs/dotnet-framework-vs-dotnet.md](docs/dotnet-framework-vs-dotnet.md).

## Planned stack

| Layer | Technology |
|---|---|
| Frontend | Angular, Bootstrap |
| Standalone component | Vanilla JavaScript |
| Legacy migration demo | AngularJS to Angular |
| Backend | C#, .NET 10 Web API |
| Database | SQL Server |
| AI | Claude API |
| CI | GitHub Actions |

## Data and privacy

This repository contains only invented sample data. Real children's, parents' and staff data is never committed and is never sent to the AI service.
