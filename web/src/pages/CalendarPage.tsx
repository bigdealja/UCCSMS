import { useEffect, useState } from 'react'
import { api, Lookup } from '../api'

type Evt = { id: number; termId: number; name: string; type: string; startDate: string; endDate?: string; notes?: string }
type Window = { addDropDeadline?: string; withdrawalDeadline?: string; registrationOpen: boolean; withdrawalOpen: boolean }
const TYPES = ['TermStart', 'TermEnd', 'AddDropDeadline', 'WithdrawalDeadline', 'ExamStart', 'ExamEnd', 'Holiday', 'Other']
const label = (t: string) => t.replace(/([a-z])([A-Z])/g, '$1 $2')

export default function CalendarPage() {
  const [terms, setTerms] = useState<Lookup[]>([]); const [termId, setTermId] = useState('')
  const [events, setEvents] = useState<Evt[]>([]); const [win, setWin] = useState<Window | null>(null)
  const [f, setF] = useState({ name: '', type: 'Holiday', start: '', end: '', notes: '' })
  const [err, setErr] = useState<string | null>(null)

  useEffect(() => { api.get<Lookup[]>('/api/lookups/terms').then(t => { setTerms(t); if (t[0]) setTermId(String(t[0].id)) }).catch(() => {}) }, [])
  const load = () => { if (!termId) return; api.get<Evt[]>(`/api/calendar?termId=${termId}`).then(setEvents).catch(e => setErr(e.message)); api.get<Window>(`/api/calendar/window/${termId}`).then(setWin).catch(() => {}) }
  useEffect(load, [termId])

  const call = async (fn: () => Promise<void>) => { setErr(null); try { await fn() } catch (e) { setErr((e as Error).message) } }
  const add = () => call(async () => { await api.post('/api/calendar', { termId: +termId, name: f.name, type: f.type, startDate: f.start, endDate: f.end || null, notes: f.notes || null }); setF({ name: '', type: 'Holiday', start: '', end: '', notes: '' }); load() })
  const del = (id: number) => call(async () => { await api.del(`/api/calendar/${id}`); load() })

  return (
    <div>
      <h2>Academic Calendar</h2>
      {err && <p className="error">{err}</p>}
      <div className="card">
        <label>Term <select value={termId} onChange={e => setTermId(e.target.value)}>{terms.map(t => <option key={t.id} value={t.id}>{t.name}</option>)}</select></label>
      </div>

      {win && <div className="row">
        <div className="card" style={{ flex: 1 }}><div className="muted-text">Registration (add/drop)</div>
          <p style={{ margin: '4px 0 0' }}><span className={`badge ${win.registrationOpen ? '' : 'err'}`}>{win.registrationOpen ? 'Open' : 'Closed'}</span>
            {win.addDropDeadline && <span className="muted-text"> · deadline {win.addDropDeadline}</span>}</p></div>
        <div className="card" style={{ flex: 1 }}><div className="muted-text">Course withdrawal</div>
          <p style={{ margin: '4px 0 0' }}><span className={`badge ${win.withdrawalOpen ? '' : 'err'}`}>{win.withdrawalOpen ? 'Open' : 'Closed'}</span>
            {win.withdrawalDeadline && <span className="muted-text"> · deadline {win.withdrawalDeadline}</span>}</p></div>
      </div>}

      <div className="card">
        <h3>Events</h3>
        <table className="grid">
          <thead><tr><th>Date</th><th>Event</th><th>Type</th><th></th></tr></thead>
          <tbody>
            {events.map(e => <tr key={e.id}><td>{e.startDate}{e.endDate ? ` – ${e.endDate}` : ''}</td><td>{e.name}</td>
              <td><span className="badge">{label(e.type)}</span></td><td><button className="link danger" onClick={() => del(e.id)}>Delete</button></td></tr>)}
            {events.length === 0 && <tr><td colSpan={4}>No events for this term.</td></tr>}
          </tbody>
        </table>
        <div className="row" style={{ marginTop: 12 }}>
          <label>Name <input value={f.name} onChange={e => setF(s => ({ ...s, name: e.target.value }))} /></label>
          <label>Type <select value={f.type} onChange={e => setF(s => ({ ...s, type: e.target.value }))}>{TYPES.map(t => <option key={t} value={t}>{label(t)}</option>)}</select></label>
          <label>Start <input type="date" value={f.start} onChange={e => setF(s => ({ ...s, start: e.target.value }))} /></label>
          <label>End <input type="date" value={f.end} onChange={e => setF(s => ({ ...s, end: e.target.value }))} /></label>
          <button onClick={add} disabled={!f.name || !f.start} style={{ alignSelf: 'flex-end' }}>Add event</button>
        </div>
      </div>
    </div>
  )
}
