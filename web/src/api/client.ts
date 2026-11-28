/**
 * Minimal typed fetch wrapper for the ObiKargo API.
 *
 * - Base URL comes from VITE_API_BASE_URL; empty means same origin
 *   (in development the Vite dev server proxies /api to the backend).
 * - Every failure (HTTP error, network error, malformed body) is thrown as ApiError,
 *   so callers only have one error type to handle.
 */

const BASE_URL = (import.meta.env.VITE_API_BASE_URL ?? '').replace(/\/+$/, '')

/** RFC 9457 problem details, as returned by the API for error responses. */
export interface ProblemDetails {
  type?: string
  title?: string
  status?: number
  detail?: string
  instance?: string
  /** Field-level validation errors (ASP.NET-style ValidationProblemDetails). */
  errors?: Record<string, string[]>
  [extension: string]: unknown
}

export class ApiError extends Error {
  /** HTTP status code; 0 when no response was received (network error, CORS, offline). */
  readonly status: number
  /** Parsed problem details body, when the server sent one. */
  readonly problem: ProblemDetails | null

  constructor(status: number, problem: ProblemDetails | null, fallbackMessage: string) {
    super(problem?.detail ?? problem?.title ?? fallbackMessage)
    this.name = 'ApiError'
    this.status = status
    this.problem = problem
  }

  get isNetworkError(): boolean {
    return this.status === 0
  }

  get isClientError(): boolean {
    return this.status >= 400 && this.status < 500
  }
}

type QueryValue = string | number | boolean | null | undefined

export interface RequestOptions {
  /** Query string parameters; null/undefined values are skipped. */
  params?: Record<string, QueryValue>
  signal?: AbortSignal
}

function buildUrl(path: string, params?: Record<string, QueryValue>): string {
  const url = `${BASE_URL}${path}`
  if (!params) return url

  const search = new URLSearchParams()
  for (const [key, value] of Object.entries(params)) {
    if (value !== null && value !== undefined) search.set(key, String(value))
  }
  const query = search.toString()
  return query ? `${url}?${query}` : url
}

function isJsonResponse(response: Response): boolean {
  return /\bjson\b/i.test(response.headers.get('content-type') ?? '')
}

async function request<T>(
  method: 'GET' | 'POST',
  path: string,
  body: unknown,
  options: RequestOptions = {},
): Promise<T> {
  const headers: Record<string, string> = { Accept: 'application/json' }
  if (body !== undefined) headers['Content-Type'] = 'application/json'

  let response: Response
  try {
    response = await fetch(buildUrl(path, options.params), {
      method,
      headers,
      body: body === undefined ? undefined : JSON.stringify(body),
      signal: options.signal,
    })
  } catch (error) {
    // Let aborts propagate untouched so TanStack Query can treat them as cancellations.
    if (error instanceof DOMException && error.name === 'AbortError') throw error
    throw new ApiError(0, null, 'Network request failed')
  }

  if (!response.ok) {
    let problem: ProblemDetails | null = null
    if (isJsonResponse(response)) {
      problem = (await response.json().catch(() => null)) as ProblemDetails | null
    }
    throw new ApiError(response.status, problem, `Request failed with status ${response.status}`)
  }

  if (response.status === 204 || !isJsonResponse(response)) {
    return undefined as T
  }

  try {
    return (await response.json()) as T
  } catch {
    throw new ApiError(response.status, null, 'Response body is not valid JSON')
  }
}

export function apiGet<T>(path: string, options?: RequestOptions): Promise<T> {
  return request<T>('GET', path, undefined, options)
}

export function apiPost<TResponse, TBody = unknown>(
  path: string,
  body: TBody,
  options?: RequestOptions,
): Promise<TResponse> {
  return request<TResponse>('POST', path, body, options)
}
