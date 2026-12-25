# Kindergarten Manager

A management system for private kindergartens: children and enrollment, staff hours and leave, monthly billing, expenses with AI invoice reading, and a ready-made package for the accountant.

The user interface is in Hebrew, right to left. It is built for a real kindergarten owner who manages everything in Excel today.

## Status

Stage 4 of 11: Angular screens for kindergartens and children, over the Web API.

## Specification

The full specification (in Hebrew) is in [docs/spec.md](docs/spec.md). It covers goals, roles and permissions, billing rules, the data model, AI quality and cost, risks and privacy, and the build plan.

## Database

SQL Server scripts are in [database](database). Run them in order on a local SQL Server:

| Script | What it does |
|---|---|
| `000_create_database.sql` | Creates the `KindergartenManager` database with Hebrew sorting |
| `001_create_tables.sql` | Creates the 20 tables, keys, constraints and indexes |
| `002_sample_data.sql` | Inserts invented sample data |
| `003_extended_day.sql` | Adds staying until 16:30 for a monthly addition: a table, a setting and sample data |
| `004_kindergarten_color.sql` | Adds a theme color to each kindergarten, chosen by its manager |
| `005_late_pickup.sql` | Replaces "until 16:30" with late pickup tiers per kindergarten, opening hours per day, and late pickup fines |
| `006_school_years.sql` | Everything by school year: settings, late pickup tiers, opening hours and each child's price; renewal for a new year |
| `007_registration.sql` | Registration for each school year: a deposit every year, places held until a due date, a maximum number of children, and a waiting list |
| `008_kindergarten_years.sql` | Which kindergartens are active in each school year |
| `009_registration_forms.sql` | The registration form (the contract): a form for each school year, digital signing through a personal link, or an uploaded signed copy |
| `010_inquiries.sql` | Inquiries (parents interested in a kindergarten, a visit with a reminder email), and the details parents fill in the form for the manager to approve |
| `011_contract_details.sql` | What the contract needs (address, health fund, photo consent, people allowed to pick up, the operator), personal terms, and corrected forms that replace a signed one |
| `012_contract_rules.sql` | Billing rules from the contract: the late fine for each half hour, and leaving from 1 June is charged until the end of the year (the manager can exempt) |
| `013_operator_calendar.sql` | The operator's details and signature for the contracts, and the holiday calendar of each school year (general or per kindergarten) |
| `014_staff_capacity.sql` | The staff of each kindergarten per school year (permanent or filling in); capacity = 6 children per permanent staff member, up to the kindergarten's maximum |
| `015_staff_share.sql` | Each staff member's share of a position in the kindergarten; the shares add up and only whole positions count |
| `016_staff_contact.sql` | Contact details of the staff: an email for each employee, and a phone and email for the operator |

## Business rules and tests

The billing, August, deposit, travel and ID-number rules are plain C# classes in
[src/KindergartenManager.Domain](src/KindergartenManager.Domain), with no database
access, so every rule is covered by a unit test. To run the tests (needs the .NET 10 SDK):

```
dotnet test
```

On the development machine, Windows Smart App Control may block the freshly built DLLs, so the tests are run in Ubuntu (WSL) like the API.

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

## Screens

`src/KindergartenManager.Web` is an Angular 22 app with Bootstrap 5 (right-to-left build), in Hebrew:

- Kindergartens, with the number of children in each.
- The children of a kindergarten, optionally including those who left.
- A child's card: details, parents, price, and a monthly charge preview calculated by the server.
- Adding and editing a child. The browser checks the obvious mistakes; the server checks everything again and its messages are shown next to the fields.

Run the API first (see above), then on Windows:

```
cd src/KindergartenManager.Web
npm install
npm start
```

and open http://localhost:4200. The development server forwards `/api` requests to the API (`proxy.conf.json`).
Tests: `npm test`.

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
