import { useMutation } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { Navigate } from 'react-router'
import { ApiError, getErrorMessage } from '../api/client'
import { useAuth } from '../auth/useAuth'

// Seeded demo accounts of the local API. Shown in dev mode only; the
// `import.meta.env.DEV` check lets the production build drop them entirely.
const demoUsers = import.meta.env.DEV
  ? [
      { label: 'Site yöneticisi', email: 'admin@obikargo.test', password: 'Admin123!' },
      { label: 'Firma kullanıcısı', email: 'firma@obikargo.test', password: 'Firma123!' },
    ]
  : []

function loginErrorMessage(error: unknown): string {
  if (error instanceof ApiError && error.status === 401) return 'E-posta veya şifre hatalı.'
  return getErrorMessage(error)
}

const inputClass =
  'mt-1 block w-full rounded-md border border-slate-300 px-3 py-2 text-sm shadow-xs focus:border-indigo-500 focus:ring-1 focus:ring-indigo-500 focus:outline-none'

export function LoginPage() {
  const { status, login } = useAuth()
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')

  const loginMutation = useMutation({
    mutationFn: (credentials: { email: string; password: string }) =>
      login(credentials.email, credentials.password),
  })

  // Already signed in, or the login above just succeeded.
  if (status === 'authenticated') return <Navigate to="/" replace />

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    loginMutation.mutate({ email: email.trim(), password })
  }

  return (
    <div className="flex min-h-screen items-center justify-center px-4 py-10">
      <div className="w-full max-w-sm">
        <h1 className="text-center text-2xl font-semibold text-slate-900">ObiKargo</h1>
        <p className="mt-1 text-center text-sm text-slate-600">Yönetim paneline giriş yapın</p>

        <form
          onSubmit={handleSubmit}
          className="mt-6 space-y-4 rounded-lg border border-slate-200 bg-white p-6 shadow-sm"
        >
          <div>
            <label htmlFor="email" className="block text-sm font-medium text-slate-700">
              E-posta
            </label>
            <input
              id="email"
              type="email"
              autoComplete="username"
              required
              autoFocus
              value={email}
              onChange={(event) => setEmail(event.target.value)}
              className={inputClass}
            />
          </div>
          <div>
            <label htmlFor="password" className="block text-sm font-medium text-slate-700">
              Şifre
            </label>
            <input
              id="password"
              type="password"
              autoComplete="current-password"
              required
              value={password}
              onChange={(event) => setPassword(event.target.value)}
              className={inputClass}
            />
          </div>

          {loginMutation.isError && (
            <p role="alert" className="rounded-md bg-red-50 px-3 py-2 text-sm text-red-700">
              {loginErrorMessage(loginMutation.error)}
            </p>
          )}

          <button
            type="submit"
            disabled={loginMutation.isPending}
            className="w-full rounded-md bg-indigo-600 px-3 py-2 text-sm font-semibold text-white hover:bg-indigo-700 disabled:opacity-60"
          >
            {loginMutation.isPending ? 'Giriş yapılıyor…' : 'Giriş yap'}
          </button>
        </form>

        {demoUsers.length > 0 && (
          <div className="mt-4 rounded-lg border border-dashed border-slate-300 bg-white p-4 text-sm">
            <p className="font-medium text-slate-700">Demo kullanıcıları (yalnızca geliştirme ortamında görünür)</p>
            <ul className="mt-2 space-y-2">
              {demoUsers.map((demo) => (
                <li key={demo.email} className="flex items-center justify-between gap-3">
                  <span className="min-w-0 text-slate-600">
                    {demo.label}
                    <br />
                    <code className="font-mono text-xs break-all text-slate-800">
                      {demo.email} / {demo.password}
                    </code>
                  </span>
                  <button
                    type="button"
                    onClick={() => {
                      setEmail(demo.email)
                      setPassword(demo.password)
                    }}
                    className="shrink-0 rounded-md border border-slate-300 px-2 py-1 text-xs font-medium text-slate-700 hover:bg-slate-100"
                  >
                    Doldur
                  </button>
                </li>
              ))}
            </ul>
          </div>
        )}
      </div>
    </div>
  )
}
