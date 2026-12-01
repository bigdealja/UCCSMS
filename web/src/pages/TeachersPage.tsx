import { useEffect, useState } from 'react'
import { api } from '../api'

type Staff = { id: number; staffNumber: string; firstName: string; lastName: string; email?: string; department?: string; title?: string; isActive: boolean }

export default function TeachersPage() {
  const [staff, setStaff] = useState<Staff[]>([])
  const [f, setF] = useState({ staffNumber: '', firstName: '', lastName: '', email: '', department: '', title: '' })
  const [err, setErr] = useState<string | null>(null)
  const load = () => api.get<Staff[]>('/api/staff').then(setStaff).catch(e => setErr(e.message))
  useEffect(() => { load() }, [])
  const add = async () => {
    setErr(null)
    try { await api.post('/api/staff', { ...f, isActive: true }); setF({ staffNumber: '', firstName: '', lastName: '', email: '', department: '', title: '' }); load() }
    catch (e) { setErr((e as Error).message) }
  }
  const up = (k: string, v: string) => setF(s => ({ ...s, [k]: v }))
  return (
    <div>
      <h2>Teachers &amp; Staff</h2>
      {err && <p className="error">{err}</p>}
      <div className="card">
        <h3>Add staff member</h3>
        <div className="row">
          <label>Staff # <input value={f.staffNumber} onChange={e => up('staffNumber', e.target.value)} style={{ width: 110 }} /></label>
          <label>First name <input value={f.firstName} onChange={e => up('firstName', e.target.value)} /></label>
          <label>Last name <input value={f.lastName} onChange={e => up('lastName', e.target.value)} /></label>
          <label>Email <input value={f.email} onChange={e => up('email', e.target.value)} /></label>
          <label>Department <input value={f.department} onChange={e => up('department', e.target.value)} /></label>
          <label>Title <input value={f.title} onChange={e => up('title', e.target.value)} /></label>
          <button onClick={add} disabled={!f.staffNumber || !f.firstName} style={{ alignSelf: 'flex-end' }}>Add</button>
        </div>
      </div>
      <table className="grid">
        <thead><tr><th>Staff #</th><th>Name</th><th>Title</th><th>Department</th><th>Email</th><th>Status</th></tr></thead>
        <tbody>
          {staff.map(s => <tr key={s.id}><td>{s.staffNumber}</td><td>{s.lastName}, {s.firstName}</td><td>{s.title}</td><td>{s.department}</td><td>{s.email}</td>
            <td><span className={`badge ${s.isActive ? '' : 'warn'}`}>{s.isActive ? 'Active' : 'Inactive'}</span></td></tr>)}
          {staff.length === 0 && <tr><td colSpan={6}>No staff yet.</td></tr>}
        </tbody>
      </table>
    </div>
  )
}
