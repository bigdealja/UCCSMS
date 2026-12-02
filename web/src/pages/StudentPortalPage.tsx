import { useEffect, useState } from 'react'
import { api } from '../api'

type Section = { id: number; sectionCode: string; course: string; credits: number; registered: number; capacity: number; seatsLeft: number; instructor?: string }
type Grade = { course: string; title: string; term: string; grade?: string; status: string }
type Invoice = { id: number; number: string; dueDate: string; status: string; total: number; amountPaid: number; outstanding: number; overdue: boolean }
type Notice = { title: string; body: string; publishedUtc: string }
type Portal = {
  studentId: number; studentNumber: string; name: string; programme: string; status: string
  activeTerm: string; activeTermId?: number
  balance: number; holds: string[]; blocked: boolean
  creditsCompleted: number; creditsRequired: number; eligible: boolean
  schedule: Section[]; grades: Grade[]; invoices: Invoice[]; openSections: Section[]; notices: Notice[]
}
const fmt = (n: number) => n.toLocaleString(undefined, { minimumFractionDigits: 2, maximumFractionDigits: 2 })

export default function StudentPortalPage() {
  const [sid, setSid] = useState('1')
  const [p, setP] = useState<Portal | null>(null)
  const [err, setErr] = useState<string | null>(null); const [msg, setMsg] = useState<string | null>(null)

  const load = () => call(async () => setP(await api.get<Portal>(`/api/portal/${sid}`)))
  useEffect(() => { load() }, [])  // eslint-disable-line
  const call = async (fn: () => Promise<void>) => { setErr(null); try { await fn() } catch (e) { setErr(strip((e as Error).message)) } }
  const strip = (m: string) => m.replace(/^\d+ [^:]*:\s*/, '')
  const flash = (m: string) => { setMsg(m); setTimeout(() => setMsg(null), 2500) }

  const register = (sectionId: number) => call(async () => {
    try { const r = await api.post<{ message: string }>(`/api/portal/${sid}/register`, { sectionId }); flash(r.message) }
    catch (e) { setErr(strip((e as Error).message)) }
    load()
  })
  const drop = (sectionId: number) => call(async () => { await api.post(`/api/portal/${sid}/drop`, { sectionId }); flash('Dropped.'); load() })
  const pay = (inv: Invoice) => call(async () => { await api.post(`/api/portal/${sid}/pay`, { invoiceId: inv.id, amount: inv.outstanding, method: 'Card', reference: null }); flash('Payment successful.'); load() })

  return (
    <div>
      <div className="row between">
        <h2 style={{ margin: 0 }}>My Portal</h2>
        <label style={{ flexDirection: 'row', alignItems: 'center', gap: 8 }}>Viewing as student
          <input value={sid} onChange={e => setSid(e.target.value)} style={{ width: 70 }} /><button className="secondary" onClick={load}>Go</button></label>
      </div>
      {err && <p className="error" style={{ marginTop: 14 }}>{err}</p>}{msg && <p className="ok" style={{ marginTop: 14 }}>{msg}</p>}

      {p && <>
        {p.blocked && <div className="card" style={{ borderColor: 'var(--red)', background: 'var(--err-soft)', marginTop: 14 }}>
          <b className="err">⚠ Your account has a hold.</b> {p.holds.join('; ')} — course registration is blocked until this is resolved.
        </div>}

        <div className="card" style={{ marginTop: 14 }}>
          <div className="row between">
            <div><h3 style={{ margin: 0, border: 'none' }}>{p.name}</h3>
              <span className="muted-text">{p.studentNumber} · {p.programme} · {p.activeTerm}</span></div>
            <span className="badge">{p.status}</span>
          </div>
        </div>

        <div className="row">
          <div className="tile teal"><div className="tile-num">{fmt(p.balance)}</div><div className="tile-label">Account balance</div></div>
          <div className="tile blue"><div className="tile-num">{p.creditsCompleted}/{p.creditsRequired}</div><div className="tile-label">Credits earned</div></div>
          <div className={`tile ${p.eligible ? 'teal' : 'amber'}`}><div className="tile-num">{p.eligible ? '✓' : '—'}</div><div className="tile-label">{p.eligible ? 'Eligible to graduate' : 'In progress'}</div></div>
        </div>

        <div className="row" style={{ alignItems: 'stretch' }}>
          <div className="card" style={{ flex: 1 }}>
            <h3>My schedule — {p.activeTerm}</h3>
            {p.schedule.length === 0 ? <p className="muted-text">No classes registered.</p> : (
              <table className="grid"><thead><tr><th>Course</th><th>Instructor</th><th></th></tr></thead>
                <tbody>{p.schedule.map(s => <tr key={s.id}><td>{s.course}</td><td>{s.instructor}</td>
                  <td><button className="link danger" onClick={() => drop(s.id)}>Drop</button></td></tr>)}</tbody></table>
            )}
          </div>
          <div className="card" style={{ flex: 1 }}>
            <h3>Register for classes</h3>
            {p.blocked ? <p className="err">Registration is blocked by a hold.</p>
              : p.openSections.length === 0 ? <p className="muted-text">Nothing else open to register.</p> : (
              <table className="grid"><thead><tr><th>Course</th><th>Seats</th><th></th></tr></thead>
                <tbody>{p.openSections.map(s => <tr key={s.id}><td>{s.course} ({s.sectionCode})</td><td>{s.registered}/{s.capacity}</td>
                  <td><button className="link" onClick={() => register(s.id)}>{s.seatsLeft > 0 ? 'Register' : 'Wait-list'}</button></td></tr>)}</tbody></table>
            )}
          </div>
        </div>

        <div className="row" style={{ alignItems: 'stretch' }}>
          <div className="card" style={{ flex: 1 }}>
            <h3>My grades</h3>
            {p.grades.length === 0 ? <p className="muted-text">No grades yet.</p> : (
              <table className="grid"><thead><tr><th>Course</th><th>Term</th><th>Grade</th><th>Status</th></tr></thead>
                <tbody>{p.grades.map((g, i) => <tr key={i}><td>{g.course} {g.title}</td><td>{g.term}</td><td><b>{g.grade ?? '—'}</b></td><td>{g.status}</td></tr>)}</tbody></table>
            )}
          </div>
          <div className="card" style={{ flex: 1 }}>
            <h3>My account</h3>
            {p.invoices.length === 0 ? <p className="muted-text">No invoices.</p> : (
              <table className="grid"><thead><tr><th>Invoice</th><th>Due</th><th>Outstanding</th><th></th></tr></thead>
                <tbody>{p.invoices.map(i => <tr key={i.id} className={i.overdue ? 'warning' : ''}><td>{i.number}</td><td>{i.dueDate}</td><td>{fmt(i.outstanding)}</td>
                  <td>{i.outstanding > 0 && <button className="link" onClick={() => pay(i)}>Pay now</button>}</td></tr>)}</tbody></table>
            )}
          </div>
        </div>

        {p.notices.length > 0 && <div className="card">
          <h3>Notices</h3>
          {p.notices.map((n, i) => <div key={i} style={{ padding: '6px 0', borderBottom: '1px solid var(--line-soft)' }}>
            <b>{n.title}</b> <span className="muted-text">· {new Date(n.publishedUtc).toLocaleDateString()}</span><div>{n.body}</div></div>)}
        </div>}
      </>}
    </div>
  )
}
