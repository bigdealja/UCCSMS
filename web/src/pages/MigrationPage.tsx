import { useEffect, useMemo, useState } from 'react'
import { api } from '../api'

type SpecRow = { file: string; required: boolean; columns: string[] }
type Result = { entity: string; source: number; inserted: number; updated: number; skipped: number; loaded: number; errors: string[] }
type Report = { dryRun: boolean; reconciled: boolean; acceptedFiles: string[]; ignoredFiles: string[]; results: Result[]; text: string }

export default function MigrationPage() {
  const [spec, setSpec] = useState<SpecRow[]>([])
  const [files, setFiles] = useState<File[]>([])
  const [report, setReport] = useState<Report | null>(null)
  const [busy, setBusy] = useState<'preview' | 'apply' | null>(null)
  const [err, setErr] = useState<string | null>(null)
  const [openErrors, setOpenErrors] = useState<string | null>(null)

  useEffect(() => { api.get<SpecRow[]>('/api/migration/spec').then(setSpec).catch(() => {}) }, [])

  const known = useMemo(() => new Set(spec.map(s => s.file)), [spec])
  const picked = useMemo(() => files.map(f => ({ name: f.name.toLowerCase(), raw: f.name, matched: known.has(f.name.toLowerCase()) })), [files, known])
  const matchedCount = picked.filter(p => p.matched).length

  const run = (apply: boolean) => {
    setErr(null); setBusy(apply ? 'apply' : 'preview')
    const fd = new FormData()
    files.forEach(f => fd.append('files', f))
    fd.append('apply', String(apply))
    api.form<Report>('/api/migration/run', fd)
      .then(r => { setReport(r); if (!apply) setOpenErrors(null) })
      .catch(e => setErr((e as Error).message.replace(/^\d+ [^:]*:\s*/, '')))
      .finally(() => setBusy(null))
  }

  const applyNow = () => {
    if (!window.confirm('Apply the migration? This writes the imported records into the live database. The run is idempotent, so re-running updates rather than duplicates.')) return
    run(true)
  }

  return (
    <div>
      <h2>Data Migration <span className="muted-text" style={{ fontWeight: 400, fontSize: 15 }}>— from legacy Aeorion</span></h2>
      <p className="muted-text" style={{ maxWidth: 760 }}>
        Upload the CSV export from Aeorion, run a <b>dry run</b> to see exactly what would be created or updated,
        then <b>apply</b> it. Records are matched by natural key (codes, student numbers, application numbers),
        so the migration is safe to re-run — existing rows are updated, never duplicated.
      </p>
      {err && <p className="error">{err}</p>}

      <div className="row" style={{ alignItems: 'stretch' }}>
        <div className="card" style={{ flex: 2 }}>
          <h3>1 · Upload the export</h3>
          <input type="file" multiple accept=".csv,text/csv"
            onChange={e => { setFiles(Array.from(e.target.files ?? [])); setReport(null) }} />
          {picked.length > 0 && (
            <div style={{ marginTop: 12 }}>
              {picked.map((p, i) => (
                <span key={i} className={`badge ${p.matched ? '' : 'warn'}`} style={{ margin: '0 6px 6px 0', display: 'inline-block' }}>
                  {p.matched ? '✓ ' : '? '}{p.raw}
                </span>
              ))}
              <p className="muted-text" style={{ margin: '6px 0 0' }}>
                {matchedCount} of {picked.length} recognised{picked.length - matchedCount > 0 ? ' · unrecognised files are ignored' : ''}.
              </p>
            </div>
          )}
          <div className="row" style={{ marginTop: 14 }}>
            <button onClick={() => run(false)} disabled={!matchedCount || busy !== null}>
              {busy === 'preview' ? 'Running…' : 'Preview (dry run)'}
            </button>
            <button className="secondary" onClick={applyNow}
              disabled={!report || busy !== null}
              title={!report ? 'Run a dry run first' : undefined}>
              {busy === 'apply' ? 'Applying…' : 'Apply migration'}
            </button>
          </div>
        </div>

        <div className="card" style={{ flex: 1 }}>
          <h3>Expected files</h3>
          <p className="muted-text" style={{ marginTop: 0 }}>Load order. All optional — send only what you have.</p>
          {spec.map(s => (
            <div key={s.file} style={{ fontSize: 13, padding: '2px 0' }}>
              <code>{s.file}</code>
              <span className="muted-text"> · {s.columns.join(', ')}</span>
            </div>
          ))}
        </div>
      </div>

      {report && (
        <div className="card">
          <h3 style={{ display: 'inline-block', marginRight: 10 }}>
            {report.dryRun ? 'Dry-run reconciliation' : 'Migration applied'}
          </h3>
          <span className={`badge ${report.reconciled ? '' : 'err'}`}>
            {report.reconciled ? 'Reconciled' : 'Review errors / skips'}
          </span>
          {report.dryRun && <span className="badge warn" style={{ marginLeft: 6 }}>No changes written</span>}

          <table className="grid" style={{ marginTop: 12 }}>
            <thead><tr><th>Entity</th><th>Source</th><th>Inserted</th><th>Updated</th><th>Skipped</th><th>Errors</th></tr></thead>
            <tbody>
              {report.results.map(r => (
                <tr key={r.entity} className={r.errors.length ? 'warning' : ''}>
                  <td>{r.entity}</td><td>{r.source}</td><td>{r.inserted}</td><td>{r.updated}</td>
                  <td>{r.skipped || ''}</td>
                  <td>{r.errors.length
                    ? <button className="link" onClick={() => setOpenErrors(openErrors === r.entity ? null : r.entity)}>{r.errors.length} ⚠</button>
                    : ''}</td>
                </tr>
              ))}
              {report.results.length === 0 && <tr><td colSpan={6}>Nothing to migrate from the uploaded files.</td></tr>}
            </tbody>
          </table>

          {openErrors && (
            <div style={{ marginTop: 10 }}>
              <b>{openErrors} — skipped rows</b>
              <ul style={{ margin: '6px 0 0' }}>
                {report.results.find(r => r.entity === openErrors)!.errors.map((e, i) => <li key={i} className="error" style={{ listStyle: 'disc' }}>{e}</li>)}
              </ul>
            </div>
          )}

          {report.ignoredFiles.length > 0 &&
            <p className="muted-text" style={{ marginTop: 10 }}>Ignored (unrecognised): {report.ignoredFiles.join(', ')}</p>}

          {report.dryRun && report.reconciled &&
            <p className="ok" style={{ marginTop: 10 }}>Looks clean — use <b>Apply migration</b> to write these records.</p>}
        </div>
      )}
    </div>
  )
}
