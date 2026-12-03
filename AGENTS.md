# Project: Claims Management System

## Objective

Implement the assessment-defined Claims Management System covering FNOL,
claim lifecycle, reserve management, simulated GL posting, document management,
audit logging, policy lookup, SLA monitoring, and the Angular claims UI.

## Required technology

- .NET 9 / C# 13
- ASP.NET Core
- Clean Architecture
- CQRS with MediatR
- EF Core 9
- SQL Server 2022
- FluentValidation
- AutoMapper
- Hangfire
- Angular 18+
- Angular Material
- Azure Blob Storage with local filesystem fallback

## Source of truth

- Assessment requirements: docs/requirements/
- Business rules: memory-bank/BUSINESS-RULES.md
- Architecture decisions: memory-bank/ARCHITECTURE.md and DECISIONS.md
- Current progress: memory-bank/CURRENT-STATUS.md
- Test evidence: memory-bank/TEST-RESULTS.md

Before implementation:

1. Read this file.
2. Read relevant requirements and business rules.
3. If there is any ambiguous requirement, quote or identify the exact requirement, explain what is ambiguous, suggest a minimal interpretation and ask me before implementing if the ambiguity affects architecture, financial behavior, security, or workflow.
4. Read architecture and current-status notes.
5. Identify acceptance criteria.
6. Make a short implementation plan.

During implementation:

- Follow Clean Architecture boundaries.
- Keep business rules out of controllers and UI components.
- Do not invent requirements; record assumptions explicitly.
- Prefer small, reviewable changes.
- Avoid unrelated refactoring.
- Never commit secrets, credentials, connection strings, or real personal data.
- Do not modify unrelated files.
- Do not claim tests passed unless you ran them and observed the result.

After implementation:

- Run applicable tests and build commands.
- Report changed files, behavior, test results, known gaps, and risks.
- Suggest memory-bank updates; update task-specific docs where appropriate.
- Leave the repository in a reviewable state.
