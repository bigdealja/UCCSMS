import React, { useEffect, useMemo, useState } from 'react'
import ReactDOM from 'react-dom/client'
import { BrowserRouter, HashRouter, Routes, Route, NavLink } from 'react-router-dom'
import { api } from './api'
import { installDemoMock } from './demo/installMock'
import { ErrorBoundary, DemoBadge } from './demo/DemoChrome'
import StudentsPage from './pages/StudentsPage'
import AdmissionsPage from './pages/AdmissionsPage'
import DashboardPage from './pages/DashboardPage'
import AnalyticsPage from './pages/AnalyticsPage'
import AssistantPage from './pages/AssistantPage'
import AccessPage from './pages/AccessPage'
import AuditPage from './pages/AuditPage'
import MigrationPage from './pages/MigrationPage'
import NotificationBell from './components/NotificationBell'
import ScholarshipsPage from './pages/ScholarshipsPage'
import StudentForm from './pages/StudentForm'
import AdvisementPage from './pages/AdvisementPage'
import StudentServicesPage from './pages/StudentServicesPage'
import GradeImportPage from './pages/GradeImportPage'
import MoodlePage from './pages/MoodlePage'
import ExamsPage from './pages/ExamsPage'
import ExamSchedulingPage from './pages/ExamSchedulingPage'
import ExaminersPage from './pages/ExaminersPage'
import QuestionPapersPage from './pages/QuestionPapersPage'
import ScriptsPage from './pages/ScriptsPage'
import AssessmentOpsPage from './pages/AssessmentOpsPage'
import CasesPage from './pages/CasesPage'
import DocumentsPage from './pages/DocumentsPage'
import FinancePage from './pages/FinancePage'
import PayrollPage from './pages/PayrollPage'
import GradingPage from './pages/GradingPage'
import GradebookPage from './pages/GradebookPage'
import GradeGovernancePage from './pages/GradeGovernancePage'
import AttendancePage from './pages/AttendancePage'
import TimetablePage from './pages/TimetablePage'
import RegistrationPage from './pages/RegistrationPage'
import BillingPage from './pages/BillingPage'
import DegreeAuditPage from './pages/DegreeAuditPage'
import TranscriptPage from './pages/TranscriptPage'
import GraduationPage from './pages/GraduationPage'
import ThesisPage from './pages/ThesisPage'
import CalendarPage from './pages/CalendarPage'
import FacultyWorkloadPage from './pages/FacultyWorkloadPage'
import EvaluationsPage from './pages/EvaluationsPage'
import StudentPortalPage from './pages/StudentPortalPage'
import NoticesPage from './pages/NoticesPage'
import NotificationsPage from './pages/NotificationsPage'
import TeachersPage from './pages/TeachersPage'
import ApplyPage from './pages/ApplyPage'
import PayPage from './pages/PayPage'
import './index.css'

/** Shape of GET /api/access/me — drives every bit of UI gating below. */
type Me = {
  user: string | null
  roles: string[]
  permissions: string[]
  devAuth: boolean
  impersonatableRoles: string[]
}

/** A permission requirement: a single key, or any-of a list, or undefined = always visible. */
type Perm = string | string[] | undefined

type NavItem = { to: string; label: string; perm?: Perm; end?: boolean; element: React.ReactElement }
type NavSection = { title: string; items: NavItem[] }

/**
 * Single source of truth for the sidebar AND the routes. Each entry carries the permission that
 * gates it, so a menu item and its page can never drift apart: hide the link, guard the route,
 * both read the same rule. `perm` undefined means "any authenticated user".
 */
const NAV: NavSection[] = [
  { title: 'Main', items: [
    { to: '/', label: 'Dashboard', end: true, element: <DashboardPage /> },
    { to: '/portal', label: 'My Portal', perm: 'portal.use', element: <StudentPortalPage /> },
  ]},
  { title: 'Admissions & Students', items: [
    { to: '/admissions', label: 'Admissions & CRM', perm: 'admissions.read', element: <AdmissionsPage /> },
    { to: '/students', label: 'Students', perm: 'students.read', element: <StudentsPage /> },
    { to: '/advisement', label: 'Advisement', perm: 'curriculum.read', element: <AdvisementPage /> },
    { to: '/degree-audit', label: 'Degree Audit', perm: 'curriculum.read', element: <DegreeAuditPage /> },
    { to: '/transcript', label: 'Transcript', perm: 'transcripts.read', element: <TranscriptPage /> },
    { to: '/graduation', label: 'Graduation', perm: 'graduation.read', element: <GraduationPage /> },
    { to: '/thesis', label: 'Thesis Supervision', perm: 'thesis.read', element: <ThesisPage /> },
  ]},
  { title: 'Academics', items: [
    { to: '/gradebook', label: 'Gradebook', perm: 'grades.read', element: <GradebookPage /> },
    { to: '/grade-import', label: 'Grade Import', perm: 'grades.import', element: <GradeImportPage /> },
    { to: '/registration', label: 'Registration', perm: 'registration.read', element: <RegistrationPage /> },
    { to: '/grading', label: 'Grade Schemes', perm: 'grades.read', element: <GradingPage /> },
    { to: '/grade-governance', label: 'Grade Governance', perm: ['grades.change.propose', 'grades.change.approve'], element: <GradeGovernancePage /> },
    { to: '/evaluations', label: 'Evaluations', perm: ['evaluations.read', 'evaluations.submit', 'evaluations.manage'], element: <EvaluationsPage /> },
    { to: '/timetable', label: 'Timetable', perm: 'timetable.read', element: <TimetablePage /> },
    { to: '/calendar', label: 'Academic Calendar', perm: 'calendar.read', element: <CalendarPage /> },
    { to: '/attendance', label: 'Attendance', perm: 'attendance.read', element: <AttendancePage /> },
  ]},
  { title: 'Examinations', items: [
    { to: '/exams', label: 'Examinations', perm: 'exams.manage', element: <ExamsPage /> },
    { to: '/exam-scheduling', label: 'Exam Scheduling', perm: 'exams.schedule', element: <ExamSchedulingPage /> },
    { to: '/examiners', label: 'External Examiners', perm: 'examiners.manage', element: <ExaminersPage /> },
    { to: '/question-papers', label: 'Question Papers', perm: 'papers.manage', element: <QuestionPapersPage /> },
    { to: '/scripts', label: 'Scripts & Custody', perm: 'scripts.manage', element: <ScriptsPage /> },
    { to: '/assessment-ops', label: 'Assessment Ops', perm: 'exams.manage', element: <AssessmentOpsPage /> },
  ]},
  { title: 'Student Services', items: [
    { to: '/student-services', label: 'Student Services', perm: 'studentservices.read', element: <StudentServicesPage /> },
    { to: '/documents', label: 'Documents', perm: 'documents.read', element: <DocumentsPage /> },
    { to: '/cases', label: 'Cases', perm: 'cases.read', element: <CasesPage /> },
    { to: '/finance', label: 'Finance', perm: 'finance.read', element: <FinancePage /> },
    { to: '/billing', label: 'Student Accounts', perm: 'billing.read', element: <BillingPage /> },
    { to: '/scholarships', label: 'Scholarships & Aid', perm: 'scholarships.read', element: <ScholarshipsPage /> },
    { to: '/payroll', label: 'Exam-Work Pay', perm: 'payroll.manage', element: <PayrollPage /> },
  ]},
  { title: 'People & Comms', items: [
    { to: '/teachers', label: 'Teachers & Staff', perm: 'staff.read', element: <TeachersPage /> },
    { to: '/faculty-workload', label: 'Faculty Workload', perm: 'workload.read', element: <FacultyWorkloadPage /> },
    { to: '/notices', label: 'Notices', perm: 'notices.read', element: <NoticesPage /> },
    { to: '/notifications', label: 'Notifications', perm: 'notifications.read', element: <NotificationsPage /> },
  ]},
  { title: 'System', items: [
    { to: '/analytics', label: 'Reports & Analytics', perm: 'reports.read', element: <AnalyticsPage /> },
    { to: '/assistant', label: 'Assistant', perm: 'assistant.use', element: <AssistantPage /> },
    { to: '/access', label: 'Access & Roles', perm: 'admin.manage', element: <AccessPage /> },
    { to: '/audit', label: 'Audit Trail', perm: 'audit.read', element: <AuditPage /> },
    { to: '/moodle', label: 'Moodle Sync', perm: 'admin.manage', element: <MoodlePage /> },
    { to: '/migration', label: 'Data Migration', perm: 'migration.run', element: <MigrationPage /> },
  ]},
]

/** Routes that aren't sidebar items but still need the same permission guard. */
const EXTRA_ROUTES: { to: string; perm: Perm; element: React.ReactElement }[] = [
  { to: '/students/new', perm: 'students.write', element: <StudentForm /> },
  { to: '/students/:id/edit', perm: 'students.write', element: <StudentForm /> },
]

function getCookie(name: string): string | null {
  const m = document.cookie.match(new RegExp('(?:^|; )' + name + '=([^;]*)'))
  return m ? decodeURIComponent(m[1]) : null
}

function AccessDenied() {
  return (
    <div className="card" style={{ maxWidth: 560, margin: '40px auto', textAlign: 'center' }}>
      <h2 style={{ marginTop: 0 }}>No access</h2>
      <p className="muted-text">Your role doesn’t include permission to view this page. If you believe
        this is a mistake, contact an administrator to adjust your role.</p>
    </div>
  )
}

function Shell() {
  const [collapsed, setCollapsed] = useState(false)
  const [me, setMe] = useState<Me | null>(null)
  const [loaded, setLoaded] = useState(false)

  useEffect(() => {
    api.get<Me>('/api/access/me').then(setMe).catch(() => setMe(null)).finally(() => setLoaded(true))
  }, [])

  const perms = useMemo(() => new Set(me?.permissions ?? []), [me])
  const can = (perm: Perm) =>
    perm === undefined ? true : Array.isArray(perm) ? perm.some(p => perms.has(p)) : perms.has(perm)

  const primaryRole = me?.roles?.[0] ?? 'Guest'
  const initials = primaryRole.replace(/[^A-Za-z]/g, '').slice(0, 2).toUpperCase() || '··'
  const currentDevRole = getCookie('devRole') ?? 'Admin'

  function switchRole(role: string) {
    document.cookie = `devRole=${encodeURIComponent(role)}; path=/; max-age=31536000`
    window.location.assign('/')   // reset to dashboard so we never land on a now-forbidden page
  }

  if (!loaded) return <div style={{ padding: 28, color: '#64748b' }}>Loading…</div>

  return (
    <div className={'app' + (collapsed ? ' sidebar-hidden' : '')}>
      <aside className="sidebar">
        <div className="sidebar-brand">
          <img className="crest" src={`${import.meta.env.BASE_URL}ucc-logo.png`} alt="University of the Commonwealth Caribbean" />
        </div>
        <div className="profile">
          <span className="avatar">{initials}</span>
          <span className="who"><span>Signed in as</span><strong>{primaryRole}</strong></span>
        </div>
        <nav>
          {NAV.map(section => {
            const items = section.items.filter(i => can(i.perm))
            if (items.length === 0) return null   // hide a section whose items are all forbidden
            return (
              <React.Fragment key={section.title}>
                <div className="nav-section">{section.title}</div>
                {items.map(i => <NavLink key={i.to} to={i.to} end={i.end}>{i.label}</NavLink>)}
              </React.Fragment>
            )
          })}
        </nav>
      </aside>
      <div className="main-col">
      <header className="topbar">
        <button className="burger" onClick={() => setCollapsed(c => !c)} title="Toggle menu" aria-label="Toggle menu">&#9776;</button>
        <div className="topbar-right">
          <NotificationBell />
          {me?.devAuth && (
            <label className="viewas" title="Development only — impersonate a role to preview its view">
              View as
              <select value={currentDevRole} onChange={e => switchRole(e.target.value)}>
                {(me.impersonatableRoles ?? []).map(r => <option key={r} value={r}>{r}</option>)}
              </select>
            </label>
          )}
          <div className="user"><span className="avatar">{initials}</span>{primaryRole}</div>
        </div>
      </header>
      <main className="content">
        <Routes>
          {NAV.flatMap(s => s.items).map(i => (
            <Route key={i.to} path={i.to} element={can(i.perm) ? i.element : <AccessDenied />} />
          ))}
          {EXTRA_ROUTES.map(r => (
            <Route key={r.to} path={r.to} element={can(r.perm) ? r.element : <AccessDenied />} />
          ))}
          <Route path="*" element={<AccessDenied />} />
        </Routes>
      </main>
      <footer className="footer">UCC Student Management System — unified admissions, academics, examinations &amp; finance</footer>
      </div>
    </div>
  )
}


/** Top level: the public applicant portal lives OUTSIDE the authenticated shell (no login,
 *  no sidebar); everything else is the staff app behind the shell. */
function Root() {
  return (
    <Routes>
      <Route path="/apply" element={<ApplyPage />} />
      <Route path="/pay" element={<PayPage />} />
      <Route path="/pay/return" element={<PayPage />} />
      <Route path="/*" element={<Shell />} />
    </Routes>
  )
}

// Demo mode (VITE_DEMO=1): no backend — patch fetch with sample data and use hash
// routing so the SPA works as a static, self-contained web page.
const DEMO = import.meta.env.VITE_DEMO === '1'
if (DEMO) installDemoMock()
const Router = DEMO ? HashRouter : BrowserRouter

ReactDOM.createRoot(document.getElementById('root')!).render(
  <React.StrictMode>
    <Router>
      <ErrorBoundary><Root /></ErrorBoundary>
      {DEMO && <DemoBadge />}
    </Router>
  </React.StrictMode>
)
