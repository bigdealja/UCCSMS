import { useEffect, useState } from 'react'
import { api, Lookup } from '../api'

type Req = { id: number; name: string; kind: string; creditsRequired: number; courses: string[] }
type ReqResult = { name: string; kind: string; creditsRequired: number; creditsCompleted: number; satisfied: boolean; completed: string[]; remaining: string[] }
type Audit = { studentId: number; programme: string; creditsRequired: number; creditsCompleted: number; allRequirementsMet: boolean; eligible: boolean; requirements: ReqResult[] }

export default function DegreeAuditPage() {
  const [progs, setProgs] = useState<Lookup[]>([]); const [courses, setCourses] = useState<Lookup[]>([])
  const [progId, setProgId] = useState('')
  const [reqs, setReqs] = useState<Req[]>([])
  const [form, setForm] = useState<{ name: string; kind: string; credits: string; courseIds: number[] }>({ name: '', kind: 'AllOf', credits: '0', courseIds: [] })
  const [sid, setSid] = useState('1'); const [audit, setAudit] = useState<Audit | null>(null)
  const [err, setErr] = useState<string | null>(null)

  useEffect(() => {
    api.get<Lookup[]>('/api/lookups/programmes').then(p => { setProgs(p); if (p[0]) setProgId(String(p[0].id)) }).catch(() => {})
    api.get<Lookup[]>('/api/lookups/courses').then(setCourses).catch(() => {})
  }, [])
  const loadReqs = () => { if (progId) api.get<Req[]>(`/api/degree-audit/programmes/${progId}/requirements`).then(setReqs).catch(e => setErr(e.message)) }
  useEffect(loadReqs, [progId])

  const call = async (fn: () => Promise<void>) => { setErr(null); try { await fn() } catch (e) { setErr((e as Error).message) } }
  const addReq = () => call(async () => {
    await api.post('/api/degree-audit/requirements', { programmeId: +progId, name: form.name, kind: form.kind, creditsRequired: +form.credits, courseIds: form.courseIds })
    setForm({ name: '', kind: 'AllOf', credits: '0', courseIds: [] }); loadReqs()
  })
  const runAudit = () => call(async () => setAudit(await api.get<Audit>(`/api/degree-audit/students/${sid}`)))
  const toggleCourse = (id: number) => setForm(f => ({ ...f, courseIds: f.courseIds.includes(id) ? f.courseIds.filter(x => x !== id) : [...f.courseIds, id] }))

  return (
    <div>
      <h2>Curriculum &amp; Degree Audit</h2>
      {err && <p className="error">{err}</p>}

      <div className="card">
        <h3>Programme requirements</h3>
        <label>Programme <select value={progId} onChange={e => setProgId(e.target.value)}>{progs.map(p => <option key={p.id} value={p.id}>{p.code} {p.name}</option>)}</select></label>
        <table className="grid" style={{ marginTop: 12 }}>
          <thead><tr><th>Requirement</th><th>Type</th><th>Credits req.</th><th>Courses</th></tr></thead>
          <tbody>
            {reqs.map(r => <tr key={r.id}><td>{r.name}</td><td>{r.kind === 'AllOf' ? 'All of' : 'Credits from'}</td><td>{r.kind === 'CreditsFrom' ? r.creditsRequired : '—'}</td><td>{r.courses.join(', ')}</td></tr>)}
            {reqs.length === 0 && <tr><td colSpan={4}>No requirements defined for this programme.</td></tr>}
          </tbody>
        </table>
        <div className="row" style={{ marginTop: 12, alignItems: 'flex-start' }}>
          <label>Name <input value={form.name} onChange={e => setForm(f => ({ ...f, name: e.target.value }))} /></label>
          <label>Type <select value={form.kind} onChange={e => setForm(f => ({ ...f, kind: e.target.value }))}><option value="AllOf">All of</option><option value="CreditsFrom">Credits from</option></select></label>
          {form.kind === 'CreditsFrom' && <label>Credits <input value={form.credits} onChange={e => setForm(f => ({ ...f, credits: e.target.value }))} style={{ width: 70 }} /></label>}
          <label>Courses
            <div style={{ display: 'flex', flexWrap: 'wrap', gap: 10, maxWidth: 420, marginTop: 4 }}>
              {courses.map(c => <label key={c.id} style={{ flexDirection: 'row', gap: 4, fontWeight: 400 }}><input type="checkbox" checked={form.courseIds.includes(c.id)} onChange={() => toggleCourse(c.id)} /> {c.code}</label>)}
            </div>
          </label>
          <button onClick={addReq} disabled={!form.name || form.courseIds.length === 0} style={{ alignSelf: 'flex-end' }}>Add requirement</button>
        </div>
      </div>

      <div className="card">
        <h3>Run degree audit</h3>
        <div className="row">
          <label>Student ID <input value={sid} onChange={e => setSid(e.target.value)} style={{ width: 100 }} /></label>
          <button onClick={runAudit} disabled={!sid} style={{ alignSelf: 'flex-end' }}>Audit</button>
        </div>
      </div>

      {audit && (
        <div className={`card ${audit.eligible ? 'success-box' : ''}`}>
          <div className="row between">
            <h3 style={{ margin: 0, border: 'none' }}>{audit.programme}</h3>
            <span className={`badge ${audit.eligible ? '' : 'err'}`} style={{ fontSize: 13 }}>{audit.eligible ? '✓ Eligible to graduate' : 'Not yet eligible'}</span>
          </div>
          <p className="muted-text">Credits: <b>{audit.creditsCompleted}/{audit.creditsRequired}</b> · Requirements met: <b>{audit.allRequirementsMet ? 'all' : 'not all'}</b></p>
          <table className="grid">
            <thead><tr><th>Requirement</th><th>Type</th><th>Progress</th><th>Done</th><th>Remaining</th><th>Status</th></tr></thead>
            <tbody>
              {audit.requirements.map((r, i) => <tr key={i} className={r.satisfied ? '' : 'warning'}>
                <td>{r.name}</td><td>{r.kind === 'AllOf' ? 'All of' : 'Credits from'}</td>
                <td>{r.creditsCompleted}/{r.creditsRequired} cr</td>
                <td className="ok">{r.completed.join(', ') || '—'}</td>
                <td className="err">{r.remaining.join(', ') || '—'}</td>
                <td><span className={`badge ${r.satisfied ? '' : 'warn'}`}>{r.satisfied ? 'Met' : 'Outstanding'}</span></td></tr>)}
              {audit.requirements.length === 0 && <tr><td colSpan={6}>No requirements to evaluate.</td></tr>}
            </tbody>
          </table>
        </div>
      )}
    </div>
  )
}
