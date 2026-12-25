import { useEffect, useRef, useState } from 'react'
import { api } from '../api'

type Intent = {
  reference: string; amount: number; currency: string; status: string
  purpose: string; description?: string; completedUtc?: string | null
}
const fmt = (n: number) => n.toLocaleString(undefined, { minimumFractionDigits: 2, maximumFractionDigits: 2 })

/**
 * Public, login-free payment page served outside the app shell. Two roles by path:
 *  - /pay?ref=…         the in-app SANDBOX gateway (dev/demo): approve or decline a payment.
 *  - /pay/return?ref=…  the return page a real hosted gateway sends the payer back to (status only).
 */
export default function PayPage() {
  const ref = new URLSearchParams(window.location.search).get('ref') || ''
  const isReturn = window.location.pathname.endsWith('/return')
  const [intent, setIntent] = useState<Intent | null>(null)
  const [err, setErr] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)
  const poll = useRef<number | undefined>(undefined)

  const fetchIntent = async () => {
    try { setIntent(await api.get<Intent>(`/api/payments/${encodeURIComponent(ref)}`)) }
    catch { setErr('We couldn’t find that payment.') }
  }

  useEffect(() => {
    if (!ref) { setErr('Missing payment reference.'); return }
    fetchIntent()
    // On the return page a webhook may land a moment later — poll briefly until settled.
    if (isReturn) {
      poll.current = window.setInterval(async () => {
        const i = await api.get<Intent>(`/api/payments/${encodeURIComponent(ref)}`).catch(() => null)
        if (i) { setIntent(i); if (i.status !== 'Pending') window.clearInterval(poll.current) }
      }, 1500)
      return () => window.clearInterval(poll.current)
    }
  }, [ref])

  const complete = (success: boolean) => {
    setBusy(true); setErr(null)
    api.post<Intent>('/api/payments/sandbox/complete', { reference: ref, success })
      .then(setIntent).catch(e => setErr((e as Error).message)).finally(() => setBusy(false))
  }

  const settled = intent && intent.status !== 'Pending' && intent.status !== 'Created'
  const succeeded = intent?.status === 'Succeeded'

  return (
    <div className="portal">
      <header className="portal-head">
        <div className="portal-brand">
          <span className="logo">
            <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="#fff" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round"><path d="M22 10L12 5 2 10l10 5 10-5z"/><path d="M6 12v5c0 1 2.7 2.5 6 2.5s6-1.5 6-2.5v-5"/></svg>
          </span>
          <div><strong>University of the Commonwealth Caribbean</strong><span>Secure payment</span></div>
        </div>
      </header>

      <div className="portal-body">
        {err && <div className="card portal-card"><p className="error" style={{ margin: 0 }}>{err}</p></div>}

        {intent && (
          <div className="card portal-card">
            {settled ? (
              <>
                <div className="ok-badge" style={{ background: succeeded ? 'var(--teal)' : 'var(--err, #E74C3C)' }}>{succeeded ? '✓' : '×'}</div>
                <h2>{succeeded ? 'Payment received' : 'Payment not completed'}</h2>
                <p className="muted-text">Reference {intent.reference}</p>
                <div className="ref-box">{intent.currency} {fmt(intent.amount)}</div>
                <p>{succeeded
                  ? 'Thank you — your payment has been applied to your account.'
                  : 'No charge was made. You can return to your account and try again.'}</p>
                <a href="/billing"><button>Back to my account</button></a>
              </>
            ) : isReturn ? (
              <>
                <h2>Confirming your payment…</h2>
                <p className="muted-text">Reference {intent.reference}</p>
                <p>We’re waiting for the gateway to confirm. This page will update automatically.</p>
              </>
            ) : (
              <>
                <span className="badge warn" style={{ float: 'right' }}>Sandbox gateway</span>
                <h2>Confirm your payment</h2>
                <p className="muted-text">{intent.description ?? 'Payment'} · reference {intent.reference}</p>
                <div className="ref-box">{intent.currency} {fmt(intent.amount)}</div>
                <p className="muted-text">This is a test gateway — no real money moves. Choose an outcome:</p>
                <div className="offer-btns">
                  <button onClick={() => complete(true)} disabled={busy}>{busy ? 'Processing…' : `Pay ${intent.currency} ${fmt(intent.amount)}`}</button>
                  <button className="link danger" onClick={() => complete(false)} disabled={busy}>Simulate failure</button>
                </div>
              </>
            )}
          </div>
        )}
      </div>
    </div>
  )
}
