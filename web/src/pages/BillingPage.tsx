import { useEffect, useState } from 'react'
import { api } from '../api'

type Invoice = { id: number; number: string; dueDate: string; status: string; total: number; amountPaid: number; outstanding: number; overdue: boolean }
type Instalment = { id: number; seq: number; dueDate: string; amount: number; paid: boolean; overdue: boolean }
type Plan = { id: number; totalAmount: number; status: string; installments: Instalment[] }
type Scholarship = { id: number; name: string; sponsor?: string; amount: number; applied: boolean }
type Account = { studentId: number; balance: number; invoices: Invoice[]; scholarships: Scholarship[]; plans: Plan[]; holds: string[] }
const METHODS = ['Cash', 'Card', 'BankTransfer', 'Cheque', 'Scholarship', 'Waiver', 'Other']
const fmt = (n: number) => n.toLocaleString(undefined, { minimumFractionDigits: 2, maximumFractionDigits: 2 })

export default function BillingPage() {
  const [sid, setSid] = useState('4')
  const [acct, setAcct] = useState<Account | null>(null)
  const [err, setErr] = useState<string | null>(null); const [msg, setMsg] = useState<string | null>(null)
  const [inv, setInv] = useState({ desc: 'Tuition', amount: '150000', due: '' })
  const [sch, setSch] = useState({ name: '', sponsor: '', amount: '' })
  const [plan, setPlan] = useState({ total: '60000', count: '3', first: '', interval: '30' })
  const [pay, setPay] = useState<{ enabled: boolean; currency: string }>({ enabled: false, currency: 'JMD' })

  useEffect(() => { api.get<{ enabled: boolean; currency: string }>('/api/payments/config').then(setPay).catch(() => {}) }, [])

  // Online payment: start a checkout and send the payer to the gateway (sandbox page in dev).
  const payOnline = (purpose: 'Invoice' | 'StudentAccount', opts: { invoiceId?: number; amount: number }) => call(async () => {
    const r = await api.post<{ redirect: boolean; redirectUrl?: string }>('/api/payments/checkout', {
      purpose, studentId: +sid, invoiceId: opts.invoiceId ?? null, amount: opts.amount,
      payerEmail: null, returnUrl: `/pay/return`,
    })
    if (r.redirect && r.redirectUrl) window.location.assign(r.redirectUrl)
    else flash('Payment started.')
  })

  const load = () => call(async () => setAcct(await api.get<Account>(`/api/billing/students/${sid}/account`)))
  const call = async (fn: () => Promise<void>) => { setErr(null); try { await fn() } catch (e) { setErr(stripErr((e as Error).message)) } }
  const stripErr = (m: string) => m.replace(/^\d+ [^:]*:\s*/, '')
  const flash = (m: string) => { setMsg(m); setTimeout(() => setMsg(null), 2500) }

  const createInvoice = () => call(async () => {
    const i = await api.post<{ id: number }>('/api/billing/invoices', { studentId: +sid, termId: null, dueDate: inv.due || new Date().toISOString().slice(0, 10), lines: [{ description: inv.desc, amount: +inv.amount, feeTypeId: null }] })
    await api.post(`/api/billing/invoices/${i.id}/issue`, {}); flash('Invoice issued.'); load()
  })
  const payInvoice = (i: Invoice) => call(async () => { await api.post(`/api/billing/invoices/${i.id}/pay`, { amount: i.outstanding, method: 'Card', reference: null }); flash('Payment posted.'); load() })
  const award = () => call(async () => { await api.post('/api/billing/scholarships', { studentId: +sid, name: sch.name, sponsor: sch.sponsor || null, amount: +sch.amount, termId: null }); setSch({ name: '', sponsor: '', amount: '' }); flash('Scholarship applied.'); load() })
  const createPlan = () => call(async () => { await api.post('/api/billing/plans', { studentId: +sid, total: +plan.total, installments: +plan.count, firstDue: plan.first || new Date().toISOString().slice(0, 10), intervalDays: +plan.interval }); flash('Plan created.'); load() })
  const payInst = (id: number, method = 'BankTransfer') => call(async () => { await api.post(`/api/billing/installments/${id}/pay`, { amount: 0, method, reference: null }); flash('Instalment paid.'); load() })
  const recheck = () => call(async () => { const r = await api.post<{ held: boolean }>(`/api/billing/students/${sid}/evaluate-holds`, {}); flash(r.held ? 'Account overdue — financial hold active.' : 'Account clear — no hold.'); load() })

  return (
    <div>
      <h2>Student Accounts &amp; Billing</h2>
      {err && <p className="error">{err}</p>}{msg && <p className="ok">{msg}</p>}
      <div className="card">
        <div className="row">
          <label>Student ID <input value={sid} onChange={e => setSid(e.target.value)} style={{ width: 100 }} /></label>
          <button onClick={load} style={{ alignSelf: 'flex-end' }}>Load account</button>
          <button className="secondary" onClick={recheck} disabled={!acct} style={{ alignSelf: 'flex-end' }}>Re-check holds</button>
        </div>
      </div>

      {acct && <>
        <div className="row">
          <div className="card tile-stat" style={{ flex: 1 }}>
            <div className="muted-text">Account balance ({pay.currency})</div>
            <div style={{ fontSize: 30, fontWeight: 700 }} className={acct.balance > 0 ? 'err' : 'ok'}>{fmt(acct.balance)}</div>
            {pay.enabled && acct.balance > 0 &&
              <button style={{ marginTop: 10 }} onClick={() => payOnline('StudentAccount', { amount: acct.balance })}>Pay balance online</button>}
          </div>
          <div className="card" style={{ flex: 2 }}>
            <div className="muted-text">Active holds</div>
            {acct.holds.length === 0 ? <p className="ok" style={{ margin: '6px 0 0' }}>None — registration open.</p>
              : acct.holds.map((h, i) => <p key={i} style={{ margin: '6px 0' }}><span className="badge err">HOLD</span> {h}</p>)}
          </div>
        </div>

        <div className="card">
          <h3>Invoices</h3>
          <table className="grid">
            <thead><tr><th>Number</th><th>Due</th><th>Total</th><th>Paid</th><th>Outstanding</th><th>Status</th><th></th></tr></thead>
            <tbody>
              {acct.invoices.map(i => <tr key={i.id} className={i.overdue ? 'warning' : ''}>
                <td>{i.number}</td><td>{i.dueDate}</td><td>{fmt(i.total)}</td><td>{fmt(i.amountPaid)}</td><td>{fmt(i.outstanding)}</td>
                <td><span className={`badge ${i.status === 'Paid' ? '' : i.overdue ? 'err' : 'warn'}`}>{i.status}</span></td>
                <td>{i.outstanding > 0 && <>
                  <button className="link" onClick={() => payInvoice(i)}>Pay full</button>
                  {pay.enabled && <button className="link" onClick={() => payOnline('Invoice', { invoiceId: i.id, amount: i.outstanding })}>Pay online</button>}
                </>}</td></tr>)}
              {acct.invoices.length === 0 && <tr><td colSpan={7}>No invoices.</td></tr>}
            </tbody>
          </table>
          <div className="row" style={{ marginTop: 10 }}>
            <label>Description <input value={inv.desc} onChange={e => setInv(s => ({ ...s, desc: e.target.value }))} /></label>
            <label>Amount <input value={inv.amount} onChange={e => setInv(s => ({ ...s, amount: e.target.value }))} style={{ width: 110 }} /></label>
            <label>Due date <input type="date" value={inv.due} onChange={e => setInv(s => ({ ...s, due: e.target.value }))} /></label>
            <button onClick={createInvoice} style={{ alignSelf: 'flex-end' }}>Create &amp; issue invoice</button>
          </div>
        </div>

        <div className="row" style={{ alignItems: 'stretch' }}>
          <div className="card" style={{ flex: 1 }}>
            <h3>Scholarships &amp; aid</h3>
            {acct.scholarships.map(s => <p key={s.id} style={{ margin: '4px 0' }}><span className="badge">{fmt(s.amount)}</span> {s.name}{s.sponsor ? ` · ${s.sponsor}` : ''}</p>)}
            {acct.scholarships.length === 0 && <p className="muted-text">None.</p>}
            <div className="row" style={{ marginTop: 10 }}>
              <label>Name <input value={sch.name} onChange={e => setSch(s => ({ ...s, name: e.target.value }))} /></label>
              <label>Sponsor <input value={sch.sponsor} onChange={e => setSch(s => ({ ...s, sponsor: e.target.value }))} /></label>
              <label>Amount <input value={sch.amount} onChange={e => setSch(s => ({ ...s, amount: e.target.value }))} style={{ width: 100 }} /></label>
              <button onClick={award} disabled={!sch.name || !sch.amount} style={{ alignSelf: 'flex-end' }}>Award</button>
            </div>
          </div>
          <div className="card" style={{ flex: 1 }}>
            <h3>Payment plans</h3>
            {acct.plans.map(p => (
              <div key={p.id} style={{ marginBottom: 8 }}>
                <div><b>Plan #{p.id}</b> — {fmt(p.totalAmount)} <span className={`badge ${p.status === 'Completed' ? '' : 'warn'}`}>{p.status}</span></div>
                {p.installments.map(x => <div key={x.id} className={x.overdue ? 'err' : ''} style={{ fontSize: 13, padding: '2px 0' }}>
                  #{x.seq} due {x.dueDate} — {fmt(x.amount)} {x.paid ? '✓ paid' : <button className="link" onClick={() => payInst(x.id)}>Pay</button>}</div>)}
              </div>
            ))}
            <div className="row" style={{ marginTop: 6 }}>
              <label>Total <input value={plan.total} onChange={e => setPlan(s => ({ ...s, total: e.target.value }))} style={{ width: 90 }} /></label>
              <label>#Inst <input value={plan.count} onChange={e => setPlan(s => ({ ...s, count: e.target.value }))} style={{ width: 56 }} /></label>
              <label>1st due <input type="date" value={plan.first} onChange={e => setPlan(s => ({ ...s, first: e.target.value }))} /></label>
              <button className="secondary" onClick={createPlan} style={{ alignSelf: 'flex-end' }}>Create plan</button>
            </div>
          </div>
        </div>
      </>}
    </div>
  )
}
