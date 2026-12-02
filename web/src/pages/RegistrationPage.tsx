import { useEffect, useState } from 'react'
import { api, Lookup } from '../api'

type Section = { id: number; sectionCode: string; courseId: number; course: string; credits: number; termId: number; capacity: number; registered: number; waitlisted: number; seatsLeft: number; isOpen: boolean; instructor?: string }
type RosterRow = { studentId: number; studentNumber: string; name: string; status: string }
type Hold = { id: number; type: string; reason: string; placedBy?: string }
type RegResult = { success: boolean; status?: string; message: string }
const HOLDS = ['Financial', 'Academic', 'Documents', 'Conduct', 'Other']

export default function RegistrationPage() {
  const [terms, setTerms] = useState<Lookup[]>([]); const [courses, setCourses] = useState<Lookup[]>([])
  const [termId, setTermId] = useState<string>('')
  const [sections, setSections] = useState<Section[]>([])
  const [roster, setRoster] = useState<{ id: number; rows: RosterRow[] } | null>(null)
  const [reg, setReg] = useState({ studentId: '', sectionId: '' })
  const [result, setResult] = useState<RegResult | null>(null)
  const [newSec, setNewSec] = useState({ courseId: '', code: '01', capacity: '30' })
  const [prereq, setPrereq] = useState({ courseId: '', requiresCourseId: '' })
  const [holdStudent, setHoldStudent] = useState(''); const [holds, setHolds] = useState<Hold[]>([])
  const [newHold, setNewHold] = useState({ type: 'Financial', reason: '' })
  const [err, setErr] = useState<string | null>(null)

  useEffect(() => {
    api.get<Lookup[]>('/api/lookups/terms').then(t => { setTerms(t); if (t[0]) setTermId(String(t[0].id)) }).catch(() => {})
    api.get<Lookup[]>('/api/lookups/courses').then(setCourses).catch(() => {})
  }, [])
  const loadSections = () => { if (termId) api.get<Section[]>(`/api/registration/sections?termId=${termId}`).then(setSections).catch(e => setErr(e.message)) }
  useEffect(loadSections, [termId])

  const call = async (fn: () => Promise<void>) => { setErr(null); try { await fn() } catch (e) { setErr((e as Error).message) } }
  const register = () => call(async () => { setResult(await apiReg('/api/registration/register')); loadSections() })
  const drop = () => call(async () => { setResult(await apiReg('/api/registration/drop')); loadSections(); if (roster) viewRoster(+reg.sectionId) })
  const apiReg = async (url: string): Promise<RegResult> => {
    try { return await api.post<RegResult>(url, { studentId: +reg.studentId, sectionId: +reg.sectionId }) }
    catch (e) { return { success: false, message: (e as Error).message.replace(/^\d+ [^:]*:\s*/, '') } }
  }
  const viewRoster = (id: number) => call(async () => setRoster({ id, rows: await api.get<RosterRow[]>(`/api/registration/sections/${id}/roster`) }))
  const addSection = () => call(async () => { await api.post('/api/registration/sections', { courseId: +newSec.courseId, termId: +termId, sectionCode: newSec.code, capacity: +newSec.capacity, staffFacultyId: null }); loadSections() })
  const addPrereq = () => call(async () => { await api.post('/api/registration/prerequisites', { courseId: +prereq.courseId, requiresCourseId: +prereq.requiresCourseId }); setErr(null) })
  const loadHolds = () => call(async () => setHolds(await api.get<Hold[]>(`/api/registration/students/${holdStudent}/holds`)))
  const placeHold = () => call(async () => { await api.post('/api/registration/holds', { studentId: +holdStudent, type: newHold.type, reason: newHold.reason }); loadHolds() })
  const releaseHold = (id: number) => call(async () => { await api.post(`/api/registration/holds/${id}/release`, {}); loadHolds() })

  return (
    <div>
      <h2>Course Registration</h2>
      {err && <p className="error">{err}</p>}

      <div className="card">
        <div className="row between">
          <label>Term <select value={termId} onChange={e => setTermId(e.target.value)}>{terms.map(t => <option key={t.id} value={t.id}>{t.name}</option>)}</select></label>
          <div className="row">
            <label>Course <select value={newSec.courseId} onChange={e => setNewSec(s => ({ ...s, courseId: e.target.value }))}><option value="">— add section —</option>{courses.map(c => <option key={c.id} value={c.id}>{c.code} {c.name}</option>)}</select></label>
            <label>Code <input value={newSec.code} onChange={e => setNewSec(s => ({ ...s, code: e.target.value }))} style={{ width: 60 }} /></label>
            <label>Cap <input value={newSec.capacity} onChange={e => setNewSec(s => ({ ...s, capacity: e.target.value }))} style={{ width: 60 }} /></label>
            <button className="secondary" onClick={addSection} disabled={!newSec.courseId} style={{ alignSelf: 'flex-end' }}>Add section</button>
          </div>
        </div>
      </div>

      <table className="grid">
        <thead><tr><th>Section</th><th>Course</th><th>Cr</th><th>Instructor</th><th>Seats</th><th>Wait</th><th>Status</th><th></th></tr></thead>
        <tbody>
          {sections.map(s => (
            <tr key={s.id}>
              <td>{s.course.split(' ')[0]}-{s.sectionCode}</td><td>{s.course}</td><td>{s.credits}</td><td>{s.instructor}</td>
              <td>{s.registered}/{s.capacity}{s.seatsLeft === 0 ? ' (full)' : ''}</td><td>{s.waitlisted}</td>
              <td><span className={`badge ${s.isOpen ? '' : 'warn'}`}>{s.isOpen ? 'Open' : 'Closed'}</span></td>
              <td><button className="link" onClick={() => { setReg(r => ({ ...r, sectionId: String(s.id) })); viewRoster(s.id) }}>Select</button></td>
            </tr>
          ))}
          {sections.length === 0 && <tr><td colSpan={8}>No sections for this term yet — add one above.</td></tr>}
        </tbody>
      </table>

      <div className="row" style={{ alignItems: 'stretch' }}>
        <div className="card" style={{ flex: 1 }}>
          <h3>Register / drop a student</h3>
          <div className="row">
            <label>Student ID <input value={reg.studentId} onChange={e => setReg(r => ({ ...r, studentId: e.target.value }))} style={{ width: 100 }} /></label>
            <label>Section ID <input value={reg.sectionId} onChange={e => setReg(r => ({ ...r, sectionId: e.target.value }))} style={{ width: 100 }} /></label>
            <button onClick={register} disabled={!reg.studentId || !reg.sectionId} style={{ alignSelf: 'flex-end' }}>Register</button>
            <button className="secondary" onClick={drop} disabled={!reg.studentId || !reg.sectionId} style={{ alignSelf: 'flex-end' }}>Drop</button>
          </div>
          {result && <p className={result.success ? 'ok' : 'err'} style={{ marginBottom: 0 }}>{result.success ? '✓ ' : '✗ '}{result.message}</p>}
          {roster && (
            <div style={{ marginTop: 12 }}>
              <div className="muted-text">Roster for section #{roster.id}</div>
              {roster.rows.length === 0 ? <p className="muted-text">Empty.</p> : (
                <table className="grid" style={{ marginTop: 6 }}>
                  <thead><tr><th>Student #</th><th>Name</th><th>Status</th></tr></thead>
                  <tbody>{roster.rows.map(r => <tr key={r.studentId}><td>{r.studentNumber}</td><td>{r.name}</td><td>{r.status}</td></tr>)}</tbody>
                </table>
              )}
            </div>
          )}
        </div>

        <div className="card" style={{ flex: 1 }}>
          <h3>Registration holds</h3>
          <div className="row">
            <label>Student ID <input value={holdStudent} onChange={e => setHoldStudent(e.target.value)} style={{ width: 100 }} /></label>
            <button className="secondary" onClick={loadHolds} disabled={!holdStudent} style={{ alignSelf: 'flex-end' }}>View holds</button>
          </div>
          {holds.map(h => <p key={h.id} style={{ margin: '6px 0' }}><span className="badge err">{h.type}</span> {h.reason} <button className="link" onClick={() => releaseHold(h.id)}>Release</button></p>)}
          {holdStudent && holds.length === 0 && <p className="muted-text">No active holds.</p>}
          <div className="row" style={{ marginTop: 10 }}>
            <label>Type <select value={newHold.type} onChange={e => setNewHold(s => ({ ...s, type: e.target.value }))}>{HOLDS.map(h => <option key={h}>{h}</option>)}</select></label>
            <label style={{ flex: 1 }}>Reason <input value={newHold.reason} onChange={e => setNewHold(s => ({ ...s, reason: e.target.value }))} /></label>
            <button onClick={placeHold} disabled={!holdStudent || !newHold.reason} style={{ alignSelf: 'flex-end' }}>Place hold</button>
          </div>
        </div>
      </div>

      <div className="card">
        <h3>Prerequisite</h3>
        <div className="row">
          <label>Course <select value={prereq.courseId} onChange={e => setPrereq(s => ({ ...s, courseId: e.target.value }))}><option value="">—</option>{courses.map(c => <option key={c.id} value={c.id}>{c.code} {c.name}</option>)}</select></label>
          <span style={{ alignSelf: 'flex-end', padding: '9px 0' }}>requires</span>
          <label>Course <select value={prereq.requiresCourseId} onChange={e => setPrereq(s => ({ ...s, requiresCourseId: e.target.value }))}><option value="">—</option>{courses.map(c => <option key={c.id} value={c.id}>{c.code} {c.name}</option>)}</select></label>
          <button className="secondary" onClick={addPrereq} disabled={!prereq.courseId || !prereq.requiresCourseId} style={{ alignSelf: 'flex-end' }}>Add prerequisite</button>
        </div>
      </div>
    </div>
  )
}
