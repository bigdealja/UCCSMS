# Student Management System (web) — Phase 0 foundation

A modern, fast, web-based Student Management System to replace the legacy Aeorion
WinForms suite (SMS, Grade Import Utility, Timetable Generator). Self-hosted on your
institution's own servers and SQL Server, accessed securely over the internet.

This repository is the **Phase 0 foundation**: it compiles, has a valid database model
(EF Core migration included), a running API with auth/Swagger, and a working React UI.
It is the skeleton every later module plugs into — not the finished system.

## Architecture

```
Browser ──HTTPS──► nginx (reverse proxy, TLS)
                     ├─► React SPA (static bundle)
                     └─► /api ─► ASP.NET Core 8 API ─► SQL Server (your DB, EF Core)
                                          │
                                          ├─► Keycloak (OIDC SSO, shared with Moodle)
                                          ├─► MinIO (S3-compatible document storage)
                                          ├─► Moodle Web Services (enrolment + grade sync)   [later phase]
                                          └─► Sage 300 Web API over HTTPS (finance)           [later phase]
```

Everything runs on your servers via Docker Compose. nginx is the only
internet-facing entry point.

| Layer | Tech | Project |
|---|---|---|
| Frontend | React 18 + TypeScript + Vite | `web/` |
| API | ASP.NET Core 8 (controllers, JWT/OIDC, Swagger) | `src/SMS.Api` |
| Application | DTOs, use cases (grows per module) | `src/SMS.Application` |
| Domain | Entities + rules, from the reverse-engineered model | `src/SMS.Domain` |
| Infrastructure | EF Core + SQL Server, migrations, auditing, soft-delete | `src/SMS.Infrastructure` |
| Deploy | Docker Compose, Dockerfiles, nginx | `deploy/` |

## What's in Phase 0 (working today)

- **Domain model** drawn directly from the legacy databases: Campus, School, Programme,
  Term, Course, Student, Enrollment (with grades), StaffFaculty. Every record is audited
  (created/modified by+when) and **soft-deleted**, not hard-deleted.
- **API**: `GET /health`, Swagger UI at `/swagger`, `GET /api/students` (paged + search),
  `GET /api/students/{id}`, `GET /api/enrollments/by-term/{termId}`, and
  `POST /api/enrollments/undo-batch/{batchId}` — batch grade-import **undo**, a capability
  the old tool tracked internally but never exposed.
- **Auth** wired for Keycloak/OIDC (JWT bearer). Controllers are `[Authorize]`.
- **Frontend**: app shell + live Students page (paged, searchable, calls the API).
- **Deploy**: one `docker compose up` brings up DB, auth, storage, API, SPA and proxy.

## Lessons applied from the legacy apps (what we deliberately fixed)

| Legacy problem (found by reverse-engineering) | Fix here |
|---|---|
| Plaintext SQL credentials shipped in `*.exe.config` | Connection string only from env/secret file (`SMS_DB`); nothing in source |
| One shared `aeorionuser` across six databases | Per-service least-privilege DB users (set during deployment) |
| Sage 300 ERP called over plain HTTP | HTTPS required for all integrations |
| Unsigned, auto-updating ClickOnce | Containerized, versioned deploys behind your proxy |
| Audit limited to logins | Full create/modify audit + soft-delete on every entity |
| Grade import via 32-bit Jet/Excel, hand-typed named ranges | (Phase 1) ClosedXML + visual column mapping + CSV |
| Student "old ID / new ID" juggling | Single stable `StudentNumber` key |

## Run it

### Run without a database (demo/preview)

With no SQL Server connection string set, the API runs on an in-memory database and seeds demo
data — handy for a quick look:
```bash
cd src/SMS.Api && ConnectionStrings__Sms= ASPNETCORE_ENVIRONMENT=Development dotnet run   # http://localhost:5080
cd web && npm install && npm run dev                                                      # http://localhost:5173
```

### Local development (two terminals)
```bash
# 1) API  (needs a SQL Server; see appsettings.Development.json or set SMS_DB)
cd src/SMS.Api
dotnet run    # serves http://localhost:5080  (Swagger at /swagger)
```
```bash
# 2) Web
cd web
npm install
npm run dev   # serves http://localhost:5173, proxies /api to the API
```

Create/update the database schema:
```bash
dotnet ef database update -p src/SMS.Infrastructure -s src/SMS.Api
```

### On-premises deployment
```bash
cd deploy
cp .env.example .env     # set real passwords and URLs
docker compose up -d --build
```
Then put your TLS certificate in `deploy/certs/` and enable the `443` server block in
`deploy/nginx.conf`. Configure a Keycloak realm `sms` and a client `sms-api`.

## Roadmap (modules map 1:1 to the legacy system)

| Phase | Scope |
|---|---|
| **0 — Foundation** | Solution, auth, core model, API + SPA, deployment |
| **1 — Core SIS** ✅ | Students CRUD, Grades + modern Excel/CSV import with mapping, preview & batch undo |
| **2 — Moodle** ✅ | Course/enrolment provisioning + grade sync + shared SSO |
| **3 — Examinations** ✅ | Exam scheduling, question banks, exam assembly, result capture, post-to-gradebook (undoable). On-screen exam delivery is a later sub-phase. |
| **4 — Documents** ✅ | Versioned document store on MinIO/S3 (filesystem in dev), upload/version/download, per-student + categories. Automated PDF/Word *generation* is a later sub-phase. |
| **5 — Finance + Sage 300** | Charges, fees, payments, refunds, ACH; Sage AR sync over HTTPS |
| **6a — Grade-scheme engine** ✅ | UCC Examination Policy scales (Bachelors/Masters/Occupational), special grades, pass rules, credit-weighted GPA — configurable & versioned |
| **6b — Admissions / CRM lifecycle** ✅ | Leads → application → review → decision (second-person) → offer response → student; built-in CRM + public web capture + pluggable `ICrmProvider` |
| **7 — Exam expansion** ✅ | Rooms/venues, capacity-checked room allocation, invigilator assignment, special arrangements, automatic clash detection |
| **8 — Case management** ✅ | 14 configurable case types, working-day due dates, second-person approval, overdue/due-soon, dashboard, append-only history |
| **9 — AI assistant layer** ✅ | `IAiAssistant` (pluggable, off by default). (a) Admissions: recommends a category + flags missing docs, a human approves. (b) Staff/student Q&A grounded in the policy library + the asker's own records. |
| **10 — Notifications & KPIs** ✅ | Inbox + rule-based alerts (overdue cases, exam clashes), executive KPI dashboard across modules |
| **Grade governance** ✅ | Grade-change register (reason codes, original preserved, second-person approval), withheld grades, pre-publication reconciliation |
| **External examiners** ✅ | Register, conflict declarations (gating appointment), 11-stage assignment/package workflow, reports + action plans, time-limited examiner portal |
| **Question papers** ✅ | Expected-paper register, versions, vetting + external-review gate, approval/release, secure print runs, dispatch, return & witnessed destruction, emergency withdrawal |
| **Scripts & custody** ✅ | Script bundles with full chain of custody, scanning, issue-to-marker, marked uploads, retention + witnessed disposal |
| **Assessment operations register** ✅ | One record per sitting; milestones drive auto stage + status (ready/at-risk/overdue/blocked/complete) + needs-attention view |
| **Advisement & graduation** ✅ | Programme progress (credits earned/required, GPA, outstanding/failed courses) + graduation-eligibility verdict |
| **Course registration** ✅ | Course **sections** (capacity, instructor, open/closed), **prerequisites**, **registration holds** (financial/academic/…), student **add/drop** with capacity + automatic **wait-listing** and promotion |
| **Billing & student accounts** ✅ | **Invoices** (issue posts to the ledger), **payments**, **scholarships/aid/sponsor** credits, **instalment plans**, **late fees**, and **automatic financial holds** when an account is overdue (auto-released when cleared) — closes the loop with registration |
| **Curriculum & degree audit** ✅ | Programme **requirement groups** (all-of / credits-from), and a **degree audit** that measures a student's completed courses against them — per-group progress, what's left, and an eligible-to-graduate verdict |
| **Student self-service portal** ✅ | A student-facing dashboard — my schedule, grades, account balance + invoices (pay online), degree progress, holds, and notices — with **self-registration/drop** and online payment for one's own record |
| **Transcripts & academic standing** ✅ | Term-grouped transcript with **term GPA, cumulative GPA** and credits, derived **academic standing** (Good Standing / Dean's List / Probation / Suspension), an eligibility verdict, and an official **PDF** |
| **Academic calendar** ✅ | Dated term events (start/end, add/drop & withdrawal deadlines, exam period, holidays) that **enforce** registration and withdrawal windows — a drop after add/drop becomes a withdrawal (W); after the withdrawal deadline it's blocked |
| **Faculty workload & assignment** ✅ | Assign instructors to sections and see each instructor's **teaching load** per term (sections, credits, students, weekly contact hours) with an **overload** flag against a credit cap |
| **Course & instructor evaluations** ✅ | Configurable question set, **anonymous** per-section submissions (enrolment-checked, one per student), and results — per-question averages + 1–5 distribution and free-text comments |
| **Graduation & convocation** ✅ | Apply to graduate; automatic **clearance** (requirements, credits, CGPA, financial balance, holds); registrar approval (with override) that confers the award, issues a **certificate PDF**, and assigns graduands to a **convocation** |
| **Reports & analytics** ✅ | Institutional dashboard — enrolment by status/programme, grade distribution, academic standing, pass rates, admissions funnel, finance — with **CSV exports** (enrolment, pass rates, graduates) for accreditation/regulatory returns |
| **Exam-work payments (HR)** ✅ | Dated rate tables, work claims computed from rates, second-person approval, pluggable HR/payroll export |
| **Data migration toolkit** ✅ | Staged, idempotent Aeorion→new migration (SQL or CSV source): academic spine + finance ledger + admissions (leads/applications), reconciliation report, dry-run — see MIGRATION.md |
| **Student services** ✅ | Housing (assign/check-in/out), sports participation, chapel attendance + attendance-rate summary, confidential health visits (own permission, audit-logged) |
| **Attendance** ✅ | Daily class attendance per course/date (Present/Absent/Late/Excused), idempotent marking, student attendance-rate summary (excused excluded) |
| **Timetable** ✅ | Weekly class schedule (course × weekday × time × room × instructor) with a day-grid view |
| **Notices** ✅ | Announcements by audience (All/Students/Staff/Parents), pinned + expiring, audience-filtered active feed |
| **Teachers & staff** ✅ | Staff/faculty directory (number, name, department, title, status) |
| **Production hardening** ✅ | Structured logging, health probes, OpenTelemetry; TLS + security headers; file-based secrets; scheduled backups + restore; CI/CD image publish & gated deploy — see Operations below |
| **11 — Data migration + cutover** | Migrate from the current Aeorion databases |

## Moodle integration (Phase 2)

The SMS is the **system of record**; Moodle is kept in step with it.

- **Provision (SMS → Moodle)** — `POST /api/moodle/provision/{courseId}/{termId}` creates the
  Moodle course (if needed), ensures each registered student exists as a Moodle user, and
  enrols them. Moodle ids are stored back on `Student.MoodleUserId` / `Course.MoodleCourseId`.
- **Grade sync (Moodle → SMS)** — `POST /api/moodle/pull-grades/{courseId}/{termId}` pulls
  course grades and writes them to enrolments as **one undoable batch** (same `ImportBatchId`
  mechanism as the file import, so `undo-batch` reverses a Moodle sync too).
- **Connection check** — `GET /api/moodle/health`.
- **SSO** — Moodle users are created with `auth = oidc`; point Moodle's OIDC plugin at the
  same Keycloak realm as the API so one login spans both systems.

Config (never in source): `Moodle:BaseUrl` (https), `Moodle:Token` (a Moodle web-service
token), `Moodle:StudentRoleId`. Uses Moodle's REST API (`core_course_*`, `core_user_*`,
`enrol_manual_enrol_users`, `gradereport_user_get_grade_items`).

## Document management (Phase 4)

A versioned document store. Metadata and versions live in SQL Server; the bytes live in
**object storage** — MinIO/S3 in production, the local filesystem in dev/tests (no MinIO needed
to run locally). Pluggable via `Storage:Provider` (`FileSystem` | `S3`).

- `GET /api/documents?studentId=&category=` — list (per student and/or category).
- `POST /api/documents` (multipart) — upload a new document (title, category, optional student).
- `POST /api/documents/{id}/versions` (multipart) — add a new version (history is kept).
- `GET /api/documents/{id}/download?version=` — download a version (latest if omitted).
- `DELETE /api/documents/{id}` — soft-delete.

Each version records size + **SHA-256** for integrity. Categories: Transcript, AdmissionDocument,
IdDocument, Letter, Certificate, Receipt, Other. Config (secrets via env): `Storage:S3:{Endpoint,
Bucket,AccessKey,SecretKey}` — for on-prem MinIO, point at its endpoint with path-style addressing.

> Automated generation of PDFs/Word (transcripts, letters — the legacy iTextSharp/DocX feature)
> is scoped as a follow-on sub-phase.

## Audit log

An **append-only** audit trail, captured automatically — the EMS brief's "every change records who,
what, when, before and after; history cannot be edited or deleted".

- **Automatic change auditing** — an EF Core `SaveChanges` interceptor records a Create/Update/Delete
  `AuditEvent` for every entity change across the system (with the acting user and the changed
  properties' before → after values; soft-deletes are recorded as deletes; enums shown by name).
  No per-service code needed.
- **Access logging** — views/downloads of restricted records are logged explicitly (e.g. transcript
  downloads) via `IAuditLogger`.
- **Immutable & read-only** — audit events are never updated or deleted, and the API exposes only a
  read endpoint (`GET /api/audit`, permission `audit.read`, held by Admin, Registrar, Auditor).
- A React **Audit Trail** page provides a filterable, paged view.

## Roles & access (RBAC)

## Roles & access (RBAC)

Role-based access control with a configurable role→permission model.

- **Permission catalogue** (e.g. `students.write`, `admissions.decide`, `grades.change.approve`,
  `cases.approve`, `finance.post`, `admin.manage`) and **seeded roles** (Admin, Registrar,
  AdmissionsOfficer, ExaminationOfficer, Lecturer, Dean, FinanceOfficer, Student, Auditor).
- **Where roles come from** — the identity provider's token role claims (Keycloak) and/or DB
  `UserRoleAssignment` records. A claims transformation resolves the user's effective permissions
  on each request and adds them as claims.
- **Enforcement** — sensitive endpoints carry `[HasPermission("…")]`; a dynamic policy provider +
  authorization handler check the permission claim. In **Development the dev identity is `Admin`**,
  so everything works out of the box; production is governed by real roles.
- **Management** — `GET /api/access/me` (your roles + permissions, drives UI gating),
  and admin-only role/assignment management under `/api/access/*`. A React **Access & Roles** page.
- Scope: a `CampusId` on assignments lays the groundwork for campus/school row-level scoping.

> Production note: map your Keycloak realm roles to these role names (or assign via `/api/access`).

## Development auth

Every API endpoint is `[Authorize]`. In **Development with no Keycloak configured**, the API
auto-authenticates requests as a dev user so the UI works out of the box. Production always uses
real OIDC/JWT bearer tokens from Keycloak.

## Student finance & accounting integration (Phase 5)

The SMS keeps its **own authoritative ledger** (charges, payments, refunds, adjustments → a
running per-student balance) and, optionally, mirrors each entry to an external accounting system.

**The accounting integration is provider-agnostic.** Finance logic depends only on
`IAccountingProvider` — never on a specific vendor:

- `None` (default) — internal ledger only; posts nowhere external.
- `Sage300` — posts AR documents to Sage 300's Web API **over HTTPS** (the legacy app used plain
  HTTP; this doesn't).
- **To add QuickBooks, Xero, or any other system later:** implement `IAccountingProvider`
  (one class), register it in `DependencyInjection` under its name, and set
  `Accounting:Provider`. **No change to the finance module.**

API: `GET /api/finance/accounting/health`, `GET/POST /api/finance/fee-types`,
`GET /api/finance/students/{id}/statement`, `POST .../charges`, `POST .../payments`.
Config (secrets via env): `Accounting:Provider`, `Accounting:Sage300:{BaseUrl,Company,Username,Password}`.

## Gradebook (in-system, no external grade sheet)

Grades are entered and calculated **inside the system** — the external grade sheet is no longer
needed.

- **Assessment components** per course sitting (coursework items, mid-semester, end-of-semester),
  each with a weight toward the final 100% and a max mark.
- **Direct mark entry** against each component, per student, in an in-system grade sheet (students ×
  components). The system computes **coursework%**, **end-of-semester%** and **final%**, applies the
  policy **pass gate** (coursework ≥ 50% AND EOSA ≥ 50% AND overall pass mark) and derives the
  **letter grade** via the grade scheme.
- **Post to record** writes the computed coursework/final/letter onto each enrolment as one
  **undoable batch** (`GradeSource = "Gradebook"`), feeding transcripts, GPA, grade governance and
  Moodle — the same pipeline as every other grade source.
- **Import retained as a fallback** — the Grade Import (Excel/CSV with column mapping) remains for
  bulk or exceptional cases; direct entry is the primary path.
- **Moodle ↔ gradebook sync** — list a linked Moodle course's grade items
  (`GET /api/moodle/grade-items/{courseId}`), map each to a component
  (`POST /api/gradebook/components/{id}/map-moodle`), and pull activity marks into the gradebook
  (`POST /api/moodle/sync-gradebook/{courseId}/{termId}`) — Moodle raw marks are scaled to each
  component's max mark. So lecturers who mark in Moodle still land in the one gradebook; final grades
  also sync out via the Moodle module.

API under `/api/gradebook/*` (`components`, `marks`, `sheet`, `compute`, `post`). Entry needs
`grades.import`; reading needs `grades.read`. A React **Gradebook** page provides the grade sheet.

## Grading (UCC Examination Policy)

## Grading (UCC Examination Policy)

Grades follow the Examination Policy, as **configurable, versioned grade schemes** — not hard-coded.
Four scales are seeded (Bachelors, Masters, Occupational Associate, Occupational Diploma/Certificate),
each with percentage→letter bands, GPA quality points, and special grades (I, RE, DNS, W, WF, DEF, MED,
AM, EC). A programme's **level** selects its scheme by effective date.

- Pass rule (policy): coursework ≥ 50% AND end-of-semester ≥ 50% AND combined ≥ overall pass mark
  (50% undergraduate / Occupational, 60% Masters).
- GPA = Σ(quality points × credits) ÷ Σ(credits), excluding grades that don't count (e.g. `I`).
- `GET /api/grading/schemes`, `GET /api/grading/evaluate?programmeId=&coursework=&eosa=&final=`,
  `GET /api/grading/students/{id}/gpa`.

## Admissions & CRM (Phase 6b)

Covers the front of the student lifecycle per the UCC Admissions Policy, **as one module in the
platform** (no separate system):

- **Built-in CRM** — leads captured, qualified and converted. Your website posts leads directly to
  the public endpoint `POST /api/public/lead` (an in-house replacement for Mautic; an optional
  shared secret deters spam). No external marketing tool required.
- **Pluggable lead sync** — `ICrmProvider`: `BuiltIn` (default) or a generic **`Webhook`** that
  pushes leads to any external system (another CRM, an automation tool, a custom endpoint).
  Named vendor providers (Salesforce, HubSpot) can be added later without touching admissions logic.
- **Application lifecycle** — submit (automatic Offer of Admission), assign/review, document
  verification, **decision** with the policy's admission categories (Full Acceptance, Full-to-Core,
  Conditional Class 1/2, Mature Entrant, Provisional), **offer response** (accept/decline/defer),
  and **convert an accepted applicant into a Student** — joining admissions to registration.
- **Segregation of duties** — the officer who reviews an application cannot approve its decision
  (second-person approval), per the Admissions Policy and the EMS brief.

API under `/api/admissions/*` (leads, applications, decision, offer-response, convert-to-student)
and `POST /api/public/lead`. Config: `Crm:Provider`, `Crm:CaptureSecret`, `Crm:Webhook:Url`.

## AI assistant (Phase 9 — admissions)

AI automates the lead-to-admit paperwork the Admissions Policy describes (today staff retype
application data into spreadsheets), under a strict rule from both policies: **AI recommends, a
human decides.**

- **Pluggable & off by default** — `IAiAssistant`: `None` (default) or `OpenAiCompatible` (OpenAI,
  Azure OpenAI, or a self-hosted model gateway). Enabled only when `Ai:Enabled=true`
  (data-protection approval); the API key is an environment secret, never in source.
- **Advisory recommendation** — `POST /api/admissions/applications/{id}/ai-recommend` judges the
  applicant against the policy's admission categories (Full Acceptance, Full-to-Core, Conditional
  Class 1/2, Mature Entrant, Provisional) and flags missing documents. It is stored as an
  `AdmissionRecommendation` for audit and **never changes the decision**.
- **Graceful fallback** — with AI disabled, a deterministic rule-based recommendation is produced,
  so the feature works with or without a model.
- A human then approves through the existing **second-person** `/decision` workflow.

`GET /api/admissions/ai/health` reports the provider and whether it's configured.

## Exam scheduling (Phase 7)

Extends the Examinations module with the EMS brief's timetabling capabilities:

- **Rooms / venues** per campus with capacity; **room allocation** to exams (rejected if seats
  exceed capacity).
- **Invigilator assignment** (chief/assistant) to exams.
- **Special arrangements** per student (extra time, separate room, reader, scribe, assistive
  technology, rest breaks, large print) — approved, and **extra time extends that student's
  effective exam window** for clash checking.
- **Automatic clash detection** across a term's scheduled exams:
  student overlaps, double-booked rooms, double-booked invigilators, over-capacity sittings, and
  too many exams a day (configurable limit). Each clash is an Error or Warning with a description.

API under `/api/examscheduling/*` (rooms, allocate-room, invigilators, arrangements,
`clashes/{termId}`). A React **Exam Scheduling** page manages rooms and runs the clash check.

## Case management (Phase 8)

The staff-work backbone from the EMS brief: every query, appeal, grade amendment, irregularity,
remark, etc. is a tracked case.

- **14 configurable case types** seeded (Query, Grade Amendment, Add/Drop, Alternative Request,
  Resit Request, Clash Form, EE Recruitment/Contract, Irregularity, Coursework Breach, Appeal,
  Committee Action Item, Script Remark, Script Review, Change of Exam Location) — each with a
  working-day turnaround and whether it needs second-person approval.
- **Due dates in working days** (weekends skipped); **overdue** and **due-soon** are computed from
  the dates, never typed in.
- **Second-person approval** on sensitive types — the approver cannot be the raiser or assignee.
- **Append-only history** of every note, assignment, approval, resolution and cancellation.
- **Dashboard** (open / overdue / due-soon / pending approval, and counts by type) and list filters.

API under `/api/cases/*` (types, dashboard, list, create, notes, assign, approve, resolve, cancel,
link). A React **Cases** page with the dashboard, intake form and work list.

## Notifications & dashboard (Phase 10)

The glue that surfaces work across modules — the EMS principle that alerts and reports are worked
out from records, not typed in.

- **Notifications inbox** (personal + broadcast), with read/unread.
- **Rule-based alert generation** — `POST /api/notifications/run-alerts` scans for overdue open
  cases and exam clashes in active terms and files inbox alerts. It **dedupes** against unread
  alerts for the same record, so it is safe to run on a schedule (a background job in production).
- **Executive KPI dashboard** — `GET /api/metrics/overview`: students by status, admissions funnel
  (leads, applications, enrolled, conversion rate), open/overdue cases, exams scheduled + clashes,
  and the finance ledger balance — all computed live from records.
- The React home page shows the KPI tiles and the notifications panel.

## Staff & student Q&A assistant (Phase 9b)

A grounded question-answering assistant for staff and students, reusing the pluggable
`IAiAssistant` (off by default).

- **Grounded only** — it answers from (1) a managed **knowledge/policy library** (seeded from the
  UCC policies already encoded: pass rules, GPA, re-sit/Incomplete, admission categories, deferral,
  special arrangements, case turnaround) and (2) the **asker's own record facts** (GPA, account
  balance, upcoming exams, open cases) when a student id is supplied. It never invents policy,
  grades, balances or decisions, and directs unknowns to the relevant office.
- **Works with AI on or off** — with AI enabled the model answers from the supplied context; with
  AI disabled a deterministic answer is assembled from the same context.
- **Audited** — every question and answer is logged (data protection).

API: `POST /api/assistant/ask` (question + optional studentId), `GET/POST /api/assistant/articles`
(manage the policy library). A React **Assistant** page provides the chat UI.

> Production note: RBAC must ensure a student can only request their own record facts.

## Grade governance

Controls on changing and publishing grades, from both policy documents:

- **Grade-change register** — a change captures the **original** letter/mark (never overwritten)
  and the proposed values with a **reason code** (clerical error, re-mark, appeal, late coursework,
  incomplete cleared, integrity outcome). The enrolment grade changes only on approval; after an
  error you raise a new request (a new version), never edit history.
- **Second-person approval** — the approver cannot be the proposer. On approval the change is
  applied under a traceable batch id (the same mechanism as imports/Moodle/exam posting).
- **Withheld grades** — a grade can be withheld pending an integrity case (linked by case id) and
  released later.
- **Pre-publication reconciliation** — `GET /api/gradegovernance/pre-publication/{termId}` flags
  ungraded enrolments, withheld grades and pending grade-change requests before a term's results
  are released.

API under `/api/gradegovernance/*`. A React **Grade Governance** page manages the register and
runs the pre-publication check.

## PDF generation

Official documents are generated from data already in the system (QuestPDF):

- **Transcript** — `GET /api/pdf/transcript/{studentId}`: student details, a table of courses
  (code, title, term, credits, grade) and the cumulative GPA from the grade engine.
- **Acceptance letter** — `GET /api/pdf/acceptance-letter/{applicationId}`: a templated offer
  letter naming the programme, intake term and admission category, with the application reference.

Linked from the Students list (Transcript) and the Admissions page (Letter, for accepted
applications). More templates (certificates, enrolment letters) plug into the same `PdfService`.

> **Licensing:** QuestPDF is used under its free **Community** licence (set in code). Institutions
> above QuestPDF's revenue threshold must obtain a QuestPDF **Professional** licence.

## External examiner management

Covers the external-examiner lifecycle from the EMS brief:

- **Register** of external examiners with institution, appointment and contract reference.
- **Conflict-of-interest declaration** — recorded per examiner; **appointment is blocked** until a
  declaration is on file, and blocked entirely if a conflict is declared.
- **11-stage assignment/package workflow** (Nominated → ConflictCheck → Appointed → ContractIssued
  → ContractSigned → PackagePreparation → PackageDispatched → UnderReview → ReportReceived →
  ActionPlan → Completed, plus Cancelled); stages only move forward.
- **Reports + action plans** — examiners submit a report (advancing the stage); Deans/HODs attach an
  action plan with an owner and corrective actions.
- **Time-limited examiner portal** — a token (default 30 days) lets an external examiner view their
  own assignments at `GET /api/examinerportal/{token}` without a staff account.

Management API under `/api/examiners/*` (permission `examiners.manage`: Registrar, Examination
Officer, Dean, Admin). A React **External Examiners** page drives it.

## Question-paper lifecycle

Secure management of exam papers from the EMS brief:

- **Register of expected papers** per course sitting with a submission deadline; **overdue** and
  **at-risk** are computed from the deadline.
- **Versioned submission** (links to the stored file); a submission moves a paper from Expected to
  Submitted.
- **Workflow with gates** (forward-only): Submitted → UnderVetting → *ExternalReview* → Approved →
  Released. **Approval is blocked until external review** when the paper requires it.
- **Secure print runs** — copies + spares, storage reference; printing is blocked until Released.
- **Dispatch**, then **return of unused copies** and **witnessed destruction** (destruction is
  blocked until the return is recorded).
- **Emergency withdrawal** at any stage, with a reason.

Management API under `/api/questionpapers/*` (permission `papers.manage`: Examination Officer,
Registrar, Admin). A React **Question Papers** page drives the lifecycle.

## Scripts & custody

Post-exam chain of custody from the EMS brief (the counterpart to question papers):

- **Script bundles** created from an exam, with a script count and a current custodian; creation
  logs a 'Collected' custody event.
- **Chain of custody** — every handover, scan, issue-to-marker, marked upload, return, retention and
  disposal appends an append-only `CustodyEvent` (from → to custodian, by whom, notes).
- **Scanning** records a scan batch (shared collection reference for lecturers) and advances status.
- **Issue to markers** and **marked-script uploads** (links to the Documents store).
- **Retention + witnessed disposal** — a retention date is set; **disposal is blocked until the
  retention date has passed** and requires a named witness.

Management API under `/api/scripts/*` (permission `scripts.manage`: Examination Officer, Registrar,
Admin), including `GET /api/scripts/{id}/chain` for the custody trail. A React **Scripts & Custody**
page drives it.

## Assessment operations register

The operational heartbeat from the EMS brief — "where is every sitting":

- **One record per exam sitting** with a due date and ordered milestones: ScriptsCollected → Marked
  → GradeSheetReturned → Entered → SentToDean → Vetted → Published. Milestones are **sequential**
  (the prior one must be complete).
- **Stage and status are computed, not typed** — stage is the furthest milestone; status is
  **Complete** (published), **Overdue** (past due, unpublished), **AtRisk** (due within 3 days),
  **Blocked** (an exception is on file), or **InProgress / NotStarted**.
- **Needs-attention** view lists overdue, at-risk and blocked sittings; exceptions and late reasons
  are captured per sitting.

API under `/api/assessmentops/*` (permission `exams.manage`). A React **Assessment Ops** page shows
the register with a needs-attention filter.

## Advisement & graduation check

Student academic progression against the programme curriculum:

- **Progress** — `GET /api/advisement/students/{id}/progress`: measures a student against their
  programme's courses and credit requirement using the policy grade scheme — **credits earned**,
  **completed / outstanding / failed** courses, and **GPA**. A course counts as passed when its
  letter grade is a pass in the scheme.
- **Graduation check** — `GET /api/advisement/students/{id}/graduation-check`: an eligibility verdict
  (eligible only when credits are met, no courses are outstanding, and GPA ≥ the minimum — 2.0
  undergraduate / Occupational, 3.0 Masters), with the reasons when not.

Permission `students.read`. A React **Advisement** page shows the credit/GPA/outstanding summary,
the graduation verdict, and the completed/outstanding course lists.

## Exam-work payments & HR integration

Payment authorisation for exam work (marking, invigilation, external examining), from the EMS brief:

- **Dated rate tables** — a `PayRate` per work type with an effective date; the **effective rate** is
  the latest on or before the claim date.
- **Work claims** — computed from the effective rate (amount = units × rate), with completion
  evidence; a claim is submitted, **approved by a second person** (not the submitter), then exported.
- **Provider-agnostic HR/payroll export** — `IHrProvider`: `None` (internal record only) or a generic
  **`Webhook`** that posts approved claims to any HR/payroll/Finance system. Named vendor providers
  can be added later without touching the payroll logic.

API under `/api/payroll/*` (permission `payroll.manage`: Registrar, Finance Officer, Admin). Config:
`Hr:Provider`, `Hr:Webhook:Url`. A React **Exam-Work Pay** page manages rates and claims.

## Student services

The non-academic side of student life carried over from the legacy system, as one Student Services area:

- **Housing** — `POST /api/student-services/housing` assigns a hall + room (optionally per term);
  `…/{id}/check-in` and `…/{id}/check-out` move the assignment through
  `Assigned → CheckedIn → CheckedOut` with timestamps.
- **Sports** — `POST /api/student-services/sports` records a student's participation (sport, team,
  role, season).
- **Chapel attendance** — `POST /api/student-services/chapel` records presence per event/date
  (idempotent upsert on student+event+date); `GET /api/student-services/chapel/{id}/summary`
  returns attended/total and the **attendance rate**.
- **Health visits** — `POST /api/health/visits` records a visit. Health records are **confidential by
  default**, gated by their **own** `health.manage` permission (separate from `studentservices.*`),
  and every read/write is captured by the audit layer.

Permissions: `studentservices.read` / `studentservices.manage` (Registrar, Admin) and
`health.manage` (Admin). A React **Student Services** page covers housing, sports, chapel and health.

## Data migration
Legacy source databases on the current SQL Server: `AEORIONSMS_UCC`, `ASM_UCC`,
`SMS_Apply`, `NCUChapel`. The reverse-engineered table and stored-procedure names give a
direct source→target mapping; migration is built as its own phase, running old and new in
parallel until cutover.

The toolkit (`tools/SMS.Migration`, see **MIGRATION.md**) is a staged, idempotent, dry-runnable
loader with a reconciliation report. It migrates the academic spine (campuses → schools →
programmes → terms → courses → students → enrolments) plus **finance history** (fee types and the
student ledger, with charge/payment signs normalised and insert-once de-duplication) and
**admissions history** (leads and applications, applications linked back to their lead). The source
is pluggable — the live Aeorion SQL Server (`SqlLegacySource`, with overridable per-table queries)
or exported CSVs (`CsvLegacySource`) for an offline run.

## Course registration

The academic spine: students register into **sections** of a course each term, with the controls a
university needs (API under `/api/registration/*`, React **Registration** page under *Academics*):

- **Sections** — `GET/POST /api/registration/sections` manage per-term offerings (section code,
  capacity, instructor, open/closed); the list shows live seats and wait-list counts, and
  `…/sections/{id}/roster` gives the class roster.
- **Prerequisites** — `POST /api/registration/prerequisites`; a student can't register for a course
  until the prerequisite course is **Completed**.
- **Registration holds** — `POST /api/registration/holds` (Financial/Academic/Documents/Conduct/…)
  **block** registration until released; the registrar releases them per student.
- **Add / drop** — `POST /api/registration/register` enrols into a section, or **wait-lists** when
  it's full; `…/drop` drops and **auto-promotes** the earliest wait-listed student into the freed
  seat. A student can't double-register the same course in a term. Enrollments now carry their
  `CourseSectionId`, so the timetable, attendance and rosters all key off the section.

Permissions: `registration.read` (view), `registration.write` (add/drop — students self-serve),
`registration.manage` (sections, prerequisites, holds). This replaces the former "Registration —
coming soon" placeholder.

## Reports & analytics

Institutional reporting over the live data (API under `/api/reports/*`, React **Reports & Analytics**
page). Read-only aggregation, no new tables:

- **Overview** — `GET /api/reports/overview` returns headcounts (total/active/graduates), students by
  status, active enrolment by programme, grade distribution, academic-standing summary, **pass rates
  by course**, the **admissions funnel** (leads → applications → accepted → enrolled + conversion) and a
  **finance summary** (charges, payments, outstanding balance, students with holds).
- **CSV exports** — `…/export/enrolment.csv`, `…/export/pass-rates.csv`, `…/export/graduates.csv` for
  accreditation / regulatory returns.

Permission `reports.read` (Registrar, Dean, Examination Officer, Finance Officer, Auditor, Admin). The
dashboard renders the figures as tiles and bar charts.

## Graduation & convocation

The capstone of the student lifecycle (API under `/api/graduation/*` + `/api/pdf/certificate/{id}`,
React **Graduation** page):

- **Apply** — `POST /api/graduation/apply` opens a graduation application for a term (one active per
  student). Students can self-apply (`graduation.apply`).
- **Clearance** — `GET /api/graduation/students/{id}/clearance` runs the checks, reusing the existing
  services: **requirements met** (degree audit), **credits**, **CGPA** vs the level minimum,
  **financial** balance ≤ 0, and **no active holds** — each a pass/fail line.
- **Approve & confer** — `…/applications/{id}/approve` requires a full clearance (a registrar can
  `?force=true` to override); it issues a **certificate number**, records the CGPA, and sets the
  student to Graduated. `…/decline` records a decline.
- **Convocation** — `…/convocations` schedule ceremonies and `…/assign` approved graduands to one.
- **Certificate** — `/api/pdf/certificate/{id}` produces a landscape PDF award certificate.

Permissions: `graduation.read` (Registrar, Dean, Student-own, Auditor, Admin), `graduation.manage`
(approve/decline/convocation), `graduation.apply` (Student).

## Course & instructor evaluations

End-of-term student surveys per section (API under `/api/evaluations/*`, React **Evaluations** page):

- **Question set** — `GET/POST /api/evaluations/questions` manage a configurable set of 1–5 **rating**
  and free-**text** questions.
- **Submission** — `POST /api/evaluations/sections/{id}/submit` records an **anonymous** response: the
  student must be enrolled in the section and can submit only once. Anonymity is structural — answers go
  in `EvaluationResponse`/`EvaluationAnswer` with no student link, while a separate
  `EvaluationCompletion` row records *who* submitted (for the one-per-student check only), so answers
  can't be traced back.
- **Results** — `GET /api/evaluations/sections/{id}/results` returns per-question **averages** and the
  **1–5 distribution** for ratings, the **comments** for text questions, the response count and an
  overall average, with the section's instructor.

Permissions: `evaluations.read` (Registrar, Dean, Teacher, Admin), `evaluations.manage` (question set),
`evaluations.submit` (Student). The questions endpoint is open to any authenticated user so the form
can render.

## Faculty workload & section assignment

Teaching assignments and load, built on course sections + the staff directory (API under
`/api/faculty/*`, React **Faculty Workload** page):

- **Assign** — `POST /api/faculty/assign` sets (or clears) a section's instructor; the assignment
  screen lists every section with a staff dropdown.
- **Workload** — `GET /api/faculty/workload?termId=` reports each instructor's load for the term:
  sections taught, **teaching credits**, enrolled **students**, and **weekly contact hours** (from the
  timetable), with an **overload** flag when credits exceed the configurable cap (default 12).

Permission `workload.read` (Registrar, Dean, Teacher, Admin) / `workload.manage` (Registrar, Dean,
Admin). No schema change — it keys off `CourseSection.StaffFacultyId` and the timetable.

## Academic calendar

Dated term events, and the deadlines that actually gate registration (API under `/api/calendar/*`,
React **Academic Calendar** page):

- **Events** — `GET/POST/DELETE /api/calendar` manage a term's calendar: term start/end, **add/drop
  deadline**, **withdrawal deadline**, exam period, holidays, or other events.
- **Window** — `GET /api/calendar/window/{termId}` reports whether registration (add/drop) and
  withdrawal are currently open, with the deadlines.
- **Enforcement** — the registration workflow consults the calendar: registering after the add/drop
  deadline is blocked; a drop **after** add/drop but **within** the withdrawal window is recorded as a
  **Withdrawal (W)** instead of a drop; a drop after the withdrawal deadline is blocked. A term with no
  configured deadline is unrestricted (back-compatible).

Permission `calendar.read` (all staff + students) / `calendar.manage` (Registrar, Dean, Admin).

## Transcripts & academic standing

A full academic record built from the gradebook and the configurable grade schemes (API under
`/api/academic-record/*` and the existing `/api/pdf/transcript/{id}`, React **Transcript** page):

- **Term-grouped transcript** — each term's courses with credits, letter grade and quality points,
  the **term GPA**, the running **cumulative GPA (CGPA)** and credits to date.
- **Academic standing** (derived, thresholds configurable) — **Good Standing** (CGPA ≥ 2.0),
  **Dean's List** (a strong term), **Academic Probation** (CGPA below the minimum), **Academic
  Suspension** (CGPA below 1.0, or a second consecutive probation term) — computed per term and as a
  current standing.
- **Eligibility** verdict (credits + CGPA vs the programme minimum) and an official **PDF transcript**
  (QuestPDF) carrying the term breakdown, GPA progression and standing.

Permission `transcripts.read` (Registrar, Dean, Student for their own, Auditor, Admin); the PDF uses
`pdf.generate`. GPA uses each programme level's active grade scheme's quality points — nothing is
hard-coded.

## Student self-service portal

The student-facing side (API under `/api/portal/*`, React **My Portal** page), aggregating the
other modules into one dashboard a student sees for themselves:

- `GET /api/portal/me` resolves the signed-in student (by student number) and returns their portal;
  `GET /api/portal/{id}` serves a specific student (staff/advisors, and the demo admin's
  *view-as-student* selector).
- The view: profile, **account balance + holds** (with a blocking banner), **credits earned /
  required** and **graduation eligibility**, **my schedule** for the active term, **open sections to
  register**, **my grades**, **my invoices**, and **student notices**.
- Self-service actions: `…/register` and `…/drop` (course add/drop, subject to the same holds,
  prerequisites, capacity and wait-listing as staff registration) and `…/pay` (pay an invoice online —
  which, when it clears an overdue account, auto-releases the financial hold and unblocks registration).

Permission `portal.use` (Student, Admin). Per-user login is enforced in production via Keycloak; the
demo signs in as Administrator and offers a *view-as-student* selector.

## Curriculum & degree audit

Structured programme requirements and a "what's left to graduate" audit (API under
`/api/degree-audit/*`, React **Degree Audit** page under *Academics*):

- **Requirement groups** — `POST /api/degree-audit/requirements` defines a group on a programme:
  **AllOf** (every listed course required) or **CreditsFrom** (N credits from a pool, e.g. electives).
- **Audit** — `GET /api/degree-audit/students/{id}` measures the student's **Completed** courses against
  their programme's groups: per-group credits done vs required, which courses are done and which
  **remain**, overall credits, whether **all requirements are met**, and an **eligible-to-graduate**
  verdict. (Complements the Advisement page's GPA/graduation check with the detailed curriculum
  breakdown.)

Permissions: `curriculum.read` (view) / `curriculum.manage` (edit requirements; Registrar, Dean, Admin).

## Billing & student accounts

Student financial accounts on top of the finance ledger (API under `/api/billing/*`, React
**Student Accounts** page under *Student Services*):

- **Invoices** — `POST /api/billing/invoices` then `…/{id}/issue` (posts the total to the ledger);
  `…/{id}/pay` records a payment and moves the invoice Draft → Issued → PartlyPaid → Paid, or Overdue
  past the due date.
- **Scholarships / aid / sponsors** — `POST /api/billing/scholarships` credits the account.
- **Instalment plans** — `POST /api/billing/plans` splits a balance into dated instalments;
  `…/installments/{id}/pay` posts each payment and completes the plan when all are paid.
- **Late fees** — `POST /api/billing/late-fee`.
- **Automatic financial holds** — every billing action re-evaluates the account: an overdue invoice or
  instalment places an `AUTO` **financial registration hold** (which blocks course registration), and
  it is **released automatically** when the account is brought current. `…/evaluate-holds` re-checks
  on demand. `GET /api/billing/students/{id}/account` returns the whole picture (balance, invoices,
  scholarships, plans, holds).

Permissions: `billing.read` (view — students see their own), `billing.manage` (Finance Officer/Admin).

## School operations (attendance, timetable, notices, teachers)

A set of day-to-day school modules (API under the paths shown; React pages under the sidebar's
**Academics** and **People & Comms** sections):

- **Attendance** — `POST /api/attendance/mark` records a roster for a course on a date
  (Present/Absent/Late/Excused), idempotent per student+course+date;
  `GET /api/attendance/student/{id}/summary` gives the attendance rate (excused excluded from the
  denominator). Permissions `attendance.read` / `attendance.manage`.
- **Timetable** — `GET/POST /api/timetable` manage weekly class slots (course, weekday, start/end,
  room, instructor); the page shows a Monday–Friday grid. Permissions `timetable.read` / `timetable.manage`.
- **Notices** — `GET /api/notices` returns the active, audience-filtered feed (pinned first, expired
  hidden); `POST /api/notices` publishes to All/Students/Staff/Parents. Permissions `notices.read` /
  `notices.manage`.
- **Teachers & staff** — `GET/POST/PUT /api/staff` manage the faculty directory. Permissions
  `staff.read` / `staff.manage`.

A **Teacher** role (students/grades/attendance/timetable/notices) was added; full per-user login is
enforced in production via Keycloak, and the demo signs in as Administrator and shows every screen.

## Operations (production hardening)

Everything below runs on your own servers via `deploy/docker-compose.yml`; `nginx` is the only
internet-facing service.

### Observability
- **Structured logging** — Serilog; human-readable in Development, **compact JSON** in Production
  (ready for Loki/ELK/any shipper), enriched with a `service` field and one line per request.
- **Health probes** — `/health/live` (liveness, no dependencies) and `/health/ready` (readiness,
  checks the database). Wire these to container/orchestrator probes; `proxy` exposes `/health`.
- **Tracing & metrics** — OpenTelemetry over OTLP, **off until** you set `OTEL_EXPORTER_OTLP_ENDPOINT`
  (or `Otel:Endpoint`), so it's vendor-neutral — point it at Jaeger/Tempo/Prometheus/Grafana/etc.

### TLS & security headers
`deploy/nginx.conf` redirects HTTP→HTTPS, terminates TLS 1.2/1.3, and sends HSTS, CSP,
`X-Frame-Options`, `X-Content-Type-Options`, `Referrer-Policy`, COOP and `Permissions-Policy`.
Get a certificate with `deploy/gen-selfsigned-cert.sh` (quick start) or Let's Encrypt / your PKI
(see `deploy/certbot/README.md`). The API honours `X-Forwarded-Proto` from the proxy.

### Secrets
Never commit secrets. Configure them one of three ways, in increasing order of safety:
1. `deploy/.env` (copy from `deploy/.env.example`) — simplest.
2. **Docker/Kubernetes secrets** mounted at `/run/secrets` — the API reads them via .NET KeyPerFile
   (file name = config key, `__` nests). See `deploy/docker-compose.secrets.yml`.
3. An external manager (Vault, cloud secret store, institution KMS) projecting files/env.

### Backups
`db-backup` and `storage-backup` sidecars take daily SQL Server `.bak` dumps and MinIO mirrors,
with retention `BACKUP_RETENTION_DAYS`. Restore and verify steps: `deploy/backup/README.md`.

### CI/CD
- **CI** (`.github/workflows/ci.yml`) — builds and tests backend + frontend on every push/PR.
- **CD** (`.github/workflows/cd.yml`) — on `main` and `v*.*.*` tags, builds and pushes the API and
  web images to **GHCR** (tagged by SHA + semver + `latest`). An optional `deploy` job, gated by the
  `production` GitHub Environment (add required reviewers) and the `DEPLOY_ENABLED` repo variable,
  SSHes to the on-prem host, pulls the SHA-pinned images, rolls `docker compose up -d`, and
  smoke-checks `/health`. Deploy secrets: `DEPLOY_HOST`, `DEPLOY_USER`, `DEPLOY_SSH_KEY`,
  `DEPLOY_KNOWN_HOSTS`, `DEPLOY_PATH`, `DEPLOY_PUBLIC_URL`.
