import { useEffect, useState } from 'react'
import { api } from '../api'

type Scheme = { id: number; name: string; sponsor?: string; description?: string; amount: number; termId?: number; deadline?: string; isOpen: boolean }
type App = {
  id: number; schemeId: number; schemeName: string; sponsor?: string; studentId: number; studentName: string; studentNumber: string
  statement: string; amountRequested: number; amountAwarded?: number; status: string; reviewedBy?: string; decisionNote?: string
  submittedUtc: string; decidedUtc?: string; awardId?: number
}
const fmt = (n: number) => n.toLocaleString(undefined, { minimumFractionDigits: 2, maximumFractionDigits: 2 })
const STATUS_CLASS: Record<string, string> = { Submitted: 'badge warn', UnderReview: 'badge warn', Approved: 'badge', Declined: 'badge err', Withdrawn: 'badge info' }

export default function ScholarshipsPage() {
  const [perms, setPerms] = useState<string[]>([])
  const [schemes, setSchemes] = useState<Scheme[]>([])
  const [queue, setQueue] = useState<App[]>([])
  const [mine, setMine] = useState<App[]>([])
  const [err, setErr] = useState<string | null>(null); const [msg, setMsg] = useState<string | null>(null)
  const [applyFor, setApplyFor] = useState<Scheme | null>(null)
  const [statement, setStatement] = useState(''); const [reqAmount, setReqAmount] = useState('')
  const [scheme, setScheme] = useState({ name: '', sponsor: '', amount: '100000', description: '', deadline: '' })

  const canManage = perms.includes('scholarships.manage')
  const canApply = perms.includes('scholarships.apply')

  const flash = (m: string) => { setMsg(m); setTimeout(() => setMsg(null), 2800) }
  const call = async (fn: () => Promise<void>) => { setErr(null); try { await fn() } catch (e) { setErr((e as Error).message.replace(/^\d+ [^:]*:\s*/, '')) } }

  const loadAll = (p: string[]) => {
    const manage = p.includes('scholarships.manage')
    api.get<Scheme[]>(`/api/scholarships/schemes?openOnly=${manage ? 'false' : 'true'}`).then(setSchemes).catch(() => {})
    if (manage) api.get<App[]>('/api/scholarships/applications').then(setQueue).catch(() => {})
    if (p.includes('scholarships.apply')) api.get<App[]>('/api/scholarships/my').then(setMine).catch(() => setMine([]))
  }
  useEffect(() => { api.get<{ permissions: string[] }>('/api/access/me').then(m => { setPerms(m.permissions ?? []); loadAll(m.permissions ?? []) }).catch(() => {}) }, [])
  const reload = () => loadAll(perms)

  // Student actions
  const apply = () => call(async () => {
    await api.post('/api/scholarships/apply', { schemeId: applyFor!.id, statement, amountRequested: reqAmount ? +reqAmount : null })
    setApplyFor(null); setStatement(''); setReqAmount(''); flash('Application submitted.'); reload()
  })
  const withdraw = (id: number) => call(async () => { await api.post(`/api/scholarships/${id}/withdraw`, {}); flash('Withdrawn.'); reload() })

  // Staff actions
  const review = (id: number) => call(async () => { await api.post(`/api/scholarships/${id}/review`, {}); reload() })
  const decide = (a: App, approve: boolean) => call(async () => {
    let amountAwarded: number | null = null; let note: string | null = null
    if (approve) { const v = window.prompt(`Award amount for ${a.studentName}:`, String(a.amountRequested)); if (v === null) return; amountAwarded = +v || a.amountRequested }
    else { note = window.prompt('Reason (optional, shared with the applicant):', '') ?? '' }
    await api.post(`/api/scholarships/${a.id}/decide`, { approve, note, amountAwarded })
    flash(approve ? 'Approved and credited.' : 'Declined.'); reload()
  })
  const createScheme = () => call(async () => {
    await api.post('/api/scholarships/schemes', { name: scheme.name, sponsor: scheme.sponsor || null, description: scheme.description || null, amount: +scheme.amount, termId: null, deadline: scheme.deadline || null })
    setScheme({ name: '', sponsor: '', amount: '100000', description: '', deadline: '' }); flash('Scheme created.'); reload()
  })
  const toggleScheme = (s: Scheme) => call(async () => { await api.post(`/api/scholarships/schemes/${s.id}/open`, { open: !s.isOpen }); reload() })

  return (
    <div>
      <h2>Scholarships &amp; Financial Aid</h2>
      {err && <p className="error">{err}</p>}{msg && <p className="ok">{msg}</p>}

      {/* ---------- Student self-service ---------- */}
      {canApply && (
        <>
          <div className="card">
            <h3>Open scholarships</h3>
            {schemes.filter(s => s.isOpen).length === 0 && <p className="muted-text">No schemes are open for applications right now.</p>}
            <div className="grid-cards">
              {schemes.filter(s => s.isOpen).map(s => (
                <div key={s.id} className="tile" style={{ textAlign: 'left', padding: 14 }}>
                  <div style={{ fontWeight: 700, color: 'var(--ink)' }}>{s.name}</div>
                  {s.sponsor && <div className="muted-text" style={{ fontSize: 12 }}>Sponsored by {s.sponsor}</div>}
                  <div style={{ margin: '6px 0', fontSize: 18, fontWeight: 700, color: 'var(--teal-600)' }}>JMD {fmt(s.amount)}</div>
                  {s.description && <div style={{ fontSize: 13, color: 'var(--ink-2)' }}>{s.description}</div>}
                  {s.deadline && <div className="muted-text" style={{ fontSize: 12, marginTop: 4 }}>Deadline {s.deadline}</div>}
                  <button style={{ marginTop: 10 }} onClick={() => { setApplyFor(s); setStatement(''); setReqAmount(String(s.amount)) }}>Apply</button>
                </div>
              ))}
            </div>
          </div>

          {applyFor && (
            <div className="card">
              <h3>Apply — {applyFor.name}</h3>
              <label>Supporting statement
                <textarea rows={4} value={statement} onChange={e => setStatement(e.target.value)} placeholder="Why should you receive this award? Describe your circumstances, achievements and need." />
              </label>
              <div className="row">
                <label>Amount requested (JMD) <input value={reqAmount} onChange={e => setReqAmount(e.target.value)} style={{ width: 130 }} /></label>
                <button onClick={apply} disabled={!statement.trim()} style={{ alignSelf: 'flex-end' }}>Submit application</button>
                <button className="secondary" onClick={() => setApplyFor(null)} style={{ alignSelf: 'flex-end' }}>Cancel</button>
              </div>
            </div>
          )}

          <div className="card">
            <h3>My applications</h3>
            <table className="grid">
              <thead><tr><th>Scheme</th><th>Requested</th><th>Status</th><th>Outcome</th><th></th></tr></thead>
              <tbody>
                {mine.map(a => (
                  <tr key={a.id}>
                    <td>{a.schemeName}</td><td>JMD {fmt(a.amountRequested)}</td>
                    <td><span className={STATUS_CLASS[a.status] ?? 'badge'}>{a.status}</span></td>
                    <td>{a.status === 'Approved' ? `Awarded JMD ${fmt(a.amountAwarded ?? 0)}` : a.decisionNote || '—'}</td>
                    <td>{(a.status === 'Submitted' || a.status === 'UnderReview') && <button className="link danger" onClick={() => withdraw(a.id)}>Withdraw</button>}</td>
                  </tr>
                ))}
                {mine.length === 0 && <tr><td colSpan={5} className="muted-text">You haven’t applied to any scholarships yet.</td></tr>}
              </tbody>
            </table>
          </div>
        </>
      )}

      {/* ---------- Staff review & management ---------- */}
      {canManage && (
        <>
          <div className="card">
            <h3>Review queue</h3>
            <table className="grid">
              <thead><tr><th>Student</th><th>Scheme</th><th>Requested</th><th>Statement</th><th>Status</th><th>Actions</th></tr></thead>
              <tbody>
                {queue.map(a => (
                  <tr key={a.id}>
                    <td>{a.studentName}<div className="muted-text" style={{ fontSize: 11 }}>{a.studentNumber}</div></td>
                    <td>{a.schemeName}</td>
                    <td>JMD {fmt(a.amountRequested)}</td>
                    <td style={{ maxWidth: 260, fontSize: 12.5 }}>{a.statement}</td>
                    <td><span className={STATUS_CLASS[a.status] ?? 'badge'}>{a.status}</span>
                      {a.status === 'Approved' && <div className="muted-text" style={{ fontSize: 11 }}>JMD {fmt(a.amountAwarded ?? 0)}</div>}</td>
                    <td className="actions">
                      {a.status === 'Submitted' && <button className="link" onClick={() => review(a.id)}>Start review</button>}
                      {(a.status === 'Submitted' || a.status === 'UnderReview') && <>
                        <button className="link" onClick={() => decide(a, true)}>Approve</button>
                        <button className="link danger" onClick={() => decide(a, false)}>Decline</button>
                      </>}
                      {(a.status === 'Approved' || a.status === 'Declined') && <span className="muted-text" style={{ fontSize: 12 }}>by {a.reviewedBy ?? '—'}</span>}
                    </td>
                  </tr>
                ))}
                {queue.length === 0 && <tr><td colSpan={6} className="muted-text">No applications yet.</td></tr>}
              </tbody>
            </table>
          </div>

          <div className="card">
            <h3>Schemes</h3>
            <table className="grid">
              <thead><tr><th>Name</th><th>Sponsor</th><th>Award</th><th>Status</th><th></th></tr></thead>
              <tbody>
                {schemes.map(s => (
                  <tr key={s.id}>
                    <td>{s.name}</td><td>{s.sponsor ?? '—'}</td><td>JMD {fmt(s.amount)}</td>
                    <td><span className={`badge ${s.isOpen ? '' : 'warn'}`}>{s.isOpen ? 'Open' : 'Closed'}</span></td>
                    <td><button className="link" onClick={() => toggleScheme(s)}>{s.isOpen ? 'Close' : 'Reopen'}</button></td>
                  </tr>
                ))}
                {schemes.length === 0 && <tr><td colSpan={5} className="muted-text">No schemes defined.</td></tr>}
              </tbody>
            </table>
            <div className="row" style={{ marginTop: 10, flexWrap: 'wrap' }}>
              <label>Name <input value={scheme.name} onChange={e => setScheme(s => ({ ...s, name: e.target.value }))} /></label>
              <label>Sponsor <input value={scheme.sponsor} onChange={e => setScheme(s => ({ ...s, sponsor: e.target.value }))} /></label>
              <label>Award (JMD) <input value={scheme.amount} onChange={e => setScheme(s => ({ ...s, amount: e.target.value }))} style={{ width: 110 }} /></label>
              <label>Deadline <input type="date" value={scheme.deadline} onChange={e => setScheme(s => ({ ...s, deadline: e.target.value }))} /></label>
              <label style={{ flex: 1, minWidth: 200 }}>Description <input value={scheme.description} onChange={e => setScheme(s => ({ ...s, description: e.target.value }))} /></label>
              <button onClick={createScheme} disabled={!scheme.name || !scheme.amount} style={{ alignSelf: 'flex-end' }}>Add scheme</button>
            </div>
          </div>
        </>
      )}
    </div>
  )
}
