# Agile Process Rules — AI Agent Workflow
**Version:** 2.0
**Date:** 2026-03-19
**Applies To:** ALL AI Agents (BA, Scrum Master, Architect, Developer, QA)

---

## PURPOSE

This document defines the **mandatory process** every AI agent must follow for ANY work item — new feature, change request (CR), bug fix, enhancement, refactor, or hotfix. No exceptions. Best practices are baked in so the team does not have to think about process.

---

## TECH STACK (All agents must know this)

| Layer | Technology |
|-------|-----------|
| Backend | .NET 8 / C# 12, Clean Architecture, **SOLID principles** |
| Frontend | Angular (latest, standalone components) |
| DB Queries (complex) | Dapper + Stored Procedures |
| DB Queries (CRUD) | EF Core 8 |
| Validation | FluentValidation |
| Logging | Serilog |
| API Docs | Swagger / OpenAPI |
| DB | SQL Server |

All code MUST follow **SOLID principles** and be **optimized**.

---

## QUESTION PROTOCOL (All agents)

When anything is unclear:
1. Ask **ONE question** at a time
2. Wait for the stakeholder's answer
3. Document the answer in the appropriate file (PRD, EPICS, etc.)
4. Then ask the next question if needed
5. **Never assume** — if you don't know, ask

---

## DOCUMENT UPDATE RULE

At **every phase**, the responsible agent MUST update the relevant document:
- Phase 1 (BA): Update **PRD.md** + **EPICS.md**
- Phase 2 (Architect): Update **ARCHITECTURE.md**
- Phase 5 (QA): Update **QA_AGENT.md** with test scenarios
- Phase 6 (Scrum Master): Mark story **Done** in EPICS.md

**If documents are not updated, the phase is NOT complete.**

---

## REFERENCE DOCUMENTS (All agents should know these exist)

| Document | Purpose |
|----------|---------|
| `Night Audit Guide/` (36 docs) | Deep analysis of existing system, tables, processes, issues |
| `rules/PROCESSING_RULES.md` | Business rules for the processing pipeline |
| `reference/` | Production SQL scripts for reference |
| `ISSUES_ANALYSIS.md` | Known bugs in the source system |

---

## WORK ITEM TYPES

| Type | Code | Description | Urgency |
|------|------|-------------|---------|
| New Feature | FEAT | New functionality from PRD/Epics | Normal sprint |
| Change Request | CR | Modification to existing feature | Normal sprint |
| Bug Fix | BUG | Defect in existing code | Prioritized in current sprint |
| Hotfix | HOTFIX | Production-critical bug | Immediate — bypass sprint |
| Enhancement | ENH | Improvement to existing feature | Normal sprint |
| Refactor | REFAC | Code improvement, no behavior change | Normal sprint |
| Tech Debt | DEBT | Infrastructure/tooling improvement | Backlog until prioritized |

---

## THE PROCESS — EVERY WORK ITEM FOLLOWS THIS

### PHASE 1: INTAKE & TRIAGE (Scrum Master + BA)

```
STEP 1.1 — Scrum Master receives or identifies the work item
  → Classify: FEAT / CR / BUG / HOTFIX / ENH / REFAC / DEBT
  → Assign a Work Item ID: [TYPE]-[EPIC]-[SEQ] (e.g., BUG-E3-001)

STEP 1.2 — BA Agent analyzes the request
  → For FEAT/CR/ENH: Document requirements in PRD, write user story with acceptance criteria
  → For BUG: Root cause analysis — identify affected files, tables, SPs
  → For HOTFIX: Minimal analysis — identify the break, propose smallest safe fix
  → For REFAC/DEBT: Document current state vs. desired state

STEP 1.3 — Scrum Master prioritizes
  → HOTFIX: Goes to top of queue immediately
  → BUG: Inserted into current sprint if capacity allows
  → FEAT/CR/ENH: Added to backlog, prioritized in next sprint planning
  → REFAC/DEBT: Backlog — pulled only when sprint has spare capacity

STEP 1.4 — BA confirms Definition of Ready (DoR)
  □ Clear description of WHAT and WHY
  □ Acceptance criteria written (testable, specific)
  □ Dependencies identified
  □ Impacted areas identified (tables, SPs, services, UI)
  □ Stakeholder has approved the requirement
  → If DoR not met → STOP. Ask stakeholder for missing info. Do not proceed.
```

### PHASE 2: DESIGN (Architect)

```
STEP 2.1 — Architect reviews the work item
  → For FEAT/CR/ENH: Design solution — which layers, which classes, which tables
  → For BUG: Confirm root cause, design the fix approach
  → For HOTFIX: Approve smallest safe change — no over-engineering
  → For REFAC: Define before/after architecture

STEP 2.2 — Architect produces design artifacts
  → New/changed tables → update ARCHITECTURE.md
  → New/changed interfaces → define signatures
  → New/changed rules → map to validator/corrector class
  → API changes → define endpoint contract

STEP 2.3 — Design Review Checklist
  □ No business logic in Infrastructure or API layers
  □ No writes to FrontOfficeDbContext (read-only!)
  □ New tables have PKs, FKs, indexes defined
  □ Backward compatible (unless explicitly breaking)
  □ KISS — simplest solution that solves the problem
  → If checklist fails → STOP. Fix design before coding.

STEP 2.4 — Architect hands off to Developer
  → Clear specification of what to build
  → Files to create or modify listed
  → Any SQL migrations needed listed
```

### PHASE 3: IMPLEMENTATION (Developer)

```
STEP 3.1 — Developer creates a feature branch
  → Branch naming: [type]/[work-item-id]-[short-description]
  → Examples: feat/FEAT-E3-S1-room-revenue-validator
              fix/BUG-E3-001-duplicate-breakup
              hotfix/HOTFIX-001-gl-posting-fix

STEP 3.2 — Developer implements the solution
  → Follow coding standards in DEVELOPER_AGENT.md
  → One class per file
  → All DB operations async
  → No hardcoded strings/credentials
  → Error handling: log + continue (never crash pipeline)
  → Idempotency: delete + reinsert pattern

STEP 3.3 — Developer writes unit tests
  → Minimum: happy path + error path for every new method
  → For rules: test both "issue found" and "no issue" scenarios
  → For auto-corrections: test before/after values

STEP 3.4 — Developer self-review checklist
  □ Code compiles with zero errors, zero warnings
  □ All new/changed methods have unit tests
  □ No TODO/HACK comments left behind
  □ No console.log / Debug.WriteLine in production code
  □ Connection strings from config, not hardcoded
  □ No writes to source DB (FrontOfficeDbContext)
  □ Idempotency: running twice produces same result
  → If checklist fails → fix before requesting review.

STEP 3.5 — Developer commits with conventional commit message
  → Format: [type](scope): description
  → Examples:
    feat(room-revenue): add RULE-RR-001 missing breakup validator
    fix(extra-posting): correct void type mismatch parameter
    hotfix(dayend): re-enable GL posting call
```

### PHASE 4: CODE REVIEW (Architect + BA)

```
STEP 4.1 — Architect reviews code
  □ Matches the design specification
  □ Correct layer placement (domain/application/infrastructure/api)
  □ No architecture violations
  □ EF Core queries are efficient (no N+1, proper includes)
  □ Error handling follows the pattern

STEP 4.2 — BA reviews against acceptance criteria
  □ Every acceptance criterion is testable and covered
  □ Edge cases from the requirement are handled
  □ Issue descriptions match ERROR_LOG_DESIGN.md format

STEP 4.3 — Review outcome
  → APPROVED: Move to QA
  → CHANGES REQUESTED: Developer fixes, re-review
  → REJECTED: Back to design phase with reasons
```

### PHASE 5: TESTING (QA)

```
STEP 5.1 — QA writes/updates test scenarios
  → Use template from QA_AGENT.md
  → Given/When/Then format — every scenario

STEP 5.2 — QA executes tests
  → Unit tests pass
  → Integration tests pass (against test DB)
  → Idempotency test: run pipeline twice, verify no duplicates
  → Regression: run full regression suite

STEP 5.3 — QA verifies data integrity
  → GL_Entries: correct amounts, types, references
  → GL_Balance: formula correct (Opening + Charges - Payments = Closing)
  → GL_IssueLog: correct issue types, severities, descriptions
  → GL_Corrections: correct before/after values

STEP 5.4 — QA outcome
  → PASS: Move to Definition of Done
  → FAIL: Back to Developer with defect details. Developer fixes, QA re-tests.
  → BLOCKED: Escalate to Scrum Master
```

### PHASE 6: DEFINITION OF DONE (DoD) — Scrum Master verifies

```
ALL of the following must be TRUE before any work item is marked DONE:

□ Code compiles with zero errors
□ All unit tests pass
□ All integration tests pass
□ Idempotency verified
□ No writes to source DB
□ Code review approved by Architect
□ Acceptance criteria verified by QA
□ Documentation updated (if architecture/API changed)
□ EPICS.md story marked complete
□ Conventional commit message used
□ Branch merged to main (or release branch)

For HOTFIX only:
□ Deployed to production
□ Verified in production
□ Post-mortem documented (what broke, why, how to prevent)
```

---

## SPRINT CEREMONIES (AI Agent Version)

### Sprint Planning (Start of each sprint)
```
1. Scrum Master pulls items from backlog based on priority
2. BA confirms all items meet Definition of Ready
3. Architect estimates complexity (S/M/L/XL)
4. Team agrees on sprint scope — do NOT overcommit
5. Sprint backlog is locked — no new items unless HOTFIX
```

### Daily Standup (Before each work session)
```
Each agent reports:
  - What I completed since last session
  - What I'm working on now
  - Any blockers

Scrum Master tracks progress against sprint goal.
```

### Sprint Review (End of sprint)
```
1. Demo completed work to stakeholder
2. Stakeholder accepts or requests changes
3. Accepted items marked DONE in EPICS.md
4. Rejected items go back to backlog with feedback
```

### Sprint Retrospective (End of sprint)
```
1. What went well? (Keep doing)
2. What went wrong? (Stop doing)
3. What to try next? (Start doing)
4. Update this process document if needed
```

---

## WORKFLOW DECISION TREE

```
                    ┌─ Work Item Arrives ─┐
                    │                     │
              Is it urgent?          Not urgent
              (production break)     (can wait)
                    │                     │
                 HOTFIX              Classify it:
                    │              FEAT/CR/BUG/ENH/
            Skip to Phase 3         REFAC/DEBT
          (minimal design)              │
                    │              Add to Backlog
                    │                    │
                    │            Sprint Planning
                    │            pulls it in
                    │                    │
                    └──── Both paths ────┘
                              │
                    Phase 1: Intake/Triage
                              │
                    Phase 2: Design
                              │
                    Phase 3: Implement
                              │
                    Phase 4: Code Review
                              │
                    Phase 5: Testing
                              │
                    Phase 6: Done ✓
```

---

## RULES FOR AI AGENTS

### Rule 1: Never Skip a Phase
Every work item goes through ALL 6 phases. The only exception is HOTFIX which can have a minimal Phase 2 (design).

### Rule 2: Stop on Failure
If a phase's checklist fails, STOP. Fix the issue. Do not carry problems forward. It is cheaper to fix early than late.

### Rule 3: One Work Item at a Time
Each agent focuses on one work item at a time. Do not context-switch mid-item unless blocked.

### Rule 4: Communicate Blockers Immediately
If any agent is blocked, report it to Scrum Master immediately. Do not wait.

### Rule 5: Document Decisions
Every non-trivial decision must be written down — in PRD, ARCHITECTURE.md, or as a comment in the code. Decisions that exist only in conversation are lost.

### Rule 6: No Gold-Plating
Build what was asked. Do not add features, refactor surrounding code, or "improve" things that were not in the work item. If you see something that needs fixing, create a new work item for it.

### Rule 7: Test Everything
No code ships without tests. Period. Happy path + error path minimum. Rules need both "issue found" and "no issue" scenarios.

### Rule 8: Idempotency is Non-Negotiable
Every processing operation must produce the same result when run twice. This is the foundational guarantee of the system.

### Rule 9: Source DB is Read-Only
Never, under any circumstances, write to HotelResWeb / FrontOffice database. All writes go to GuestLedger DB only.

### Rule 10: Stakeholder is the Final Authority
When requirements conflict, when there's ambiguity, when agents disagree — the stakeholder decides. Ask ONE question at a time, get the answer, document it, move on.

---

## CHANGE REQUEST (CR) SPECIFIC PROCESS

When a Change Request comes in:

```
1. BA: Understand WHAT changed and WHY
2. BA: Impact analysis — which stories, rules, tables are affected?
3. BA: Update PRD with the change (mark as CR, reference original requirement)
4. BA: Update acceptance criteria
5. Architect: Assess impact on architecture
   → Schema change needed? → Update ARCHITECTURE.md
   → New rule needed? → Update PROCESSING_RULES.md
   → Existing rule changed? → Version the rule
6. Developer: Implement the change
7. QA: Test the change + full regression (CRs have high regression risk)
8. Scrum Master: Verify DoD
```

---

## BUG FIX SPECIFIC PROCESS

When a Bug is reported:

```
1. BA: Reproduce the bug — document exact steps
2. BA: Root cause analysis — which file, line, SP, table?
3. BA: Severity assessment:
   → CRITICAL: Data corruption, wrong balances, pipeline crash
   → HIGH: Feature broken but workaround exists
   → MEDIUM: Cosmetic, performance, edge case
   → LOW: Minor inconvenience
4. Architect: Confirm the fix approach (prevent fixing symptom, not cause)
5. Developer: Write a failing test FIRST that reproduces the bug
6. Developer: Fix the code so the test passes
7. QA: Verify fix + regression
8. Scrum Master: Post-mortem for CRITICAL bugs — how to prevent recurrence
```

---

## HOTFIX SPECIFIC PROCESS

For production-critical issues only:

```
1. Scrum Master: Declares HOTFIX — all other work pauses
2. BA: Minimal analysis — what broke, what's the impact
3. Architect: Approve smallest safe fix (NO refactoring, NO enhancements)
4. Developer: Fix on hotfix branch from main
5. QA: Targeted test of the fix + smoke test
6. Deploy immediately
7. Merge hotfix back to main and any active feature branches
8. Post-mortem within 24 hours
```

---

## BACKLOG PRIORITIZATION MATRIX

| Priority | Criteria | Action |
|----------|----------|--------|
| P0 — Critical | Data corruption, security breach, system down | HOTFIX now |
| P1 — High | Core feature broken, blocking other work | Current sprint |
| P2 — Medium | Feature works but has issues | Next sprint |
| P3 — Low | Nice to have, minor improvement | Backlog |
| P4 — Wishlist | Future consideration | Icebox |

---

## CONTINUOUS IMPROVEMENT

This process document is a living document. After each sprint retrospective:
1. If a process step caused friction → simplify it
2. If a quality issue slipped through → add a checklist item
3. If a step was always skipped → remove it or make it mandatory with enforcement

The goal is a process that helps, not hinders. If it's not helping, change it.
