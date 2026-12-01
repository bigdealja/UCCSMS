import { useEffect, useState } from 'react'
import { api } from '../api'

type Guardian = { id: number; firstName: string; lastName: string; email?: string; phone?: string; relationship?: string }
type Child = { studentId: number; studentNumber: string; name: string; status: string; balance: number; attendanceRate: number }
type Portal = { guardianId: number; guardianName: string; children: Child[] }

export default function GuardiansPage() {
  const [guardians, setGuardians] = useState<Guardian[]>([])
  const [f, setF] = useState({ firstName: '', lastName: '', email: '', phone: '', relationship: 'Mother' })
  const [link, setLink] = useState({ studentId: '', guardianId: '', isPrimary: true })
  const [portal, setPortal] = useState<Portal | null>(null)
  const [err, setErr] = useState<string | null>(null); const [msg, setMsg] = useState<string | null>(null)

  const load = () => api.get<Guardian[]>('/api/guardians').then(setGuardians).catch(e => setErr(e.message))
  useEffect(() => { load() }, [])

  const add = async () => {
    setErr(null)
    try { await api.post('/api/guardians', f); setF({ firstName: '', lastName: '', email: '', phone: '', relationship: 'Mother' }); load() }
    catch (e) { setErr((e as Error).message) }
  }
  const doLink = async () => {
    setErr(null); setMsg(null)
    try { await api.post('/api/guardians/link', { studentId: +link.studentId, guardianId: +link.guardianId, isPrimary: link.isPrimary }); setMsg('Linked.') }
    catch (e) { setErr((e as Error).message) }
  }
  const viewPortal = async (id: number) => { setErr(null); try { setPortal(await api.get<Portal>(`/api/guardians/${id}/portal`)) } catch (e) { setErr((e as Error).message) } }

  return (
    <div>
      <h2>Parents &amp; Guardians</h2>
      {err && <p className="error">{err}</p>}{msg && <p className="ok">{msg}</p>}

      <div className="row" style={{ alignItems: 'stretch' }}>
        <div className="card" style={{ flex: 1 }}>
          <h3>Add guardian</h3>
          <div className="row">
            <label>First name <input value={f.firstName} onChange={e => setF(s => ({ ...s, firstName: e.target.value }))} /></label>
            <label>Last name <input value={f.lastName} onChange={e => setF(s => ({ ...s, lastName: e.target.value }))} /></label>
            <label>Relationship <input value={f.relationship} onChange={e => setF(s => ({ ...s, relationship: e.target.value }))} style={{ width: 110 }} /></label>
          </div>
          <div className="row" style={{ marginTop: 10 }}>
            <label>Email <input value={f.email} onChange={e => setF(s => ({ ...s, email: e.target.value }))} /></label>
            <label>Phone <input value={f.phone} onChange={e => setF(s => ({ ...s, phone: e.target.value }))} style={{ width: 130 }} /></label>
            <button onClick={add} disabled={!f.firstName || !f.lastName} style={{ alignSelf: 'flex-end' }}>Add</button>
          </div>
        </div>
        <div className="card" style={{ flex: 1 }}>
          <h3>Link guardian to student</h3>
          <div className="row">
            <label>Student ID <input value={link.studentId} onChange={e => setLink(s => ({ ...s, studentId: e.target.value }))} style={{ width: 100 }} /></label>
            <label>Guardian ID <input value={link.guardianId} onChange={e => setLink(s => ({ ...s, guardianId: e.target.value }))} style={{ width: 100 }} /></label>
            <label style={{ alignSelf: 'flex-end' }}><input type="checkbox" checked={link.isPrimary} onChange={e => setLink(s => ({ ...s, isPrimary: e.target.checked }))} /> Primary</label>
            <button onClick={doLink} disabled={!link.studentId || !link.guardianId} style={{ alignSelf: 'flex-end' }}>Link</button>
          </div>
        </div>
      </div>

      <table className="grid">
        <thead><tr><th>ID</th><th>Name</th><th>Relationship</th><th>Email</th><th>Phone</th><th></th></tr></thead>
        <tbody>
          {guardians.map(g => <tr key={g.id}><td>{g.id}</td><td>{g.lastName}, {g.firstName}</td><td>{g.relationship}</td><td>{g.email}</td><td>{g.phone}</td>
            <td><button className="link" onClick={() => viewPortal(g.id)}>Parent view</button></td></tr>)}
          {guardians.length === 0 && <tr><td colSpan={6}>No guardians yet.</td></tr>}
        </tbody>
      </table>

      {portal && (
        <div className="card success-box">
          <h3>Parent portal — {portal.guardianName}</h3>
          {portal.children.length === 0 ? <p className="muted-text">No linked children.</p> : (
            <table className="grid" style={{ marginTop: 8 }}>
              <thead><tr><th>Student #</th><th>Name</th><th>Status</th><th>Balance</th><th>Attendance</th></tr></thead>
              <tbody>{portal.children.map(c => <tr key={c.studentId}><td>{c.studentNumber}</td><td>{c.name}</td><td>{c.status}</td>
                <td>{c.balance.toLocaleString()}</td><td>{c.attendanceRate}%</td></tr>)}</tbody>
            </table>
          )}
        </div>
      )}
    </div>
  )
}
