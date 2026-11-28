/**
 * Access token storage. This is the only module that touches localStorage for
 * auth; the API client reads the token from here and AuthProvider subscribes
 * to changes, so the two never import each other.
 */

export const LOGIN_PATH = '/giris'

const STORAGE_KEY = 'obikargo.admin.session'

interface StoredSession {
  accessToken: string
  /** ISO 8601 timestamp from the login response. */
  expiresAt: string
}

function readStoredSession(): StoredSession | null {
  try {
    const raw = window.localStorage.getItem(STORAGE_KEY)
    if (!raw) return null
    const parsed = JSON.parse(raw) as Partial<StoredSession>
    if (typeof parsed.accessToken !== 'string' || typeof parsed.expiresAt !== 'string') return null
    if (new Date(parsed.expiresAt).getTime() <= Date.now()) {
      window.localStorage.removeItem(STORAGE_KEY)
      return null
    }
    return { accessToken: parsed.accessToken, expiresAt: parsed.expiresAt }
  } catch {
    return null
  }
}

let current: StoredSession | null = readStoredSession()
const listeners = new Set<() => void>()

function notify(): void {
  for (const listener of listeners) listener()
}

export function getAccessToken(): string | null {
  return current?.accessToken ?? null
}

export function saveSession(session: StoredSession): void {
  current = session
  window.localStorage.setItem(STORAGE_KEY, JSON.stringify(session))
  notify()
}

export function clearSession(): void {
  if (current === null) return
  current = null
  window.localStorage.removeItem(STORAGE_KEY)
  notify()
}

/** For useSyncExternalStore. */
export function subscribeSession(listener: () => void): () => void {
  listeners.add(listener)
  return () => listeners.delete(listener)
}

// Another tab logged in or out: reload so this tab never keeps showing data
// that belongs to a different (or signed-out) user.
window.addEventListener('storage', (event) => {
  if (event.key === STORAGE_KEY || event.key === null) window.location.reload()
})
