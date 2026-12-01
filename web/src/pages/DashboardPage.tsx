import { useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { api } from '../api'

type Overview = {
  students: { total: number; byStatus: { status: string; count: number }[] }
  admissions: { leads: number; applications: number; enrolled: number; conversionRate: number }
  cases: { open: number; overdue: number }
  exams: { scheduled: number; clashes: number }
  finance: { ledgerBalance: number }
}
type Note = { id: number; title: string; body?: string; category: string; severity: string; isRead: boolean; createdUtc: string }

export default function DashboardPage() {
  const [m, setM] = useState<Overview | null>(null)
  const [notes, setNotes] = useState<Note[]>([])
  const [err, setErr] = useState<string | null>(null)
  const [reload, setReload] = useState(0)

  useEffect(() => { api.get<Overview>('/api/metrics/overview').then(setM).catch(e => setErr(e.message)) }, [reload])
  useEffect(() => { api.get<Note[]>('/api/notifications/inbox').then(setNotes).catch(() => {}) }, [reload])

  const runAlerts = async () => { try { await api.post('/api/notifications/run-alerts', {}); setReload(x => x + 1) } catch (e) { setErr((e as Error).message) } }
  const markRead = async (id: number) => { try { await api.post(`/api/notifications/${id}/read`, {}); setReload(x => x + 1) } catch (e) { setErr((e as Error).message) } }

  const icon = (d: string) => (
    <svg className="tile-icon" width="34" height="34" viewBox="0 0 24 24" fill="none" stroke="currentColor"
      strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" dangerouslySetInnerHTML={{ __html: d }} />
  )
  const ICON = {
    students: '<path d="M17 21v-2a4 4 0 0 0-4-4H5a4 4 0 0 0-4 4v2"/><circle cx="9" cy="7" r="4"/><path d="M23 21v-2a4 4 0 0 0-3-3.87"/><path d="M16 3.13a4 4 0 0 1 0 7.75"/>',
    leads: '<path d="M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2"/><circle cx="9" cy="7" r="4"/><line x1="19" y1="8" x2="19" y2="14"/><line x1="22" y1="11" x2="16" y2="11"/>',
    apps: '<path d="M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8z"/><polyline points="14 2 14 8 20 8"/><line x1="8" y1="13" x2="16" y2="13"/><line x1="8" y1="17" x2="16" y2="17"/>',
    conv: '<polyline points="23 6 13.5 15.5 8.5 10.5 1 18"/><polyline points="17 6 23 6 23 12"/>',
    cases: '<path d="M22 19a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h5l2 3h9a2 2 0 0 1 2 2z"/>',
    overdue: '<circle cx="12" cy="12" r="10"/><line x1="12" y1="8" x2="12" y2="12"/><line x1="12" y1="16" x2="12.01" y2="16"/>',
    exams: '<rect x="3" y="4" width="18" height="18" rx="2"/><line x1="16" y1="2" x2="16" y2="6"/><line x1="8" y1="2" x2="8" y2="6"/><line x1="3" y1="10" x2="21" y2="10"/>',
    clash: '<path d="M10.29 3.86L1.82 18a2 2 0 0 0 1.71 3h16.94a2 2 0 0 0 1.71-3L13.71 3.86a2 2 0 0 0-3.42 0z"/><line x1="12" y1="9" x2="12" y2="13"/><line x1="12" y1="17" x2="12.01" y2="17"/>',
  }
  const tile = (label: string, val: string | number, color: string, ic: string, to?: string, alarm = false) => {
    const inner = <div className={`tile ${color}${alarm ? ' alarm' : ''}`}>
      {icon(ic)}
      <div className="tile-num">{val}</div>
      <div className="tile-label">{label}</div></div>
    return to ? <Link to={to}>{inner}</Link> : <div style={{ flex: 1, minWidth: 180 }}>{inner}</div>
  }

  return (
    <div>
      <h2>Dashboard</h2>
      {err && <p className="error">{err}</p>}
      {m ? (
        <>
          <div className="row">
            {tile('Total Students', m.students.total, 'teal', ICON.students, '/students')}
            {tile('Leads', m.admissions.leads, 'blue', ICON.leads, '/admissions')}
            {tile('Applications', m.admissions.applications, 'amber', ICON.apps, '/admissions')}
            {tile('Conversion', `${m.admissions.conversionRate}%`, 'purple', ICON.conv)}
          </div>
          <div className="row">
            {tile('Open cases', m.cases.open, 'teal', ICON.cases, '/cases')}
            {tile('Overdue cases', m.cases.overdue, 'red', ICON.overdue, '/cases', m.cases.overdue > 0)}
            {tile('Exams scheduled', m.exams.scheduled, 'blue', ICON.exams, '/exam-scheduling')}
            {tile('Exam clashes', m.exams.clashes, 'red', ICON.clash, '/exam-scheduling', m.exams.clashes > 0)}
          </div>
        </>
      ) : <p>Loading metrics…</p>}

      <div className="card">
        <div className="row between">
          <h3>Notifications</h3>
          <button onClick={runAlerts}>Run alert check</button>
        </div>
        <p className="muted-text">Alerts are generated from records (overdue cases, exam clashes) — on a schedule in production, or on demand here.</p>
        <table className="grid">
          <thead><tr><th>Severity</th><th>Title</th><th>Detail</th><th>When</th><th></th></tr></thead>
          <tbody>
            {notes.map(n => (<tr key={n.id} className={n.severity === 'Error' ? 'error' : n.severity === 'Warning' ? 'warning' : ''} style={{ opacity: n.isRead ? 0.55 : 1 }}>
              <td>{n.severity}</td><td>{n.title}</td><td>{n.body}</td><td>{new Date(n.createdUtc).toLocaleString()}</td>
              <td>{!n.isRead && <button className="link" onClick={() => markRead(n.id)}>Mark read</button>}</td>
            </tr>))}
            {notes.length === 0 && <tr><td colSpan={5}>No notifications.</td></tr>}
          </tbody>
        </table>
      </div>
    </div>
  )
}
