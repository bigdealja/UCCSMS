import { useState } from 'react'
import { api } from '../api'

type Course = { code: string; title: string; credits: number; grade?: string; qualityPoints: number; countsInGpa: boolean }
type TermRow = { term: string; courses: Course[]; termGpa: number; termCredits: number; cumulativeGpa: number; cumulativeCredits: number; standing: string }
type Record = { studentId: number; studentNumber: string; name: string; programme: string; level: string; cgpa: number; creditsEarned: number; creditsRequired: number; currentStanding: string; eligible: boolean; terms: TermRow[] }

const standingLabel = (s: string) => s === 'GoodStanding' ? 'Good Standing' : s === 'DeansList' ? "Dean's List" : s
const standingClass = (s: string) => s === 'Probation' ? 'warn' : s === 'Suspension' ? 'err' : ''

export default function TranscriptPage() {
  const [sid, setSid] = useState('1')
  const [rec, setRec] = useState<Record | null>(null)
  const [err, setErr] = useState<string | null>(null)

  const load = async () => {
    setErr(null)
    try { setRec(await api.get<Record>(`/api/academic-record/${sid}`)) }
    catch (e) { setErr((e as Error).message) }
  }
  const downloadPdf = async () => {
    setErr(null)
    try {
      const res = await fetch(`/api/pdf/transcript/${sid}`)
      if (!res.ok) throw new Error(`${res.status} ${res.statusText}`)
      const blob = await res.blob()
      const url = URL.createObjectURL(blob)
      window.open(url, '_blank')
    } catch (e) { setErr((e as Error).message) }
  }

  return (
    <div>
      <h2>Transcript &amp; Academic Standing</h2>
      {err && <p className="error">{err}</p>}
      <div className="card">
        <div className="row">
          <label>Student ID <input value={sid} onChange={e => setSid(e.target.value)} style={{ width: 100 }} /></label>
          <button onClick={load} style={{ alignSelf: 'flex-end' }}>Load transcript</button>
          <button className="secondary" onClick={downloadPdf} disabled={!rec} style={{ alignSelf: 'flex-end' }}>Download PDF</button>
        </div>
      </div>

      {rec && <>
        <div className="card">
          <div className="row between">
            <div><h3 style={{ margin: 0, border: 'none' }}>{rec.name}</h3>
              <span className="muted-text">{rec.studentNumber} · {rec.programme} ({rec.level})</span></div>
            <span className={`badge ${standingClass(rec.currentStanding)}`} style={{ fontSize: 13 }}>{standingLabel(rec.currentStanding)}</span>
          </div>
          <div className="row" style={{ marginTop: 10 }}>
            <div className="card" style={{ flex: 1, textAlign: 'center', margin: 0 }}><div style={{ fontSize: 26, fontWeight: 700 }}>{rec.cgpa.toFixed(2)}</div><div className="muted-text">Cumulative GPA</div></div>
            <div className="card" style={{ flex: 1, textAlign: 'center', margin: 0 }}><div style={{ fontSize: 26, fontWeight: 700 }}>{rec.creditsEarned}/{rec.creditsRequired}</div><div className="muted-text">Credits earned</div></div>
            <div className="card" style={{ flex: 1, textAlign: 'center', margin: 0 }}><div style={{ fontSize: 26, fontWeight: 700 }} className={rec.eligible ? 'ok' : 'warn'}>{rec.eligible ? '✓' : '—'}</div><div className="muted-text">{rec.eligible ? 'Eligible to graduate' : 'In progress'}</div></div>
          </div>
        </div>

        {rec.terms.map((t, i) => (
          <div key={i} className="card">
            <div className="row between">
              <h3 style={{ margin: 0, border: 'none' }}>{t.term}</h3>
              <span className={`badge ${standingClass(t.standing)}`}>{standingLabel(t.standing)}</span>
            </div>
            <table className="grid" style={{ marginTop: 10 }}>
              <thead><tr><th>Code</th><th>Course</th><th>Credits</th><th>Grade</th><th>Pts</th></tr></thead>
              <tbody>
                {t.courses.map((c, j) => <tr key={j}><td>{c.code}</td><td>{c.title}</td><td>{c.credits}</td><td><b>{c.grade ?? '—'}</b></td>
                  <td>{c.countsInGpa ? c.qualityPoints.toFixed(1) : '—'}</td></tr>)}
              </tbody>
            </table>
            <p className="muted-text" style={{ marginBottom: 0 }}>Term GPA <b>{t.termGpa.toFixed(2)}</b> · Cumulative GPA <b>{t.cumulativeGpa.toFixed(2)}</b> · Credits to date <b>{t.cumulativeCredits}</b></p>
          </div>
        ))}
        {rec.terms.length === 0 && <div className="card">No graded terms yet.</div>}
      </>}
    </div>
  )
}
