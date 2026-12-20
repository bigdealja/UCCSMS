import { useEffect, useState } from 'react'
import { api, Lookup } from '../api'

type Section = { id: number; sectionCode: string; course: string }
type Question = { id: number; text: string; type: string }
type QResult = { questionId: number; text: string; type: string; averageRating?: number; ratingCount: number; distribution: number[]; comments: string[] }
type Results = { courseSectionId: number; course: string; instructor?: string; responses: number; overallAverage?: number; questions: QResult[] }

export default function EvaluationsPage() {
  const [terms, setTerms] = useState<Lookup[]>([]); const [termId, setTermId] = useState('')
  const [sections, setSections] = useState<Section[]>([]); const [sectionId, setSectionId] = useState('')
  const [results, setResults] = useState<Results | null>(null)
  const [questions, setQuestions] = useState<Question[]>([])
  const [answers, setAnswers] = useState<Record<number, { rating?: string; text?: string }>>({})
  const [studentId, setStudentId] = useState('')
  const [newQ, setNewQ] = useState({ text: '', type: 'Rating' })
  const [err, setErr] = useState<string | null>(null); const [msg, setMsg] = useState<string | null>(null)

  useEffect(() => {
    api.get<Lookup[]>('/api/lookups/terms').then(t => { setTerms(t); if (t[0]) setTermId(String(t[0].id)) }).catch(() => {})
    api.get<Question[]>('/api/evaluations/questions').then(setQuestions).catch(() => {})
  }, [])
  useEffect(() => { if (termId) api.get<Section[]>(`/api/registration/sections?termId=${termId}`).then(s => { setSections(s); if (s[0]) setSectionId(String(s[0].id)) }).catch(() => {}) }, [termId])
  const loadResults = () => { if (sectionId) api.get<Results>(`/api/evaluations/sections/${sectionId}/results`).then(setResults).catch(e => setErr(e.message)) }
  useEffect(loadResults, [sectionId])

  const submit = () => {
    setErr(null); setMsg(null)
    const payload = { studentId: +studentId, answers: questions.map(q => ({ questionId: q.id, rating: q.type === 'Rating' && answers[q.id]?.rating ? +answers[q.id].rating! : null, text: q.type === 'Text' ? answers[q.id]?.text ?? null : null })) }
    api.post(`/api/evaluations/sections/${sectionId}/submit`, payload)
      .then(() => { setMsg('Evaluation submitted (anonymously).'); setAnswers({}); setStudentId(''); loadResults() })
      .catch(e => setErr((e as Error).message.replace(/^\d+ [^:]*:\s*/, '')))
  }
  const addQ = () => { setErr(null); api.post('/api/evaluations/questions', { text: newQ.text, type: newQ.type }).then(() => { setNewQ({ text: '', type: 'Rating' }); api.get<Question[]>('/api/evaluations/questions').then(setQuestions) }).catch(e => setErr((e as Error).message)) }
  const setA = (qid: number, patch: { rating?: string; text?: string }) => setAnswers(a => ({ ...a, [qid]: { ...a[qid], ...patch } }))

  return (
    <div>
      <h2>Course &amp; Instructor Evaluations</h2>
      {err && <p className="error">{err}</p>}{msg && <p className="ok">{msg}</p>}
      <div className="card">
        <div className="row">
          <label>Term <select value={termId} onChange={e => setTermId(e.target.value)}>{terms.map(t => <option key={t.id} value={t.id}>{t.name}</option>)}</select></label>
          <label>Section <select value={sectionId} onChange={e => setSectionId(e.target.value)}>{sections.map(s => <option key={s.id} value={s.id}>{s.course} ({s.sectionCode})</option>)}</select></label>
        </div>
      </div>

      {results && <div className="card">
        <div className="row between">
          <h3 style={{ margin: 0, border: 'none' }}>Results — {results.course}{results.instructor ? ` · ${results.instructor}` : ''}</h3>
          <span className="badge">{results.responses} response{results.responses === 1 ? '' : 's'}{results.overallAverage != null ? ` · avg ${results.overallAverage}/5` : ''}</span>
        </div>
        <table className="grid" style={{ marginTop: 10 }}>
          <thead><tr><th>Question</th><th style={{ width: 90 }}>Average</th><th>Distribution (1–5)</th></tr></thead>
          <tbody>
            {results.questions.filter(q => q.type === 'Rating').map(q => (
              <tr key={q.questionId}><td>{q.text}</td><td><b>{q.averageRating != null ? `${q.averageRating}/5` : '—'}</b></td>
                <td><div style={{ display: 'flex', gap: 4, alignItems: 'flex-end', height: 34 }}>
                  {q.distribution.map((n, i) => { const max = Math.max(1, ...q.distribution); return (
                    <div key={i} title={`${i + 1}★: ${n}`} style={{ flex: 1, textAlign: 'center' }}>
                      <div style={{ height: `${(n / max) * 26}px`, background: 'var(--teal)', borderRadius: 3, minHeight: 2 }} />
                      <div className="muted-text" style={{ fontSize: 10 }}>{i + 1}</div></div>) })}
                </div></td></tr>
            ))}
          </tbody>
        </table>
        {results.questions.filter(q => q.type === 'Text' && q.comments.length > 0).map(q => (
          <div key={q.questionId} style={{ marginTop: 10 }}><b>{q.text}</b>
            <ul style={{ margin: '6px 0 0' }}>{q.comments.map((c, i) => <li key={i}>{c}</li>)}</ul></div>
        ))}
        {results.responses === 0 && <p className="muted-text">No responses yet for this section.</p>}
      </div>}

      <div className="row" style={{ alignItems: 'stretch' }}>
        <div className="card" style={{ flex: 1 }}>
          <h3>Submit an evaluation</h3>
          <p className="muted-text" style={{ marginTop: -4 }}>Anonymous. In production this lives in the student portal.</p>
          <label>Student ID <input value={studentId} onChange={e => setStudentId(e.target.value)} style={{ width: 100 }} /></label>
          {questions.map(q => (
            <div key={q.id} style={{ marginTop: 10 }}>
              <div style={{ fontSize: 13, fontWeight: 500, marginBottom: 4 }}>{q.text}</div>
              {q.type === 'Rating'
                ? <select value={answers[q.id]?.rating ?? ''} onChange={e => setA(q.id, { rating: e.target.value })}><option value="">— rate 1–5 —</option>{[1, 2, 3, 4, 5].map(n => <option key={n} value={n}>{n}</option>)}</select>
                : <input value={answers[q.id]?.text ?? ''} onChange={e => setA(q.id, { text: e.target.value })} style={{ width: '100%' }} placeholder="Comment" />}
            </div>
          ))}
          <div style={{ marginTop: 12 }}><button onClick={submit} disabled={!studentId || !sectionId}>Submit evaluation</button></div>
        </div>
        <div className="card" style={{ flex: 1 }}>
          <h3>Question set</h3>
          <ul>{questions.map(q => <li key={q.id}>{q.text} <span className="badge">{q.type}</span></li>)}</ul>
          <div className="row" style={{ marginTop: 10 }}>
            <label style={{ flex: 1 }}>New question <input value={newQ.text} onChange={e => setNewQ(s => ({ ...s, text: e.target.value }))} /></label>
            <label>Type <select value={newQ.type} onChange={e => setNewQ(s => ({ ...s, type: e.target.value }))}><option>Rating</option><option>Text</option></select></label>
            <button className="secondary" onClick={addQ} disabled={!newQ.text} style={{ alignSelf: 'flex-end' }}>Add</button>
          </div>
        </div>
      </div>
    </div>
  )
}
