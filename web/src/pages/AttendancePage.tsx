import { useEffect, useState } from 'react'
import { api, Lookup } from '../api'

type Student = { id: number; studentNumber: string; firstName: string; lastName: string }
const STATUSES = ['Present', 'Absent', 'Late', 'Excused']

export default function AttendancePage() {
  const [courses, setCourses] = useState<Lookup[]>([])
  const [students, setStudents] = useState<Student[]>([])
  const [courseId, setCourseId] = useState('')
  const [date, setDate] = useState('2026-09-01')
  const [marks, setMarks] = useState<Record<number, string>>({})
  const [msg, setMsg] = useState<string | null>(null); const [err, setErr] = useState<string | null>(null)
  const [sumId, setSumId] = useState(''); const [summary, setSummary] = useState<any>(null)

  useEffect(() => {
    api.get<Lookup[]>('/api/lookups/courses').then(setCourses).catch(() => {})
    api.get<{ items: Student[] }>('/api/students?pageSize=50').then(r => { setStudents(r.items); setMarks(Object.fromEntries(r.items.map(s => [s.id, 'Present']))) }).catch(() => {})
  }, [])

  const save = async () => {
    setErr(null); setMsg(null)
    try {
      const body = { courseId: +courseId, date, termId: null, marks: students.map(s => ({ studentId: s.id, status: marks[s.id] ?? 'Present', notes: null })) }
      const r = await api.post<{ marked: number }>('/api/attendance/mark', body)
      setMsg(`Saved attendance for ${r.marked} students.`)
    } catch (e) { setErr((e as Error).message) }
  }
  const loadSummary = async () => { setSummary(await api.get(`/api/attendance/student/${sumId}/summary`)) }

  return (
    <div>
      <h2>Attendance</h2>
      {err && <p className="error">{err}</p>}{msg && <p className="ok">{msg}</p>}
      <div className="card">
        <div className="row">
          <label>Course <select value={courseId} onChange={e => setCourseId(e.target.value)}><option value="">—</option>{courses.map(c => <option key={c.id} value={c.id}>{c.code} {c.name}</option>)}</select></label>
          <label>Date <input type="date" value={date} onChange={e => setDate(e.target.value)} /></label>
          <button onClick={save} disabled={!courseId} style={{ alignSelf: 'flex-end' }}>Save attendance</button>
        </div>
      </div>
      <table className="grid">
        <thead><tr><th>Student #</th><th>Name</th><th>Status</th></tr></thead>
        <tbody>
          {students.map(s => (
            <tr key={s.id}><td>{s.studentNumber}</td><td>{s.lastName}, {s.firstName}</td>
              <td><select value={marks[s.id] ?? 'Present'} onChange={e => setMarks(m => ({ ...m, [s.id]: e.target.value }))}>{STATUSES.map(x => <option key={x}>{x}</option>)}</select></td></tr>
          ))}
          {students.length === 0 && <tr><td colSpan={3}>No students.</td></tr>}
        </tbody>
      </table>

      <div className="card">
        <h3>Student attendance rate</h3>
        <div className="row">
          <label>Student ID <input value={sumId} onChange={e => setSumId(e.target.value)} style={{ width: 100 }} /></label>
          <button className="secondary" onClick={loadSummary} disabled={!sumId} style={{ alignSelf: 'flex-end' }}>Check</button>
        </div>
        {summary && <p style={{ marginBottom: 0 }}>Present {summary.present} · Late {summary.late} · Absent {summary.absent} · Excused {summary.excused} — <b>{summary.attendanceRate}%</b> attendance</p>}
      </div>
    </div>
  )
}
