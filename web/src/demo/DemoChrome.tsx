import React from 'react'

/** Keeps a single broken page from blanking the whole demo. */
export class ErrorBoundary extends React.Component<{ children: React.ReactNode }, { error: Error | null }> {
  constructor(props: { children: React.ReactNode }) { super(props); this.state = { error: null } }
  static getDerivedStateFromError(error: Error) { return { error } }
  componentDidCatch() { /* swallow — demo */ }
  render() {
    if (this.state.error) {
      return (
        <div style={{ padding: 28 }}>
          <h2>This screen isn’t available in the demo</h2>
          <p style={{ color: 'var(--ink-2)' }}>
            Some detail screens need the live backend and sample data that isn’t bundled here.
            Use the sidebar to explore the main pages.
          </p>
          <button onClick={() => { this.setState({ error: null }); history.back() }}>Go back</button>
        </div>
      )
    }
    return this.props.children
  }
}

/** Small fixed ribbon marking this as a sample-data demo. */
export function DemoBadge() {
  return (
    <div style={{
      position: 'fixed', left: 12, bottom: 12, zIndex: 9999,
      background: 'var(--gold)', color: '#1F2A44', fontWeight: 700, fontSize: 12,
      padding: '6px 12px', borderRadius: 999, boxShadow: '0 4px 14px rgba(0,33,71,.25)',
      letterSpacing: '.02em', pointerEvents: 'none'
    }}>
      DEMO · sample data · changes aren’t saved
    </div>
  )
}
