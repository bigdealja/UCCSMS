import { useEffect, useState } from 'react'
import { api } from '../api'

type Notice = { id: number; title: string; body: string; audience: string; pinned: boolean; publishedUtc: string }
const AUD = ['All', 'Students', 'Staff', 'Parents']

export default function NoticesPage() {
  const [notices, setNotices] = useState<Notice[]>([])
  const [title, setTitle] = useState(''); const [body, setBody] = useState('')
  const [audience, setAudience] = useState('All'); const [pinned, setPinned] = useState(false)
  const [err, setErr] = useState<string | null>(null)

  const load = () => api.get<Notice[]>('/api/notices').then(setNotices).catch(e => setErr(e.message))
  useEffect(() => { load() }, [])

  const post = async () => {
    setErr(null)
    try { await api.post('/api/notices', { title, body, audience, pinned, expiresUtc: null }); setTitle(''); setBody(''); setPinned(false); load() }
    catch (e) { setErr((e as Error).message) }
  }
  const pin = async (id: number, p: boolean) => { await api.post(`/api/notices/${id}/pin?pinned=${p}`, {}); load() }
  const del = async (id: number) => { await api.del(`/api/notices/${id}`); load() }

  return (
    <div>
      <h2>Notices &amp; Announcements</h2>
      {err && <p className="error">{err}</p>}
      <div className="card">
        <h3>Post a notice</h3>
        <div className="row">
          <label style={{ flex: 2 }}>Title <input value={title} onChange={e => setTitle(e.target.value)} /></label>
          <label>Audience <select value={audience} onChange={e => setAudience(e.target.value)}>{AUD.map(a => <option key={a}>{a}</option>)}</select></label>
          <label style={{ alignSelf: 'flex-end' }}><input type="checkbox" checked={pinned} onChange={e => setPinned(e.target.checked)} /> Pinned</label>
        </div>
        <label style={{ marginTop: 10 }}>Message <textarea rows={3} value={body} onChange={e => setBody(e.target.value)} /></label>
        <div style={{ marginTop: 10 }}><button onClick={post} disabled={!title || !body}>Publish</button></div>
      </div>

      {notices.map(n => (
        <div key={n.id} className="card">
          <div className="row between">
            <h3 style={{ margin: 0, border: 'none' }}>{n.pinned && '📌 '}{n.title} <span className="badge" style={{ marginLeft: 8 }}>{n.audience}</span></h3>
            <div>
              <button className="link" onClick={() => pin(n.id, !n.pinned)}>{n.pinned ? 'Unpin' : 'Pin'}</button>
              <button className="link danger" onClick={() => del(n.id)}>Delete</button>
            </div>
          </div>
          <p className="muted-text" style={{ marginBottom: 4 }}>{new Date(n.publishedUtc).toLocaleString()}</p>
          <p style={{ margin: 0 }}>{n.body}</p>
        </div>
      ))}
      {notices.length === 0 && <div className="card">No notices yet.</div>}
    </div>
  )
}
