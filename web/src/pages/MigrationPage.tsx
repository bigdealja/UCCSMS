import { Fragment, useEffect, useMemo, useState } from 'react'
import { api } from '../api'

type Field = { name: string; hint: string; example: string }
type SpecRow = { file: string; required: boolean; columns: string[]; fields: Field[] }
type Result = { entity: string; source: number; inserted: number; updated: number; skipped: number; loaded: number; errors: string[] }
type Report = { dryRun: boolean; reconciled: boolean; acceptedFiles: string[]; ignoredFiles: string[]; results: Result[]; text: string }

const csvCell = (v: string) => /[",\n]/.test(v) ? '"' + v.replace(/"/g, '""') + '"' : v
function triggerDownload(blob: Blob, filename: string) {
  const url = URL.createObjectURL(blob)
  const a = document.createElement('a')
  a.href = url; a.download = filename; document.body.appendChild(a); a.click(); a.remove()
  setTimeout(() => URL.revokeObjectURL(url), 1500)
}
// Build a template on the client (so it works offline and in the demo): the header row plus one
// example row commented out with a leading '#'. The importer skips '#' lines, so it's safe to upload
// as-is; remove the '#' to use the example, or add your own rows beneath.
function downloadTemplate(row: SpecRow) {
  const header = row.fields.map(f => csvCell(f.name)).join(',')
  const example = '#' + row.fields.map(f => csvCell(f.example)).join(',')
  triggerDownload(new Blob([header + '\r\n' + example + '\r\n'], { type: 'text/csv;charset=utf-8' }), row.file)
}

export default function MigrationPage() {
  const [spec, setSpec] = useState<SpecRow[]>([])
  const [files, setFiles] = useState<File[]>([])
  const [report, setReport] = useState<Report | null>(null)
  const [busy, setBusy] = useState<'preview' | 'apply' | null>(null)
  const [err, setErr] = useState<string | null>(null)
  const [openErrors, setOpenErrors] = useState<string | null>(null)
  const [guide, setGuide] = useState<string | null>(null)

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
      <h2>Data Import <span className="muted-text" style={{ fontWeight: 400, fontSize: 15 }}>— bulk upload &amp; Aeorion migration</span></h2>
      <p className="muted-text" style={{ maxWidth: 760 }}>
        Download the blank CSV templates, fill them in a spreadsheet, then upload them here.
        Run a <b>dry run</b> to see exactly what would be created or updated, then <b>apply</b>.
        Records are matched by natural key (codes, student numbers, application numbers), so the
        import is safe to re-run — existing rows are updated, never duplicated.
      </p>
      {err && <p className="error">{err}</p>}

      <div className="card">
        <h3>1 · Download the CSV templates</h3>
        <p className="muted-text" style={{ marginTop: 0 }}>
          Each template has the exact header row plus one <b>example row</b> starting with <code>#</code>.
          Lines starting with <code>#</code> are ignored, so a template is safe to upload as-is — remove the
          <code>#</code> to use the example, or add your own rows beneath. Save as CSV and upload in step&nbsp;2.
          Templates are optional per entity; load order matters (later files reference codes from earlier ones).
        </p>
        <div style={{ marginBottom: 12 }}>
          <a href="/api/migration/templates.zip">
            <button type="button">⬇ Download all templates (.zip)</button>
          </a>
        </div>
        <table className="grid">
          <thead><tr><th>#</th><th>File</th><th>Fields</th><th>Template</th></tr></thead>
          <tbody>
            {spec.map((s, i) => (
              <Fragment key={s.file}>
                <tr>
                  <td className="muted-text">{i + 1}</td>
                  <td><code>{s.file}</code>{s.required && <span className="badge err" style={{ marginLeft: 6 }}>required</span>}</td>
                  <td style={{ fontSize: 12.5 }}>
                    {s.columns.join(', ')}
                    <button className="link" style={{ marginLeft: 6 }}
                      onClick={() => setGuide(guide === s.file ? null : s.file)}>
                      {guide === s.file ? 'hide guide' : 'field guide'}
                    </button>
                  </td>
                  <td><button className="link" onClick={() => downloadTemplate(s)}>⬇ {s.file}</button></td>
                </tr>
                {guide === s.file && (
                  <tr>
                    <td></td>
                    <td colSpan={3} style={{ background: 'var(--line-soft)' }}>
                      <table style={{ width: '100%', fontSize: 12.5, borderCollapse: 'collapse' }}>
                        <thead><tr style={{ textAlign: 'left', color: 'var(--ink-2)' }}><th style={{ padding: '4px 8px' }}>Column</th><th style={{ padding: '4px 8px' }}>What to enter</th><th style={{ padding: '4px 8px' }}>Example</th></tr></thead>
                        <tbody>
                          {s.fields.map(f => (
                            <tr key={f.name}>
                              <td style={{ padding: '4px 8px' }}><code>{f.name}</code></td>
                              <td style={{ padding: '4px 8px' }}>{f.hint}</td>
                              <td style={{ padding: '4px 8px', color: 'var(--ink-2)' }}>{f.example}</td>
                            </tr>
                          ))}
                        </tbody>
                      </table>
                    </td>
                  </tr>
                )}
              </Fragment>
            ))}
          </tbody>
        </table>
      </div>

      <div className="row" style={{ alignItems: 'stretch' }}>
        <div className="card" style={{ flex: 2 }}>
          <h3>2 · Upload the filled files</h3>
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
