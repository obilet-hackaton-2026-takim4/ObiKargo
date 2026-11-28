import { clearSession, getAccessToken, LOGIN_PATH } from '../auth/session'
import type { ProblemDetails } from './types'

const BASE_URL = (import.meta.env.VITE_API_BASE_URL ?? '').replace(/\/+$/, '')

/** Thrown for every failed API call. `status` 0 means the server was unreachable. */
export class ApiError extends Error {
  readonly status: number
  readonly problem: ProblemDetails | null

  constructor(status: number, problem: ProblemDetails | null) {
    super(problem?.detail ?? problem?.title ?? `HTTP ${status}`)
    this.name = 'ApiError'
    this.status = status
    this.problem = problem
  }
}

type QueryValue = string | number | boolean | null | undefined

export interface RequestOptions {
  /** Query string parameters; null, undefined and '' are skipped. */
  query?: Record<string, QueryValue>
  signal?: AbortSignal
  /**
   * false = public endpoint (login): no Bearer header is sent and a 401 does
   * not end the session. Defaults to true.
   */
  auth?: boolean
}

interface InternalRequest extends RequestOptions {
  method: 'GET' | 'POST' | 'PUT' | 'DELETE'
  body?: unknown
}

function buildUrl(path: string, query: RequestOptions['query']): string {
  const params = new URLSearchParams()
  for (const [key, value] of Object.entries(query ?? {})) {
    if (value === null || value === undefined || value === '') continue
    params.set(key, String(value))
  }
  const queryString = params.toString()
  return `${BASE_URL}${path}${queryString ? `?${queryString}` : ''}`
}

async function readProblem(response: Response): Promise<ProblemDetails | null> {
  const contentType = response.headers.get('content-type') ?? ''
  if (!contentType.includes('json')) return null
  try {
    return (await response.json()) as ProblemDetails
  } catch {
    return null
  }
}

/** The token is missing, expired or revoked: forget it and go to the login page. */
function handleUnauthorized(): void {
  clearSession()
  if (window.location.pathname !== LOGIN_PATH) {
    // Full page load on purpose: it also drops every cached API response.
    window.location.assign(LOGIN_PATH)
  }
}

async function request<T>(path: string, options: InternalRequest): Promise<T> {
  const { method, body, query, signal, auth = true } = options

  const headers = new Headers({ Accept: 'application/json' })
  if (body !== undefined) headers.set('Content-Type', 'application/json')
  const token = auth ? getAccessToken() : null
  if (token) headers.set('Authorization', `Bearer ${token}`)

  let response: Response
  try {
    response = await fetch(buildUrl(path, query), {
      method,
      headers,
      body: body === undefined ? undefined : JSON.stringify(body),
      signal,
    })
  } catch (error) {
    // Let TanStack Query cancellations pass through untouched.
    if (error instanceof DOMException && error.name === 'AbortError') throw error
    throw new ApiError(0, null)
  }

  if (!response.ok) {
    const problem = await readProblem(response)
    if (response.status === 401 && auth) handleUnauthorized()
    throw new ApiError(response.status, problem)
  }

  if (response.status === 204) return undefined as T
  const text = await response.text()
  return (text ? JSON.parse(text) : undefined) as T
}

/**
 * Typed fetch wrapper for the ObiKargo API.
 *
 *   api.get<Paged<TripListItem>>('/api/admin/trips', { query: { date, page } })
 *   api.post<MeasureResponse>(`/api/admin/shipments/${orderId}/measure`, body)
 */
export const api = {
  get: <T>(path: string, options?: RequestOptions) => request<T>(path, { ...options, method: 'GET' }),
  post: <T>(path: string, body?: unknown, options?: RequestOptions) =>
    request<T>(path, { ...options, method: 'POST', body }),
  put: <T>(path: string, body?: unknown, options?: RequestOptions) =>
    request<T>(path, { ...options, method: 'PUT', body }),
  delete: <T>(path: string, options?: RequestOptions) => request<T>(path, { ...options, method: 'DELETE' }),
}

/** Turkish, user-facing message for any error thrown by a query or mutation. */
export function getErrorMessage(error: unknown): string {
  if (!(error instanceof ApiError)) return 'Beklenmeyen bir hata oluştu.'
  if (error.status === 0) return 'Sunucuya ulaşılamadı. Bağlantınızı kontrol edip tekrar deneyin.'
  if (error.status === 401) return 'Oturumunuz sona erdi. Lütfen tekrar giriş yapın.'
  if (error.status === 403) return 'Bu işlem için yetkiniz yok.'
  return error.problem?.detail ?? error.problem?.title ?? `Beklenmeyen bir hata oluştu (HTTP ${error.status}).`
}
