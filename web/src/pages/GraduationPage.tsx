import { useEffect, useState } from 'react'
import { api, Lookup } from '../api'

type App = { id: number; studentId: number; studentNumber: string; student: string; programme: string; term: string; status: string; certificateNumber?: string; cgpa?: number; convocation?: string }
type Check = { name: string; passed: boolean; detail: string }
type Clearance = { cleared: boolean; cgpa: number; creditsEarned: number; creditsRequired: number; checks: Check[] }
type Convocation = { id: number; name: string; date: string; venue?: string }

export default function GraduationPage() {
  const [terms, setTerms] = useState<Lookup[]>([]); const [termId, setTermId] = useState('')
  const [apps, setApps] = useState<App[]>([]); const [sel, setSel] = useState<App | null>(null); const [clr, setClr] = useState<Clearance | null>(null)
  const [convs, setConvs] = useState<Convocation[]>([])
  const [applyF, setApplyF] = useState({ studentId: '', termId: '' })
  const [convF, setConvF] = useState({ name: '', date: '', venue: '' })
  const [err, setErr] = useState<string | null>(null); const [msg, setMsg] = useState<string | null>(null)

  useEffect(() => { api.get<Lookup[]>('/api/lookups/terms').then(t => { setTerms(t); if (t[0]) { setTermId(String(t[0].id)); setApplyF(f => ({ ...f, termId: String(t[0].id) })) } }).catch(() => {}); loadConvs() }, [])
  const load = () => api.get<App[]>(`/api/graduation/applications${termId ? `?termId=${termId}` : ''}`).then(setApps).catch(e => setErr(e.message))
  useEffect(() => { load() }, [termId])  // eslint-disable-line
  const loadConvs = () => api.get<Convocation[]>('/api/graduation/convocations').then(setConvs).catch(() => {})
  const call = async (fn: () => Promise<void>) => { setErr(null); setMsg(null); try { await fn() } catch (e) { setErr((e as Error).message.replace(/^\d+ [^:]*:\s*/, '')) } }

  const select = (a: App) => call(async () => { setSel(a); setClr(await api.get<Clearance>(`/api/graduation/students/${a.studentId}/clearance`)) })
  const apply = () => call(async () => { await api.post('/api/graduation/apply', { studentId: +applyF.studentId, termId: +applyF.termId }); setApplyF(f => ({ ...f, studentId: '' })); setMsg('Application created.'); load() })
  const approve = (force = false) => { if (!sel) return; call(async () => { await api.post(`/api/graduation/applications/${sel.id}/approve${force ? '?force=true' : ''}`, {}); setMsg('Approved & conferred.'); load(); setSel(null); setClr(null) }) }
  const decline = () => { if (!sel) return; call(async () => { await api.post(`/api/graduation/applications/${sel.id}/decline`, { notes: 'Declined' }); setMsg('Declined.'); load(); setSel(null) }) }
  const addConv = () => call(async () => { await api.post('/api/graduation/convocations', { name: convF.name, date: convF.date, venue: convF.venue || null }); setConvF({ name: '', date: '', venue: '' }); loadConvs() })
  const assign = (appId: number, convId: string) => call(async () => { await api.post('/api/graduation/assign', { applicationId: appId, convocationId: +convId }); setMsg('Assigned to convocation.'); load() })
  const cert = (id: number) => window.open(`/api/pdf/certificate/${id}`, '_blank')

  const badge = (s: string) => s === 'Approved' || s === 'Graduated' ? '' : s === 'Declined' ? 'err' : 'warn'

  return (
    <div>
      <h2>Graduation &amp; Convocation</h2>
      {err && <p className="error">{err}</p>}{msg && <p className="ok">{msg}</p>}
      <div className="card">
        <div className="row between">
          <label>Term <select value={termId} onChange={e => setTermId(e.target.value)}><option value="">All</option>{terms.map(t => <option key={t.id} value={t.id}>{t.name}</option>)}</select></label>
          <div className="row">
            <label>Apply: student ID <input value={applyF.studentId} onChange={e => setApplyF(f => ({ ...f, studentId: e.target.value }))} style={{ width: 90 }} /></label>
            <label>Term <select value={applyF.termId} onChange={e => setApplyF(f => ({ ...f, termId: e.target.value }))}>{terms.map(t => <option key={t.id} value={t.id}>{t.name}</option>)}</select></label>
            <button className="secondary" onClick={apply} disabled={!applyF.studentId} style={{ alignSelf: 'flex-end' }}>Apply to graduate</button>
          </div>
        </div>
      </div>

      <div className="card">
        <h3>Applications</h3>
        <table className="grid">
          <thead><tr><th>Student</th><th>Programme</th><th>Term</th><th>Status</th><th>Certificate</th><th>Convocation</th><th></th></tr></thead>
          <tbody>
            {apps.map(a => <tr key={a.id}>
              <td>{a.student} <span className="muted-text">({a.studentNumber})</span></td><td>{a.programme}</td><td>{a.term}</td>
              <td><span className={`badge ${badge(a.status)}`}>{a.status}</span></td>
              <td>{a.certificateNumber ? <button className="link" onClick={() => cert(a.id)}>{a.certificateNumber} (PDF)</button> : '—'}</td>
              <td>{a.convocation ?? (a.status === 'Approved' && convs.length > 0
                ? <select defaultValue="" onChange={e => e.target.value && assign(a.id, e.target.value)}><option value="">— assign —</option>{convs.map(c => <option key={c.id} value={c.id}>{c.name}</option>)}</select>
                : '—')}</td>
              <td><button className="link" onClick={() => select(a)}>Review</button></td></tr>)}
            {apps.length === 0 && <tr><td colSpan={7}>No applications.</td></tr>}
          </tbody>
        </table>
      </div>

      {sel && clr && (
        <div className={`card ${clr.cleared ? 'success-box' : ''}`}>
          <div className="row between">
            <h3 style={{ margin: 0, border: 'none' }}>Clearance — {sel.student}</h3>
            <span className={`badge ${clr.cleared ? '' : 'err'}`}>{clr.cleared ? 'Cleared' : 'Not cleared'}</span>
          </div>
          <table className="grid" style={{ marginTop: 10 }}>
            <thead><tr><th>Check</th><th>Status</th><th>Detail</th></tr></thead>
            <tbody>{clr.checks.map((c, i) => <tr key={i} className={c.passed ? '' : 'warning'}>
              <td>{c.name}</td><td><span className={`badge ${c.passed ? '' : 'err'}`}>{c.passed ? 'Pass' : 'Fail'}</span></td><td>{c.detail}</td></tr>)}</tbody>
          </table>
          <div className="row" style={{ marginTop: 12 }}>
            <button onClick={() => approve(false)} disabled={!clr.cleared}>Approve &amp; confer</button>
            {!clr.cleared && <button className="secondary" onClick={() => approve(true)}>Override &amp; confer</button>}
            <button className="link danger" onClick={decline} style={{ alignSelf: 'center' }}>Decline</button>
          </div>
        </div>
      )}

      <div className="card">
        <h3>Convocations</h3>
        <table className="grid">
          <thead><tr><th>Name</th><th>Date</th><th>Venue</th></tr></thead>
          <tbody>{convs.map(c => <tr key={c.id}><td>{c.name}</td><td>{c.date}</td><td>{c.venue}</td></tr>)}
            {convs.length === 0 && <tr><td colSpan={3}>No convocations scheduled.</td></tr>}</tbody>
        </table>
        <div className="row" style={{ marginTop: 10 }}>
          <label>Name <input value={convF.name} onChange={e => setConvF(f => ({ ...f, name: e.target.value }))} /></label>
          <label>Date <input type="date" value={convF.date} onChange={e => setConvF(f => ({ ...f, date: e.target.value }))} /></label>
          <label>Venue <input value={convF.venue} onChange={e => setConvF(f => ({ ...f, venue: e.target.value }))} /></label>
          <button className="secondary" onClick={addConv} disabled={!convF.name || !convF.date} style={{ alignSelf: 'flex-end' }}>Schedule</button>
        </div>
      </div>
    </div>
  )
}
