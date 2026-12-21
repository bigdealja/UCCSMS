import { useEffect, useState } from 'react'
import { api, Lookup } from '../api'

type Room = { id: number; code: string; name: string; campusId: number; capacity: number }
type Clash = { type: string; severity: string; description: string; examId: number; otherExamId?: number; studentId?: number }
type RoomPlacement = { roomId: number; roomCode: string; seats: number }
type PlannedExam = { examId: number; title: string; course: string; start: string; durationMinutes: number; candidates: number; rooms: RoomPlacement[] }
type UnplacedExam = { examId: number; title: string; course: string; candidates: number; reason: string }
type Plan = { planned: PlannedExam[]; unplaced: UnplacedExam[]; slotsConsidered: number }

export default function ExamSchedulingPage() {
  const [rooms, setRooms] = useState<Room[]>([])
  const [terms, setTerms] = useState<Lookup[]>([])
  const [termId, setTermId] = useState(0)
  const [clashes, setClashes] = useState<Clash[] | null>(null)
  const [newRoom, setNewRoom] = useState({ code: '', name: '', campusId: 1, capacity: 30 })
  const [err, setErr] = useState<string | null>(null)
  const [reload, setReload] = useState(0)

  // automatic timetable generation
  const [gen, setGen] = useState({ startDate: '', endDate: '', slotTimes: '09:00, 13:00', maxExamsPerDay: 2, defaultDurationMinutes: 120, includeSaturday: false, includeSunday: true })
  const [plan, setPlan] = useState<Plan | null>(null)
  const [applied, setApplied] = useState<Clash[] | null>(null)
  const [busy, setBusy] = useState(false)

  useEffect(() => { api.get<Room[]>('/api/examscheduling/rooms').then(setRooms).catch(e => setErr(e.message)) }, [reload])
  useEffect(() => { api.get<Lookup[]>('/api/lookups/terms').then(setTerms).catch(() => {}) }, [])

  const go = async (fn: () => Promise<any>) => { setErr(null); try { await fn() } catch (e) { setErr((e as Error).message) } }
  const addRoom = () => go(() => api.post('/api/examscheduling/rooms', newRoom).then(() => { setNewRoom({ ...newRoom, code: '', name: '' }); setReload(x => x + 1) }))
  const checkClashes = () => go(() => api.get<Clash[]>(`/api/examscheduling/clashes/${termId}`).then(setClashes))

  const generate = () => go(async () => {
    setBusy(true); setApplied(null)
    try {
      const body = {
        termId, startDate: gen.startDate, endDate: gen.endDate,
        slotTimes: gen.slotTimes.split(',').map(s => s.trim()).filter(Boolean),
        maxExamsPerDay: gen.maxExamsPerDay, defaultDurationMinutes: gen.defaultDurationMinutes,
        includeSaturday: gen.includeSaturday, includeSunday: gen.includeSunday, rescheduleAll: true,
      }
      setPlan(await api.post<Plan>('/api/examscheduling/generate', body))
    } finally { setBusy(false) }
  })
  const applyPlan = () => go(async () => {
    if (!plan) return
    setBusy(true)
    try {
      const res = await api.post<{ clashes: Clash[] }>(`/api/examscheduling/apply/${termId}`, plan.planned)
      setApplied(res.clashes); setReload(x => x + 1)
    } finally { setBusy(false) }
  })
  const fmt = (s: string) => new Date(s).toLocaleString([], { weekday: 'short', month: 'short', day: 'numeric', hour: '2-digit', minute: '2-digit' })

  return (
    <div>
      <h2>Exam Scheduling</h2>
      <p className="muted-text">Rooms, room allocation, invigilators and special arrangements feed automatic clash
        detection: student overlaps, double-booked rooms/invigilators, over-capacity, and too many exams a day
        (extra-time arrangements are accounted for).</p>
      {err && <p className="error">{err}</p>}

      <div className="card">
        <h3>Exam rooms</h3>
        <div className="row">
          <label>Code <input value={newRoom.code} onChange={e => setNewRoom({ ...newRoom, code: e.target.value })} /></label>
          <label>Name <input value={newRoom.name} onChange={e => setNewRoom({ ...newRoom, name: e.target.value })} /></label>
          <label>Campus ID <input type="number" value={newRoom.campusId} onChange={e => setNewRoom({ ...newRoom, campusId: +e.target.value })} /></label>
          <label>Capacity <input type="number" value={newRoom.capacity} onChange={e => setNewRoom({ ...newRoom, capacity: +e.target.value })} /></label>
          <button disabled={!newRoom.code || !newRoom.name} onClick={addRoom} style={{ alignSelf: 'flex-end' }}>+ Add room</button>
        </div>
        <table className="grid" style={{ marginTop: 12 }}>
          <thead><tr><th>Code</th><th>Name</th><th>Campus</th><th>Capacity</th></tr></thead>
          <tbody>
            {rooms.map(r => <tr key={r.id}><td>{r.code}</td><td>{r.name}</td><td>{r.campusId}</td><td>{r.capacity}</td></tr>)}
            {rooms.length === 0 && <tr><td colSpan={4}>No rooms yet.</td></tr>}
          </tbody>
        </table>
      </div>

      <div className="card">
        <h3>Automatic timetable</h3>
        <p className="muted-text">Pick a term, a date window and the daily sitting times. The generator rebuilds rosters
          from registered enrolments and places the largest cohorts first into the earliest sitting with no student clash,
          within the per-day limit, and with enough room capacity — so the proposal is clash-free by construction. Review it,
          then apply.</p>
        <div className="row">
          <label>Term <select value={termId} onChange={e => setTermId(+e.target.value)}>
            <option value={0}>— select —</option>{terms.map(t => <option key={t.id} value={t.id}>{t.name}</option>)}</select></label>
          <label>From <input type="date" value={gen.startDate} onChange={e => setGen({ ...gen, startDate: e.target.value })} /></label>
          <label>To <input type="date" value={gen.endDate} onChange={e => setGen({ ...gen, endDate: e.target.value })} /></label>
          <label>Sitting times <input value={gen.slotTimes} onChange={e => setGen({ ...gen, slotTimes: e.target.value })} placeholder="09:00, 13:00" /></label>
          <label>Max/day <input type="number" style={{ width: 60 }} value={gen.maxExamsPerDay} onChange={e => setGen({ ...gen, maxExamsPerDay: +e.target.value })} /></label>
          <label>Default mins <input type="number" style={{ width: 70 }} value={gen.defaultDurationMinutes} onChange={e => setGen({ ...gen, defaultDurationMinutes: +e.target.value })} /></label>
          <label style={{ alignSelf: 'flex-end' }}><input type="checkbox" checked={gen.includeSaturday} onChange={e => setGen({ ...gen, includeSaturday: e.target.checked })} /> Sat</label>
          <label style={{ alignSelf: 'flex-end' }}><input type="checkbox" checked={gen.includeSunday} onChange={e => setGen({ ...gen, includeSunday: e.target.checked })} /> Sun</label>
          <button disabled={!termId || !gen.startDate || !gen.endDate || busy} onClick={generate} style={{ alignSelf: 'flex-end' }}>Generate</button>
        </div>

        {plan && (<>
          <div className="row" style={{ marginTop: 12, alignItems: 'center' }}>
            <span className="badge">{plan.planned.length} placed</span>
            {plan.unplaced.length > 0 && <span className="badge err">{plan.unplaced.length} unplaced</span>}
            <span className="muted-text">across {plan.slotsConsidered} sittings</span>
            {plan.planned.length > 0 && <button disabled={busy} onClick={applyPlan}>Apply this timetable</button>}
          </div>
          <table className="grid" style={{ marginTop: 10 }}>
            <thead><tr><th>Course</th><th>Exam</th><th>Sitting</th><th>Mins</th><th>Cand.</th><th>Rooms</th></tr></thead>
            <tbody>
              {plan.planned.map(p => <tr key={p.examId}>
                <td>{p.course}</td><td>{p.title}</td><td>{fmt(p.start)}</td><td>{p.durationMinutes}</td><td>{p.candidates}</td>
                <td>{p.rooms.map(r => `${r.roomCode} (${r.seats})`).join(', ')}</td></tr>)}
            </tbody>
          </table>
          {plan.unplaced.length > 0 && <table className="grid" style={{ marginTop: 10 }}>
            <thead><tr><th>Course</th><th>Exam</th><th>Cand.</th><th>Why unplaced</th></tr></thead>
            <tbody>{plan.unplaced.map(u => <tr key={u.examId} className="warning">
              <td>{u.course}</td><td>{u.title}</td><td>{u.candidates}</td><td>{u.reason}</td></tr>)}</tbody>
          </table>}
          {applied && (applied.length === 0
            ? <p className="ok" style={{ marginTop: 10 }}>Applied — exams scheduled, no clashes ✓</p>
            : <p className="error" style={{ marginTop: 10 }}>Applied with {applied.length} residual clash(es) — see clash check below.</p>)}
        </>)}
      </div>

      <div className="card">
        <h3>Clash check</h3>
        <div className="row">
          <label>Term <select value={termId} onChange={e => setTermId(+e.target.value)}>
            <option value={0}>— select —</option>{terms.map(t => <option key={t.id} value={t.id}>{t.name}</option>)}</select></label>
          <button disabled={!termId} onClick={checkClashes} style={{ alignSelf: 'flex-end' }}>Run clash check</button>
        </div>
        {clashes && (clashes.length === 0
          ? <p className="ok" style={{ marginTop: 12 }}>No clashes found ✓</p>
          : <table className="grid" style={{ marginTop: 12 }}>
              <thead><tr><th>Type</th><th>Severity</th><th>Detail</th></tr></thead>
              <tbody>{clashes.map((c, i) => <tr key={i} className={c.severity === 'Error' ? 'error' : 'warning'}>
                <td>{c.type}</td><td>{c.severity}</td><td>{c.description}</td></tr>)}</tbody>
            </table>)}
      </div>
    </div>
  )
}
