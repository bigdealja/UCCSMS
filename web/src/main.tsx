import React, { useState } from 'react'
import ReactDOM from 'react-dom/client'
import { BrowserRouter, Routes, Route, Link, NavLink } from 'react-router-dom'
import StudentsPage from './pages/StudentsPage'
import AdmissionsPage from './pages/AdmissionsPage'
import DashboardPage from './pages/DashboardPage'
import AnalyticsPage from './pages/AnalyticsPage'
import AssistantPage from './pages/AssistantPage'
import AccessPage from './pages/AccessPage'
import AuditPage from './pages/AuditPage'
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
import './index.css'

function Shell() {
  const [collapsed, setCollapsed] = useState(false)
  return (
    <div className={'app' + (collapsed ? ' sidebar-hidden' : '')}>
      <aside className="sidebar">
        <div className="sidebar-brand">
          <span className="logo">
            <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="#fff" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round"><path d="M22 10L12 5 2 10l10 5 10-5z"/><path d="M6 12v5c0 1 2.7 2.5 6 2.5s6-1.5 6-2.5v-5"/></svg>
          </span>
          UCCSMS
        </div>
        <div className="profile">
          <span className="avatar">AD</span>
          <span className="who"><span>Welcome,</span><strong>Administrator</strong></span>
        </div>
        <nav>
          <div className="nav-section">Main</div>
          <NavLink to="/" end>Dashboard</NavLink>
          <NavLink to="/portal">My Portal</NavLink>
          <div className="nav-section">Admissions &amp; Students</div>
          <NavLink to="/admissions">Admissions &amp; CRM</NavLink>
          <NavLink to="/students">Students</NavLink>
          <NavLink to="/advisement">Advisement</NavLink>
          <NavLink to="/degree-audit">Degree Audit</NavLink>
          <NavLink to="/transcript">Transcript</NavLink>
          <NavLink to="/graduation">Graduation</NavLink>
          <NavLink to="/thesis">Thesis Supervision</NavLink>
          <div className="nav-section">Academics</div>
          <NavLink to="/gradebook">Gradebook</NavLink>
          <NavLink to="/grade-import">Grade Import</NavLink>
          <NavLink to="/registration">Registration</NavLink>
          <NavLink to="/grading">Grade Schemes</NavLink>
          <NavLink to="/grade-governance">Grade Governance</NavLink>
          <NavLink to="/evaluations">Evaluations</NavLink>
          <NavLink to="/timetable">Timetable</NavLink>
          <NavLink to="/calendar">Academic Calendar</NavLink>
          <NavLink to="/attendance">Attendance</NavLink>
          <div className="nav-section">Examinations</div>
          <NavLink to="/exams">Examinations</NavLink>
          <NavLink to="/exam-scheduling">Exam Scheduling</NavLink>
          <NavLink to="/examiners">External Examiners</NavLink>
          <NavLink to="/question-papers">Question Papers</NavLink>
          <NavLink to="/scripts">Scripts &amp; Custody</NavLink>
          <NavLink to="/assessment-ops">Assessment Ops</NavLink>
          <div className="nav-section">Student Services</div>
          <NavLink to="/student-services">Student Services</NavLink>
          <NavLink to="/documents">Documents</NavLink>
          <NavLink to="/cases">Cases</NavLink>
          <NavLink to="/finance">Finance</NavLink>
          <NavLink to="/billing">Student Accounts</NavLink>
          <NavLink to="/payroll">Exam-Work Pay</NavLink>
          <div className="nav-section">People &amp; Comms</div>
          <NavLink to="/teachers">Teachers &amp; Staff</NavLink>
          <NavLink to="/faculty-workload">Faculty Workload</NavLink>
          <NavLink to="/notices">Notices</NavLink>
          <NavLink to="/notifications">Notifications</NavLink>
          <div className="nav-section">System</div>
          <NavLink to="/analytics">Reports &amp; Analytics</NavLink>
          <NavLink to="/assistant">Assistant</NavLink>
          <NavLink to="/access">Access &amp; Roles</NavLink>
          <NavLink to="/audit">Audit Trail</NavLink>
          <NavLink to="/moodle">Moodle Sync</NavLink>
        </nav>
      </aside>
      <div className="main-col">
      <header className="topbar">
        <button className="burger" onClick={() => setCollapsed(c => !c)} title="Toggle menu" aria-label="Toggle menu">&#9776;</button>
        <div className="user"><span className="avatar">AD</span>Administrator</div>
      </header>
      <main className="content">
        <Routes>
          <Route path="/" element={<DashboardPage />} />
          <Route path="/analytics" element={<AnalyticsPage />} />
          <Route path="/portal" element={<StudentPortalPage />} />
          <Route path="/admissions" element={<AdmissionsPage />} />
          <Route path="/students" element={<StudentsPage />} />
          <Route path="/students/new" element={<StudentForm />} />
          <Route path="/students/:id/edit" element={<StudentForm />} />
          <Route path="/advisement" element={<AdvisementPage />} />
          <Route path="/degree-audit" element={<DegreeAuditPage />} />
          <Route path="/transcript" element={<TranscriptPage />} />
          <Route path="/graduation" element={<GraduationPage />} />
          <Route path="/thesis" element={<ThesisPage />} />
          <Route path="/gradebook" element={<GradebookPage />} />
          <Route path="/grade-import" element={<GradeImportPage />} />
          <Route path="/registration" element={<RegistrationPage />} />
          <Route path="/moodle" element={<MoodlePage />} />
          <Route path="/exams" element={<ExamsPage />} />
          <Route path="/exam-scheduling" element={<ExamSchedulingPage />} />
          <Route path="/examiners" element={<ExaminersPage />} />
          <Route path="/question-papers" element={<QuestionPapersPage />} />
          <Route path="/scripts" element={<ScriptsPage />} />
          <Route path="/assessment-ops" element={<AssessmentOpsPage />} />
          <Route path="/grading" element={<GradingPage />} />
          <Route path="/grade-governance" element={<GradeGovernancePage />} />
          <Route path="/evaluations" element={<EvaluationsPage />} />
          <Route path="/assistant" element={<AssistantPage />} />
          <Route path="/access" element={<AccessPage />} />
          <Route path="/audit" element={<AuditPage />} />
          <Route path="/cases" element={<CasesPage />} />
          <Route path="/documents" element={<DocumentsPage />} />
          <Route path="/student-services" element={<StudentServicesPage />} />
          <Route path="/finance" element={<FinancePage />} />
          <Route path="/billing" element={<BillingPage />} />
          <Route path="/payroll" element={<PayrollPage />} />
          <Route path="/timetable" element={<TimetablePage />} />
          <Route path="/calendar" element={<CalendarPage />} />
          <Route path="/attendance" element={<AttendancePage />} />
          <Route path="/teachers" element={<TeachersPage />} />
          <Route path="/faculty-workload" element={<FacultyWorkloadPage />} />
          <Route path="/notices" element={<NoticesPage />} />
          <Route path="/notifications" element={<NotificationsPage />} />
        </Routes>
      </main>
      <footer className="footer">UCC Student Management System — unified admissions, academics, examinations &amp; finance</footer>
      </div>
    </div>
  )
}


ReactDOM.createRoot(document.getElementById('root')!).render(
  <React.StrictMode><BrowserRouter><Shell /></BrowserRouter></React.StrictMode>
)
