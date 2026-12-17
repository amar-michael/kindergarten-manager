# Kindergarten Manager

A management system for private kindergartens: children and enrollment, staff hours and leave, monthly billing, expenses with AI invoice reading, and a ready-made package for the accountant.

The user interface is in Hebrew, right to left. It is built for a real kindergarten owner who manages everything in Excel today.

## Status

Stage 0 of 11: project setup. Nothing runs yet.

## Specification

The full specification (in Hebrew) is in [docs/spec.md](docs/spec.md). It covers goals, roles and permissions, billing rules, the data model, AI quality and cost, risks and privacy, and the build plan.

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
