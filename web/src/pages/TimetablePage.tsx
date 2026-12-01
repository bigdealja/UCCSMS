import { useEffect, useState } from 'react'
import { api, Lookup } from '../api'

type Slot = { id: number; courseId: number; course: string; day: string; start: string; end: string; room?: string; instructor?: string }
const DAYS = ['Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday', 'Sunday']

export default function TimetablePage() {
  const [slots, setSlots] = useState<Slot[]>([])
  const [courses, setCourses] = useState<Lookup[]>([])
  const [f, setF] = useState({ courseId: '', day: 'Monday', start: '09:00', end: '10:30', room: '' })
  const [err, setErr] = useState<string | null>(null)
  const load = () => api.get<Slot[]>('/api/timetable').then(setSlots).catch(e => setErr(e.message))
  useEffect(() => { load(); api.get<Lookup[]>('/api/lookups/courses').then(setCourses).catch(() => {}) }, [])
  const add = async () => {
    setErr(null)
    try {
      await api.post('/api/timetable', { courseId: +f.courseId, termId: null, day: f.day, startTime: f.start + ':00', endTime: f.end + ':00', room: f.room, staffFacultyId: null })
      load()
    } catch (e) { setErr((e as Error).message) }
  }
  const del = async (id: number) => { await api.del(`/api/timetable/${id}`); load() }
  const up = (k: string, v: string) => setF(s => ({ ...s, [k]: v }))

  return (
    <div>
      <h2>Class Timetable</h2>
      {err && <p className="error">{err}</p>}
      <div className="card">
        <h3>Add a class slot</h3>
        <div className="row">
          <label>Course <select value={f.courseId} onChange={e => up('courseId', e.target.value)}><option value="">—</option>{courses.map(c => <option key={c.id} value={c.id}>{c.code} {c.name}</option>)}</select></label>
          <label>Day <select value={f.day} onChange={e => up('day', e.target.value)}>{DAYS.map(d => <option key={d}>{d}</option>)}</select></label>
          <label>Start <input type="time" value={f.start} onChange={e => up('start', e.target.value)} /></label>
          <label>End <input type="time" value={f.end} onChange={e => up('end', e.target.value)} /></label>
          <label>Room <input value={f.room} onChange={e => up('room', e.target.value)} style={{ width: 90 }} /></label>
          <button onClick={add} disabled={!f.courseId} style={{ alignSelf: 'flex-end' }}>Add</button>
        </div>
      </div>

      <div className="row" style={{ alignItems: 'stretch' }}>
        {DAYS.slice(0, 5).map(day => (
          <div key={day} className="card" style={{ flex: 1, minWidth: 150 }}>
            <h3>{day}</h3>
            {slots.filter(s => s.day === day).length === 0 && <p className="muted-text">No classes.</p>}
            {slots.filter(s => s.day === day).map(s => (
              <div key={s.id} style={{ padding: '8px 0', borderBottom: '1px solid #eef1f4' }}>
                <div style={{ fontWeight: 600 }}>{s.start}–{s.end}</div>
                <div>{s.course}</div>
                <div className="muted-text">{s.room}{s.instructor ? ` · ${s.instructor}` : ''}</div>
                <button className="link danger" onClick={() => del(s.id)}>Remove</button>
              </div>
            ))}
          </div>
        ))}
      </div>
    </div>
  )
}
