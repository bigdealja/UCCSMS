import { useEffect, useState } from 'react'
import { api } from '../api'

type Providers = { email: string; emailExternal: boolean; sms: string; smsExternal: boolean }
type Outbox = {
  id: number; channel: number; to: string; subject?: string; body: string
  status: number; provider: string; providerRef?: string; error?: string; sentUtc: string
}
type Dispatch = { success: boolean; provider: string; status: string; reference?: string; error?: string }

const CHANNEL = ['Email', 'SMS']
const STATUS = ['Logged', 'Sent', 'Failed']
const STATUS_CLASS = ['badge warn', 'badge', 'badge err']

export default function NotificationsPage() {
  const [prov, setProv] = useState<Providers | null>(null)
  const [outbox, setOutbox] = useState<Outbox[]>([])
  const [err, setErr] = useState<string | null>(null)
  const [msg, setMsg] = useState<string | null>(null)

  // compose
  const [channel, setChannel] = useState<'email' | 'sms'>('email')
  const [to, setTo] = useState('')
  const [subject, setSubject] = useState('')
  const [body, setBody] = useState('')
  const [noticeId, setNoticeId] = useState('')

  const load = () => {
    api.get<Providers>('/api/messaging/providers').then(setProv).catch(e => setErr(e.message))
    api.get<Outbox[]>('/api/messaging/outbox?take=50').then(setOutbox).catch(e => setErr(e.message))
  }
  useEffect(load, [])

  const send = async () => {
    setErr(null); setMsg(null)
    try {
      let r: Dispatch
      if (channel === 'email') r = await api.post<Dispatch>('/api/messaging/email', { to, subject, body })
      else r = await api.post<Dispatch>('/api/messaging/sms', { to, text: body })
      setMsg(`${r.status} via ${r.provider}${r.error ? ` — ${r.error}` : ''}`)
      setTo(''); setSubject(''); setBody(''); load()
    } catch (e: any) { setErr(e.message) }
  }
  const broadcast = async () => {
    setErr(null); setMsg(null)
    try {
      const r = await api.post<{ recipients: number }>(`/api/messaging/broadcast-notice/${noticeId}`, {})
      setMsg(`Queued to ${r.recipients} student(s).`); load()
    } catch (e: any) { setErr(e.message) }
  }

  return (
    <div>
      <h2>Notifications &amp; Delivery</h2>
      {prov && (
        <div className="row">
          <div className="tile teal"><div className="tile-num" style={{ fontSize: 22 }}>{prov.email}</div>
            <div className="tile-label">E-mail provider {prov.emailExternal ? '(live send)' : '(log only)'}</div></div>
          <div className="tile blue"><div className="tile-num" style={{ fontSize: 22 }}>{prov.sms}</div>
            <div className="tile-label">SMS provider {prov.smsExternal ? '(live send)' : '(log only)'}</div></div>
        </div>
      )}
      {!prov?.emailExternal && (
        <p className="muted-text" style={{ marginTop: 4 }}>
          No external provider is configured, so messages are recorded in the delivery log but not actually sent.
          Set <code>Notifications:Email:Provider=Smtp</code> or <code>Notifications:Sms:Provider=Webhook</code> to deliver through the
          institution's own mail server / SMS gateway.
        </p>
      )}

      {err && <p className="error">{err}</p>}
      {msg && <p style={{ color: 'var(--teal)', fontWeight: 600 }}>{msg}</p>}

      <div className="row" style={{ alignItems: 'stretch' }}>
        <div className="card" style={{ flex: 2 }}>
          <h3>Send a message</h3>
          <div style={{ display: 'flex', gap: 8, marginBottom: 8 }}>
            <label><input type="radio" checked={channel === 'email'} onChange={() => setChannel('email')} /> E-mail</label>
            <label><input type="radio" checked={channel === 'sms'} onChange={() => setChannel('sms')} /> SMS</label>
          </div>
          <input placeholder={channel === 'email' ? 'Recipient e-mail' : 'Recipient phone'} value={to} onChange={e => setTo(e.target.value)} style={{ width: '100%', marginBottom: 6 }} />
          {channel === 'email' && <input placeholder="Subject" value={subject} onChange={e => setSubject(e.target.value)} style={{ width: '100%', marginBottom: 6 }} />}
          <textarea placeholder="Message" value={body} onChange={e => setBody(e.target.value)} rows={4} style={{ width: '100%', marginBottom: 6 }} />
          <button className="" onClick={send} disabled={!to || !body}>Send</button>
        </div>
        <div className="card" style={{ flex: 1 }}>
          <h3>Broadcast a notice</h3>
          <p className="muted-text">E-mail a published notice to all active students who have an address on file.</p>
          <input placeholder="Notice ID" value={noticeId} onChange={e => setNoticeId(e.target.value)} style={{ width: '100%', marginBottom: 6 }} />
          <button className="" onClick={broadcast} disabled={!noticeId}>Broadcast</button>
        </div>
      </div>

      <div className="card">
        <h3>Delivery log</h3>
        <table className="grid">
          <thead><tr><th>When</th><th>Channel</th><th>To</th><th>Subject / Text</th><th>Provider</th><th>Status</th></tr></thead>
          <tbody>
            {outbox.length === 0 && <tr><td colSpan={6} className="muted-text">Nothing sent yet.</td></tr>}
            {outbox.map(o => (
              <tr key={o.id}>
                <td>{new Date(o.sentUtc).toLocaleString()}</td>
                <td>{CHANNEL[o.channel]}</td>
                <td>{o.to}</td>
                <td>{o.subject ? <strong>{o.subject}</strong> : o.body.slice(0, 60)}</td>
                <td>{o.provider}</td>
                <td><span className={STATUS_CLASS[o.status]}>{STATUS[o.status]}</span>{o.error && <div className="error" style={{ fontSize: 11 }}>{o.error}</div>}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  )
}
