import { useEffect, useState } from 'react'
import { api, Lookup } from '../api'

type Load = { staffFacultyId: number; staffNumber: string; name: string; department?: string; sections: number; credits: number; students: number; weeklyHours: number; overloaded: boolean }
type Section = { id: number; sectionCode: string; course: string; credits: number; registered: number; capacity: number; instructor?: string }
type Staff = { id: number; firstName: string; lastName: string }

export default function FacultyWorkloadPage() {
  const [terms, setTerms] = useState<Lookup[]>([]); const [termId, setTermId] = useState('')
  const [load, setLoad] = useState<Load[]>([]); const [sections, setSections] = useState<Section[]>([]); const [staff, setStaff] = useState<Staff[]>([])
  const [err, setErr] = useState<string | null>(null); const [msg, setMsg] = useState<string | null>(null)

  useEffect(() => {
    api.get<Lookup[]>('/api/lookups/terms').then(t => { setTerms(t); if (t[0]) setTermId(String(t[0].id)) }).catch(() => {})
    api.get<Staff[]>('/api/staff').then(setStaff).catch(() => {})
  }, [])
  const refresh = () => {
    if (!termId) return
    api.get<Load[]>(`/api/faculty/workload?termId=${termId}`).then(setLoad).catch(e => setErr(e.message))
    api.get<Section[]>(`/api/faculty/sections?termId=${termId}`).then(setSections).catch(() => {})
  }
  useEffect(refresh, [termId])

  const assign = (sectionId: number, staffFacultyId: string) => {
    setErr(null); setMsg(null)
    api.post('/api/faculty/assign', { sectionId, staffFacultyId: staffFacultyId ? +staffFacultyId : null })
      .then(() => { setMsg('Instructor updated.'); refresh() }).catch(e => setErr((e as Error).message))
  }

  return (
    <div>
      <h2>Faculty Workload &amp; Assignment</h2>
      {err && <p className="error">{err}</p>}{msg && <p className="ok">{msg}</p>}
      <div className="card">
        <label>Term <select value={termId} onChange={e => setTermId(e.target.value)}>{terms.map(t => <option key={t.id} value={t.id}>{t.name}</option>)}</select></label>
      </div>

      <div className="card">
        <h3>Teaching load</h3>
        <table className="grid">
          <thead><tr><th>Instructor</th><th>Department</th><th>Sections</th><th>Credits</th><th>Students</th><th>Weekly hrs</th><th>Status</th></tr></thead>
          <tbody>
            {load.map(w => <tr key={w.staffFacultyId} className={w.overloaded ? 'warning' : ''}>
              <td>{w.name} <span className="muted-text">({w.staffNumber})</span></td><td>{w.department}</td>
              <td>{w.sections}</td><td>{w.credits}</td><td>{w.students}</td><td>{w.weeklyHours}</td>
              <td><span className={`badge ${w.overloaded ? 'err' : ''}`}>{w.overloaded ? 'Overloaded' : 'OK'}</span></td></tr>)}
            {load.length === 0 && <tr><td colSpan={7}>No instructors assigned for this term.</td></tr>}
          </tbody>
        </table>
        <p className="muted-text" style={{ marginBottom: 0 }}>Teaching-load cap is 12 credits; instructors above it are flagged.</p>
      </div>

      <div className="card">
        <h3>Section assignments</h3>
        <table className="grid">
          <thead><tr><th>Section</th><th>Course</th><th>Enrolled</th><th>Instructor</th></tr></thead>
          <tbody>
            {sections.map(s => <tr key={s.id}>
              <td>{s.course.split(' ')[0]}-{s.sectionCode}</td><td>{s.course}</td><td>{s.registered}/{s.capacity}</td>
              <td><select value={staff.find(x => `${x.firstName} ${x.lastName}` === s.instructor)?.id ?? ''} onChange={e => assign(s.id, e.target.value)}>
                <option value="">— unassigned —</option>
                {staff.map(x => <option key={x.id} value={x.id}>{x.firstName} {x.lastName}</option>)}
              </select></td></tr>)}
            {sections.length === 0 && <tr><td colSpan={4}>No sections for this term.</td></tr>}
          </tbody>
        </table>
      </div>
    </div>
  )
}
