import { useEffect, useState } from 'react'
import { api } from '../api'

type NC = { name: string; count: number }
type PassRate = { course: string; graded: number; passed: number; passRate: number }
type Funnel = { leads: number; applications: number; accepted: number; enrolled: number; conversionRate: number }
type Finance = { charges: number; payments: number; outstanding: number; studentsWithHolds: number }
type Overview = {
  totalStudents: number; activeStudents: number; graduates: number
  studentsByStatus: NC[]; enrollmentByProgramme: NC[]; gradeDistribution: NC[]; standingSummary: NC[]
  passRates: PassRate[]; admissions: Funnel; finance: Finance
}
const fmt = (n: number) => n.toLocaleString(undefined, { maximumFractionDigits: 2 })
const label = (s: string) => s.replace(/([a-z])([A-Z])/g, '$1 $2')

function Bars({ data }: { data: NC[] }) {
  const max = Math.max(1, ...data.map(d => d.count))
  if (data.length === 0) return <p className="muted-text">No data.</p>
  return <div style={{ display: 'flex', flexDirection: 'column', gap: 6, marginTop: 4 }}>
    {data.map(d => <div key={d.name} style={{ display: 'flex', alignItems: 'center', gap: 8, fontSize: 13 }}>
      <div style={{ width: 150, textAlign: 'right', color: 'var(--ink-2)' }}>{label(d.name)}</div>
      <div style={{ flex: 1, background: 'var(--line-soft)', borderRadius: 4 }}>
        <div style={{ width: `${(d.count / max) * 100}%`, minWidth: 2, height: 18, background: 'var(--teal)', borderRadius: 4 }} /></div>
      <div style={{ width: 30, fontWeight: 600 }}>{d.count}</div>
    </div>)}
  </div>
}

export default function AnalyticsPage() {
  const [o, setO] = useState<Overview | null>(null); const [err, setErr] = useState<string | null>(null)
  useEffect(() => { api.get<Overview>('/api/reports/overview').then(setO).catch(e => setErr(e.message)) }, [])
  const dl = (path: string) => window.open(path, '_blank')

  if (err) return <div><h2>Reports &amp; Analytics</h2><p className="error">{err}</p></div>
  if (!o) return <div><h2>Reports &amp; Analytics</h2><p>Loading…</p></div>

  return (
    <div>
      <h2>Reports &amp; Analytics</h2>
      <div className="row">
        <div className="tile teal"><div className="tile-num">{o.totalStudents}</div><div className="tile-label">Total students</div></div>
        <div className="tile blue"><div className="tile-num">{o.activeStudents}</div><div className="tile-label">Active</div></div>
        <div className="tile purple"><div className="tile-num">{o.graduates}</div><div className="tile-label">Graduates</div></div>
        <div className="tile amber"><div className="tile-num">{o.admissions.conversionRate}%</div><div className="tile-label">Admissions conversion</div></div>
      </div>

      <div className="row" style={{ alignItems: 'stretch' }}>
        <div className="card" style={{ flex: 1 }}><h3>Students by status</h3><Bars data={o.studentsByStatus} /></div>
        <div className="card" style={{ flex: 1 }}><h3>Active enrolment by programme</h3><Bars data={o.enrollmentByProgramme} /></div>
      </div>
      <div className="row" style={{ alignItems: 'stretch' }}>
        <div className="card" style={{ flex: 1 }}><h3>Grade distribution</h3><Bars data={o.gradeDistribution} /></div>
        <div className="card" style={{ flex: 1 }}><h3>Academic standing</h3><Bars data={o.standingSummary} /></div>
      </div>

      <div className="card">
        <h3>Pass rates by course</h3>
        <table className="grid">
          <thead><tr><th>Course</th><th>Graded</th><th>Passed</th><th>Pass rate</th></tr></thead>
          <tbody>
            {o.passRates.map((p, i) => <tr key={i}><td>{p.course}</td><td>{p.graded}</td><td>{p.passed}</td>
              <td><b className={p.passRate >= 50 ? 'ok' : 'err'}>{p.passRate}%</b></td></tr>)}
            {o.passRates.length === 0 && <tr><td colSpan={4}>No graded enrolments.</td></tr>}
          </tbody>
        </table>
      </div>

      <div className="row" style={{ alignItems: 'stretch' }}>
        <div className="card" style={{ flex: 1 }}>
          <h3>Admissions funnel</h3>
          <Bars data={[{ name: 'Leads', count: o.admissions.leads }, { name: 'Applications', count: o.admissions.applications }, { name: 'Accepted', count: o.admissions.accepted }, { name: 'Enrolled', count: o.admissions.enrolled }]} />
        </div>
        <div className="card" style={{ flex: 1 }}>
          <h3>Finance</h3>
          <p style={{ margin: '4px 0' }}>Charges posted: <b>{fmt(o.finance.charges)}</b></p>
          <p style={{ margin: '4px 0' }}>Payments received: <b>{fmt(o.finance.payments)}</b></p>
          <p style={{ margin: '4px 0' }}>Outstanding balance: <b className="err">{fmt(o.finance.outstanding)}</b></p>
          <p style={{ margin: '4px 0' }}>Students with holds: <b>{o.finance.studentsWithHolds}</b></p>
        </div>
      </div>

      <div className="card">
        <h3>Exports (accreditation / regulatory)</h3>
        <div className="row">
          <button className="secondary" onClick={() => dl('/api/reports/export/enrolment.csv')}>Enrolment CSV</button>
          <button className="secondary" onClick={() => dl('/api/reports/export/pass-rates.csv')}>Pass rates CSV</button>
          <button className="secondary" onClick={() => dl('/api/reports/export/graduates.csv')}>Graduates CSV</button>
        </div>
      </div>
    </div>
  )
}
