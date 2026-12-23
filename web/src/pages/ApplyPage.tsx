import { useEffect, useState } from 'react'
import { api } from '../api'

type Programme = { id: number; code: string; name: string; level: string }
type Intake = { id: number; name: string; year: number }
type Options = { programmes: Programme[]; intakes: Intake[] }

type Status = {
  applicationNumber: string; applicantName: string; programmeName: string; intakeName: string
  status: string; statusLabel: string; nextStep: string
  offerOpen: boolean; offerCategory: string | null; offerResponse: string
}

const thisYear = new Date().getFullYear()

/** Public, no-login applicant portal — served outside the authenticated app shell. */
export default function ApplyPage() {
  const [tab, setTab] = useState<'apply' | 'track'>('apply')
  return (
    <div className="portal">
      <header className="portal-head">
        <div className="portal-brand">
          <span className="logo">
            <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="#fff" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round"><path d="M22 10L12 5 2 10l10 5 10-5z"/><path d="M6 12v5c0 1 2.7 2.5 6 2.5s6-1.5 6-2.5v-5"/></svg>
          </span>
          <div>
            <strong>University of the Commonwealth Caribbean</strong>
            <span>Online Admissions</span>
          </div>
        </div>
      </header>

      <div className="portal-body">
        <div className="portal-tabs">
          <button className={tab === 'apply' ? '' : 'secondary'} onClick={() => setTab('apply')}>Apply now</button>
          <button className={tab === 'track' ? '' : 'secondary'} onClick={() => setTab('track')}>Track my application</button>
        </div>
        {tab === 'apply' ? <ApplyForm onTrack={() => setTab('track')} /> : <TrackPanel />}
        <p className="portal-foot">Already a student? <a href="/">Sign in to UCCSMS</a></p>
      </div>
    </div>
  )
}

function ApplyForm({ onTrack }: { onTrack: () => void }) {
  const [opt, setOpt] = useState<Options>({ programmes: [], intakes: [] })
  const [form, setForm] = useState({
    firstName: '', lastName: '', email: '', phone: '', dateOfBirth: '',
    programmeId: 0, intakeTermId: 0, isMatureEntrant: false, isInternational: false,
  })
  const [error, setError] = useState<string | null>(null)
  const [ref, setRef] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  useEffect(() => { api.get<Options>('/api/apply/options').then(setOpt).catch(() => {}) }, [])

  const upd = (k: keyof typeof form) => (e: React.ChangeEvent<HTMLInputElement | HTMLSelectElement>) => {
    const t = e.target
    const v = t instanceof HTMLInputElement && t.type === 'checkbox' ? t.checked
      : (k === 'programmeId' || k === 'intakeTermId') ? +t.value : t.value
    setForm({ ...form, [k]: v })
  }

  const submit = async (e: React.FormEvent) => {
    e.preventDefault(); setError(null); setBusy(true)
    try {
      const r = await api.post<{ applicationNumber: string }>('/api/apply', form)
      setRef(r.applicationNumber)
    } catch (err) { setError((err as Error).message) } finally { setBusy(false) }
  }

  if (ref) return (
    <div className="card portal-card">
      <div className="ok-badge">✓</div>
      <h2>Application submitted</h2>
      <p>Thank you, {form.firstName}. Your application has been received.</p>
      <p className="muted-text">Keep this reference — you’ll need it (with your e-mail) to track your application:</p>
      <div className="ref-box">{ref}</div>
      <p className="muted-text">We’ve recorded your e-mail as <strong>{form.email}</strong>. The admissions office will
        begin its review shortly.</p>
      <button onClick={onTrack}>Track this application →</button>
    </div>
  )

  return (
    <form onSubmit={submit} className="card portal-card">
      <h2>Apply to UCC</h2>
      <p className="muted-text">Start your application below. It only takes a few minutes, and you can track
        progress any time with the reference we give you.</p>
      {error && <p className="error">{error}</p>}

      <div className="form-grid">
        <label>First name <input value={form.firstName} onChange={upd('firstName')} required /></label>
        <label>Last name <input value={form.lastName} onChange={upd('lastName')} required /></label>
      </div>
      <div className="form-grid">
        <label>Email <input type="email" value={form.email} onChange={upd('email')} required
          placeholder="you@example.com" /></label>
        <label>Phone <input value={form.phone} onChange={upd('phone')} placeholder="optional" /></label>
      </div>
      <label>Date of birth <input type="date" value={form.dateOfBirth} onChange={upd('dateOfBirth')} max={`${thisYear}-12-31`} /></label>

      <label>Programme
        <select value={form.programmeId} onChange={upd('programmeId')} required>
          <option value={0} disabled>Choose a programme…</option>
          {opt.programmes.map(p => <option key={p.id} value={p.id}>{p.name} ({p.level})</option>)}
        </select>
      </label>
      <label>Intake
        <select value={form.intakeTermId} onChange={upd('intakeTermId')} required>
          <option value={0} disabled>Choose an intake…</option>
          {opt.intakes.map(t => <option key={t.id} value={t.id}>{t.name}</option>)}
        </select>
      </label>

      <label className="check"><input type="checkbox" checked={form.isMatureEntrant} onChange={upd('isMatureEntrant')} /> I am applying as a mature entrant</label>
      <label className="check"><input type="checkbox" checked={form.isInternational} onChange={upd('isInternational')} /> I am an international applicant</label>

      <button type="submit" disabled={busy}>{busy ? 'Submitting…' : 'Submit application'}</button>
    </form>
  )
}

function TrackPanel() {
  const [number, setNumber] = useState('')
  const [email, setEmail] = useState('')
  const [status, setStatus] = useState<Status | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  const look = async (e: React.FormEvent) => {
    e.preventDefault(); setError(null); setStatus(null); setBusy(true)
    try {
      const s = await api.get<Status>(`/api/apply/status?number=${encodeURIComponent(number)}&email=${encodeURIComponent(email)}`)
      setStatus(s)
    } catch { setError('No application found for that reference and e-mail. Check both and try again.') }
    finally { setBusy(false) }
  }

  const respond = async (response: string) => {
    setError(null); setBusy(true)
    try {
      const s = await api.post<Status>('/api/apply/offer-response', { applicationNumber: number, email, response })
      setStatus(s)
    } catch (err) { setError((err as Error).message) } finally { setBusy(false) }
  }

  return (
    <div className="card portal-card">
      <h2>Track my application</h2>
      <form onSubmit={look}>
        <label>Application reference <input value={number} onChange={e => setNumber(e.target.value)} placeholder="APP-2026-XXXXXX" required /></label>
        <label>Email on your application <input type="email" value={email} onChange={e => setEmail(e.target.value)} placeholder="you@example.com" required /></label>
        <button type="submit" disabled={busy}>{busy ? 'Checking…' : 'Check status'}</button>
      </form>
      {error && <p className="error" style={{ marginTop: 14 }}>{error}</p>}

      {status && (
        <div className="status-card">
          <div className="status-top">
            <div>
              <div className="muted-text">{status.applicationNumber}</div>
              <strong>{status.applicantName}</strong>
            </div>
            <span className={'badge' + (status.offerOpen ? '' : status.status === 'Declined' || status.status === 'Withdrawn' ? ' err' : status.status === 'Submitted' || status.status === 'UnderReview' ? ' warn' : '')}>
              {status.statusLabel}
            </span>
          </div>
          <div className="status-meta">
            <span><span className="muted-text">Programme</span><br/>{status.programmeName}</span>
            <span><span className="muted-text">Intake</span><br/>{status.intakeName}</span>
            <span><span className="muted-text">Your response</span><br/>{status.offerResponse}</span>
          </div>
          <p className="next-step">{status.nextStep}</p>

          {status.offerOpen && (
            <div className="offer-actions">
              <p className="muted-text">You’ve been made an offer ({status.offerCategory}). Please respond:</p>
              <div className="offer-btns">
                <button onClick={() => respond('Accepted')} disabled={busy}>Accept offer</button>
                <button className="secondary" onClick={() => respond('Deferred')} disabled={busy}>Defer</button>
                <button className="link danger" onClick={() => respond('Declined')} disabled={busy}>Decline</button>
              </div>
            </div>
          )}
        </div>
      )}
    </div>
  )
}
