import { useEffect, useState } from 'react'
import { api } from '../api'

type Project = {
  id: number; studentId: number; studentNumber: string; student: string; programme: string; title: string
  level: string; status: string; startDate: string; targetCompletionDate?: string; primarySupervisor?: string
  milestonesDone: number; milestonesTotal: number; nextDefenseUtc?: string
}
type Supervisor = { supervisionId: number; supervisorId: number; name: string; role: string }
type Milestone = { id: number; name: string; dueDate: string; completedDate?: string; status: string; overdue: boolean; notes?: string }
type Defense = { id: number; scheduledUtc: string; venue?: string; panel?: string; outcome: string; notes?: string }
type Detail = { project: Project; abstract?: string; researchArea?: string; supervisors: Supervisor[]; milestones: Milestone[]; defenses: Defense[] }
type Load = { supervisorId: number; name: string; department?: string; activeTheses: number; asPrimary: number }

const STATUS_BADGE: Record<string, string> = {
  Passed: 'badge', Proposed: 'badge warn', Approved: 'badge warn', InProgress: 'badge warn',
  SubmittedForExamination: 'badge warn', UnderExamination: 'badge warn', RevisionsRequired: 'badge warn',
  Failed: 'badge err', Withdrawn: 'badge err',
}
const spaced = (s: string) => s.replace(/([a-z])([A-Z])/g, '$1 $2')
const d = (s?: string) => s ? new Date(s).toLocaleDateString() : '—'

export default function ThesisPage() {
  const [projects, setProjects] = useState<Project[]>([])
  const [load, setLoad] = useState<Load[]>([])
  const [sel, setSel] = useState<Detail | null>(null)
  const [err, setErr] = useState<string | null>(null)

  const loadAll = () => {
    api.get<Project[]>('/api/thesis/projects').then(setProjects).catch(e => setErr(e.message))
    api.get<Load[]>('/api/thesis/supervisor-load').then(setLoad).catch(e => setErr(e.message))
  }
  useEffect(loadAll, [])
  const open = (id: number) => api.get<Detail>(`/api/thesis/projects/${id}`).then(setSel).catch(e => setErr(e.message))

  const act = async (fn: () => Promise<any>) => { setErr(null); try { await fn(); loadAll(); if (sel) open(sel.project.id) } catch (e: any) { setErr(e.message) } }

  const completeMilestone = (m: Milestone) => act(() => api.post(`/api/thesis/milestones/${m.id}/complete`, { completedDate: null, notes: null }))
  const recordOutcome = (def: Defense, outcome: string) => act(() => api.post(`/api/thesis/defenses/${def.id}/outcome`, { outcome, notes: null }))

  const active = projects.filter(p => !['Passed', 'Failed', 'Withdrawn'].includes(p.status)).length

  return (
    <div>
      <h2>Graduate Studies &amp; Thesis Supervision</h2>
      {err && <p className="error">{err}</p>}

      <div className="row">
        <div className="tile teal"><div className="tile-num">{projects.length}</div><div className="tile-label">Theses</div></div>
        <div className="tile blue"><div className="tile-num">{active}</div><div className="tile-label">In progress</div></div>
        <div className="tile amber"><div className="tile-num">{projects.filter(p => p.nextDefenseUtc).length}</div><div className="tile-label">Defenses scheduled</div></div>
        <div className="tile purple"><div className="tile-num">{projects.filter(p => p.status === 'Passed').length}</div><div className="tile-label">Passed</div></div>
      </div>

      <div className="row" style={{ alignItems: 'stretch' }}>
        <div className="card" style={{ flex: 2 }}>
          <h3>Theses</h3>
          <table className="grid">
            <thead><tr><th>Student</th><th>Title</th><th>Level</th><th>Primary supervisor</th><th>Milestones</th><th>Status</th></tr></thead>
            <tbody>
              {projects.length === 0 && <tr><td colSpan={6} className="muted-text">No theses yet.</td></tr>}
              {projects.map(p => (
                <tr key={p.id} onClick={() => open(p.id)} style={{ cursor: 'pointer' }}>
                  <td>{p.student}<div className="muted-text" style={{ fontSize: 11 }}>{p.studentNumber}</div></td>
                  <td>{p.title}</td>
                  <td>{p.level}</td>
                  <td>{p.primarySupervisor ?? '—'}</td>
                  <td>{p.milestonesDone}/{p.milestonesTotal}</td>
                  <td><span className={STATUS_BADGE[p.status] ?? 'badge warn'}>{spaced(p.status)}</span></td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
        <div className="card" style={{ flex: 1 }}>
          <h3>Supervision load</h3>
          <table className="grid">
            <thead><tr><th>Supervisor</th><th>Active</th><th>Primary</th></tr></thead>
            <tbody>
              {load.length === 0 && <tr><td colSpan={3} className="muted-text">No active supervision.</td></tr>}
              {load.map(l => (
                <tr key={l.supervisorId}><td>{l.name}<div className="muted-text" style={{ fontSize: 11 }}>{l.department}</div></td>
                  <td>{l.activeTheses}</td><td>{l.asPrimary}</td></tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>

      {sel && (
        <div className="card">
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'baseline' }}>
            <h3>{sel.project.title}</h3>
            <button className="link" onClick={() => setSel(null)}>Close</button>
          </div>
          <p className="muted-text">
            {sel.project.student} ({sel.project.studentNumber}) · {sel.project.level} · {sel.project.programme} ·
            started {d(sel.project.startDate)} · target {d(sel.project.targetCompletionDate)} ·{' '}
            <span className={STATUS_BADGE[sel.project.status] ?? 'badge warn'}>{spaced(sel.project.status)}</span>
          </p>
          {sel.researchArea && <p><strong>Research area:</strong> {sel.researchArea}</p>}
          {sel.abstract && <p>{sel.abstract}</p>}

          <div className="row" style={{ alignItems: 'stretch' }}>
            <div style={{ flex: 1 }}>
              <h4>Supervisors</h4>
              <ul>{sel.supervisors.map(s => <li key={s.supervisionId}>{s.name} — <em>{spaced(s.role)}</em></li>)}</ul>
            </div>
            <div style={{ flex: 2 }}>
              <h4>Milestones</h4>
              <table className="grid">
                <thead><tr><th>Milestone</th><th>Due</th><th>Completed</th><th>Status</th><th></th></tr></thead>
                <tbody>
                  {sel.milestones.length === 0 && <tr><td colSpan={5} className="muted-text">None.</td></tr>}
                  {sel.milestones.map(m => (
                    <tr key={m.id}>
                      <td>{m.name}</td><td>{d(m.dueDate)}</td><td>{d(m.completedDate)}</td>
                      <td>{m.status === 'Completed' ? <span className="badge">Completed</span> : <span className={m.overdue ? 'badge err' : 'badge warn'}>{m.overdue ? 'Overdue' : 'Pending'}</span>}</td>
                      <td>{m.status !== 'Completed' && <button className="link" onClick={() => completeMilestone(m)}>Mark done</button>}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </div>

          <h4>Defenses</h4>
          <table className="grid">
            <thead><tr><th>Scheduled</th><th>Venue</th><th>Panel</th><th>Outcome</th><th></th></tr></thead>
            <tbody>
              {sel.defenses.length === 0 && <tr><td colSpan={5} className="muted-text">None scheduled.</td></tr>}
              {sel.defenses.map(def => (
                <tr key={def.id}>
                  <td>{new Date(def.scheduledUtc).toLocaleString()}</td><td>{def.venue ?? '—'}</td><td>{def.panel ?? '—'}</td>
                  <td><span className={def.outcome === 'Passed' ? 'badge' : def.outcome === 'Failed' ? 'badge err' : 'badge warn'}>{spaced(def.outcome)}</span></td>
                  <td>{def.outcome === 'Scheduled' && (
                    <select defaultValue="" onChange={e => { if (e.target.value) recordOutcome(def, e.target.value) }}>
                      <option value="" disabled>Record outcome…</option>
                      <option value="Passed">Passed</option>
                      <option value="PassedWithMinorRevisions">Passed — minor revisions</option>
                      <option value="PassedWithMajorRevisions">Passed — major revisions</option>
                      <option value="Failed">Failed</option>
                      <option value="Deferred">Deferred</option>
                    </select>
                  )}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </div>
  )
}
