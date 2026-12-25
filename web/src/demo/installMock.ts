// Demo mode: when the app is built with VITE_DEMO=1 it runs with no backend.
// window.fetch is patched to serve captured sample responses for the main pages
// and safe empty defaults for everything else, so the UI is fully clickable as a
// static web page. Mutations return a generic success but are NOT persisted.
import data from './demoData.json'

type Entry = { code: number; body: unknown }
const map = data as Record<string, Entry>

function jsonResponse(body: unknown, status = 200): Response {
  const text = body === null || body === undefined ? '' : JSON.stringify(body)
  return new Response(text, { status, headers: { 'Content-Type': 'application/json' } })
}

export function installDemoMock() {
  const realFetch = window.fetch.bind(window)
  window.fetch = async (input: RequestInfo | URL, init?: RequestInit): Promise<Response> => {
    const url =
      typeof input === 'string' ? input :
      input instanceof URL ? input.toString() :
      (input as Request).url
    const method = (
      init?.method || (input instanceof Request ? input.method : 'GET') || 'GET'
    ).toUpperCase()

    let pathname = url
    try { pathname = new URL(url, window.location.origin).pathname } catch { /* keep raw */ }

    // Health probe
    if (pathname === '/health' || pathname.startsWith('/health/')) {
      return jsonResponse({ status: 'ok', utc: new Date().toISOString() })
    }

    if (pathname.startsWith('/api/')) {
      const hit = map[method + ' ' + pathname]
      if (hit) return jsonResponse(hit.body, hit.code)
      // Unknown GET -> empty collection (most list endpoints); mutations -> success.
      if (method === 'GET') return jsonResponse([], 200)
      return jsonResponse({ ok: true, demo: true }, 200)
    }

    // Anything non-API (static assets) goes to the real fetch.
    return realFetch(input as RequestInfo | URL, init)
  }
}
