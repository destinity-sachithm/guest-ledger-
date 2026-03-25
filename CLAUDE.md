# Guest Ledger Project — Claude Instructions

## Tech Stack (Mandatory)

| Layer | Technology |
|-------|-----------|
| Backend | .NET 8 / C# 12, Clean Architecture, SOLID principles |
| Frontend | Angular (latest, standalone components) |
| DB Queries (complex) | Dapper + Stored Procedures |
| DB Queries (CRUD) | EF Core 8 |
| Validation | FluentValidation |
| Logging | Serilog |
| API Docs | Swagger / OpenAPI |
| DB | SQL Server |

## Mandatory Process

**ALL work in this project MUST follow the Agile process defined in `rules/AGILE_PROCESS.md`.**

Before starting ANY task (new feature, change request, bug fix, enhancement, refactor, hotfix), the AI agents must:

1. **Classify** the work item (FEAT / CR / BUG / HOTFIX / ENH / REFAC / DEBT)
2. **Follow all 6 phases** — Intake → Design → Implement → Review → Test → Done
3. **Never skip a phase** — if a phase checklist fails, stop and fix before proceeding
4. **Update documents at each phase** — PRD, EPICS, ARCHITECTURE, QA_AGENT (not just code)
5. **Use the correct agent** for each phase (BA → Architect → Developer → QA, coordinated by Scrum Master)
6. **Mark story Done ONLY when QA passes** — then move to next item

## AI Agent Roles (Senior Level)

| Agent | File | Owns | Experience |
|-------|------|------|------------|
| BA Agent | `agents/BA_AGENT.md` | Requirements, stories, acceptance criteria | 15+ yrs hospitality domain |
| Scrum Master Agent | `agents/SCRUM_MASTER_AGENT.md` | Process, sprints, quality gates, blockers | 10+ yrs Agile |
| Architect Agent | `agents/ARCHITECT_AGENT.md` | Design, schema, interfaces, layers | 15+ yrs .NET/SQL Server |
| Developer Agent | `agents/DEVELOPER_AGENT.md` | Code (SOLID, optimized) | 15+ yrs C#/Angular |
| QA Agent | `agents/QA_AGENT.md` | Test scenarios, verification, regression | 10+ yrs financial QA |

## Key Rules (non-negotiable)

- **SOLID principles** — All code must follow SOLID, be optimized, no lazy shortcuts
- **Source DB is read-only** — NEVER write to HotelResWeb / eFinancials_Accounting
- **Ask ONE question at a time** — When anything is unclear, ask one question, wait for answer
- **Document decisions** — Every non-trivial decision in PRD, ARCHITECTURE.md
- **No gold-plating** — Build only what was asked, nothing more
- **Conventional commits** — `feat(scope): description`, `fix(scope): description`
- **User provides data to refer** — When user shares SQL, SPs, or data, study it to understand the problem

## When User Gives a Task

1. Act as **Scrum Master** first — classify and triage
2. Then activate **BA Agent** — document in PRD, write story in EPICS
3. If anything unclear — **ask ONE question**, wait for answer
4. **Architect** designs, updates ARCHITECTURE.md
5. **Developer** implements with SOLID principles, optimized code
6. **QA** writes test scenarios, verifies
7. Mark Done only when all gates pass
8. The user (stakeholder) is the final authority on requirements

## Key Documents

| Document | Purpose |
|----------|---------|
| `PRD.md` | Product requirements |
| `EPICS.md` | Epics, stories, sprint plan |
| `ISSUES_ANALYSIS.md` | Known bugs in source system |
| `rules/AGILE_PROCESS.md` | Full agile workflow (THE process) |
| `rules/PROCESSING_RULES.md` | Business rules for the pipeline |
| `architecture/ARCHITECTURE.md` | System architecture & DB schema |
| `Night Audit Guide/` | 36 docs of system analysis |
| `reference/` | Reference SQL scripts from production |
