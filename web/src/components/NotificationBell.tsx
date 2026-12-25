import { useEffect, useRef, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { api } from '../api'

type Item = {
  id: number; title: string; body?: string; category: string
  severity: 'Info' | 'Warning' | 'Error' | 'Success'
  refType?: string; refId?: number; isRead: boolean; createdUtc: string
}

const DOT: Record<string, string> = { Info: 'var(--teal)', Success: 'var(--teal)', Warning: '#E0A800', Error: '#E74C3C' }

// Where a notification's referenced record lives, when we can link to it.
const ROUTE: Record<string, (id: number) => string> = {
  Student: () => '/billing',
  Case: () => '/cases',
  Exam: () => '/exam-scheduling',
  Application: () => '/admissions',
}

function ago(iso: string): string {
  const s = Math.max(1, Math.floor((Date.now() - new Date(iso).getTime()) / 1000))
  if (s < 60) return 'just now'
  const m = Math.floor(s / 60); if (m < 60) return `${m}m ago`
  const h = Math.floor(m / 60); if (h < 24) return `${h}h ago`
  const d = Math.floor(h / 24); return d < 7 ? `${d}d ago` : new Date(iso).toLocaleDateString()
}

/** In-app notification center: a bell in the topbar for every signed-in user. Polls the unread count,
 * opens an inbox dropdown, and marks items read individually or all at once. */
export default function NotificationBell() {
  const [count, setCount] = useState(0)
  const [open, setOpen] = useState(false)
  const [items, setItems] = useState<Item[]>([])
  const [loading, setLoading] = useState(false)
  const wrap = useRef<HTMLDivElement>(null)
  const nav = useNavigate()

  const refreshCount = () => api.get<{ count: number }>('/api/notifications/unread-count').then(r => setCount(r.count)).catch(() => {})

  useEffect(() => {
    refreshCount()
    const t = setInterval(refreshCount, 60_000)
    return () => clearInterval(t)
  }, [])

  // Close on outside click / Escape.
  useEffect(() => {
    if (!open) return
    const onDoc = (e: MouseEvent) => { if (wrap.current && !wrap.current.contains(e.target as Node)) setOpen(false) }
    const onKey = (e: KeyboardEvent) => { if (e.key === 'Escape') setOpen(false) }
    document.addEventListener('mousedown', onDoc); document.addEventListener('keydown', onKey)
    return () => { document.removeEventListener('mousedown', onDoc); document.removeEventListener('keydown', onKey) }
  }, [open])

  const toggle = () => {
    const next = !open; setOpen(next)
    if (next) {
      setLoading(true)
      api.get<Item[]>('/api/notifications/inbox').then(setItems).catch(() => {}).finally(() => setLoading(false))
      refreshCount()
    }
  }

  const openItem = async (n: Item) => {
    if (!n.isRead) {
      await api.post(`/api/notifications/${n.id}/read`, {}).catch(() => {})
      setItems(xs => xs.map(x => x.id === n.id ? { ...x, isRead: true } : x))
      setCount(c => Math.max(0, c - 1))
    }
    const to = n.refType && ROUTE[n.refType]?.(n.refId ?? 0)
    if (to) { setOpen(false); nav(to) }
  }

  const markAll = async () => {
    await api.post('/api/notifications/read-all', {}).catch(() => {})
    setItems(xs => xs.map(x => ({ ...x, isRead: true }))); setCount(0)
  }

  return (
    <div className="bell-wrap" ref={wrap}>
      <button className="bell" onClick={toggle} title="Notifications" aria-label="Notifications">
        <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
          <path d="M18 8A6 6 0 0 0 6 8c0 7-3 9-3 9h18s-3-2-3-9" /><path d="M13.73 21a2 2 0 0 1-3.46 0" />
        </svg>
        {count > 0 && <span className="bell-badge">{count > 99 ? '99+' : count}</span>}
      </button>

      {open && (
        <div className="bell-panel">
          <div className="bell-head">
            <strong>Notifications</strong>
            {items.some(i => !i.isRead) && <button className="link" onClick={markAll}>Mark all read</button>}
          </div>
          <div className="bell-list">
            {loading && <div className="bell-empty">Loading…</div>}
            {!loading && items.length === 0 && <div className="bell-empty">You’re all caught up.</div>}
            {!loading && items.map(n => (
              <button key={n.id} className={'bell-item' + (n.isRead ? '' : ' unread')} onClick={() => openItem(n)}>
                <span className="bell-dot" style={{ background: DOT[n.severity] ?? 'var(--muted)' }} />
                <span className="bell-body">
                  <span className="bell-title">{n.title}</span>
                  {n.body && <span className="bell-sub">{n.body}</span>}
                  <span className="bell-time">{ago(n.createdUtc)}</span>
                </span>
              </button>
            ))}
          </div>
        </div>
      )}
    </div>
  )
}
