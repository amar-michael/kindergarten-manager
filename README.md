# Kindergarten Manager

A management system for private kindergartens: children and enrollment, staff hours and leave, monthly billing, expenses with AI invoice reading, and a ready-made package for the accountant.

The user interface is in Hebrew, right to left. It is built for a real kindergarten owner who manages everything in Excel today.

## Status

Stage 1 of 11: database schema and sample data.

## Specification

The full specification (in Hebrew) is in [docs/spec.md](docs/spec.md). It covers goals, roles and permissions, billing rules, the data model, AI quality and cost, risks and privacy, and the build plan.

## Database

SQL Server scripts are in [database](database). Run them in order on a local SQL Server:

| Script | What it does |
|---|---|
| `000_create_database.sql` | Creates the `KindergartenManager` database with Hebrew sorting |
| `001_create_tables.sql` | Creates the 20 tables, keys, constraints and indexes |
| `002_sample_data.sql` | Inserts invented sample data |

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
