import { useMutation } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { BarChart3, PackageCheck, Route, ShieldCheck } from 'lucide-react'
import { Navigate } from 'react-router'
import { ApiError, getErrorMessage } from '../api/client'
import { useAuth } from '../auth/useAuth'
import { Logo } from '../layout/Logo'

// Seeded demo accounts of the local API. Shown in dev mode only; the
// `import.meta.env.DEV` check lets the production build drop them entirely.
const demoUsers = import.meta.env.DEV
  ? [
      { label: 'Site yöneticisi', email: 'admin@obikargo.test', password: 'Admin123!' },
      { label: 'Firma yöneticisi', email: 'firma@obikargo.test', password: 'Firma123!' },
      { label: 'Gişe personeli', email: 'personel@obikargo.test', password: 'Firma123!' },
    ]
  : []

function loginErrorMessage(error: unknown): string {
  if (error instanceof ApiError && error.status === 401) return 'E-posta veya şifre hatalı.'
  return getErrorMessage(error)
}

const CURRENT_YEAR = new Date().getFullYear()

const FEATURES = [
  { icon: Route, title: 'Sefer ve kapasite', text: 'Her bölümde boş bagaj yerini anlık görün.' },
  { icon: PackageCheck, title: 'Gişede kargo kabul', text: 'Gerçek ölçümü girin, fark otomatik hesaplansın.' },
  { icon: BarChart3, title: 'Günlük rapor', text: 'Ciro, taşınan yük, ek ücret ve iadeler tek ekranda.' },
]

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
    <div className="flex min-h-screen bg-white">
      <aside className="relative hidden w-[46%] max-w-2xl flex-col justify-between overflow-hidden bg-ink-950 p-12 text-white lg:flex">
        <div className="pointer-events-none absolute inset-0" aria-hidden="true">
          <div className="absolute -top-32 -left-24 size-[28rem] rounded-full bg-brand-600/25 blur-3xl" />
          <div className="absolute right-[-10rem] bottom-[-8rem] size-[30rem] rounded-full bg-brand-400/15 blur-3xl" />
          <svg className="absolute inset-0 h-full w-full opacity-[0.07]" xmlns="http://www.w3.org/2000/svg">
            <defs>
              <pattern id="grid" width="32" height="32" patternUnits="userSpaceOnUse">
                <path d="M32 0H0V32" fill="none" stroke="white" strokeWidth="1" />
              </pattern>
            </defs>
            <rect width="100%" height="100%" fill="url(#grid)" />
          </svg>
        </div>

        <Logo inverted caption className="relative" />

        <div className="relative">
          <p className="text-sm font-semibold tracking-wider text-brand-300 uppercase">Otobüs firmaları için</p>
          <h1 className="mt-3 max-w-md text-4xl leading-tight font-semibold tracking-tight">
            Boş bagaj kapasitesini kargo gelirine çevirin.
          </h1>
          <ul className="mt-10 space-y-5">
            {FEATURES.map(({ icon: Icon, title, text }) => (
              <li key={title} className="flex gap-4">
                <span className="flex size-10 shrink-0 items-center justify-center rounded-xl bg-white/[0.06] ring-1 ring-white/10">
                  <Icon className="size-5 text-brand-300" aria-hidden="true" />
                </span>
                <div>
                  <p className="font-semibold">{title}</p>
                  <p className="text-sm text-slate-400">{text}</p>
                </div>
              </li>
            ))}
          </ul>
        </div>

        <p className="relative text-xs text-slate-500">© {CURRENT_YEAR} ObiKargo</p>
      </aside>

      <main className="flex flex-1 items-center justify-center px-5 py-12 sm:px-10">
        <div className="w-full max-w-sm">
          <Logo className="mb-10 lg:hidden" />
          <h2 className="text-2xl font-semibold tracking-tight text-slate-900">Yönetim paneline giriş</h2>
          <p className="mt-1.5 text-sm text-slate-500">Firma veya site yöneticisi hesabınızla devam edin.</p>

          <form onSubmit={handleSubmit} className="mt-8 space-y-4">
            <div>
              <label htmlFor="email" className="field-label">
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
                className="field-input h-11"
                placeholder="ad@firma.com"
              />
            </div>
            <div>
              <label htmlFor="password" className="field-label">
                Şifre
              </label>
              <input
                id="password"
                type="password"
                autoComplete="current-password"
                required
                value={password}
                onChange={(event) => setPassword(event.target.value)}
                className="field-input h-11"
              />
            </div>

            {loginMutation.isError && (
              <p role="alert" className="rounded-lg bg-red-50 px-3 py-2 text-sm text-red-700 ring-1 ring-red-100">
                {loginErrorMessage(loginMutation.error)}
              </p>
            )}

            <button type="submit" disabled={loginMutation.isPending} className="btn btn-primary h-11 w-full text-[15px]">
              {loginMutation.isPending ? 'Giriş yapılıyor…' : 'Giriş yap'}
            </button>
          </form>

          <p className="mt-6 flex items-center gap-2 text-xs text-slate-500">
            <ShieldCheck className="size-4 text-brand-600" aria-hidden="true" />
            Firma kullanıcıları yalnızca kendi firmalarının verisini görür.
          </p>

          {demoUsers.length > 0 && (
            <div className="mt-8 rounded-2xl border border-dashed border-slate-300 p-4 text-sm">
              <p className="text-xs font-semibold tracking-wide text-slate-500 uppercase">Demo kullanıcıları (yalnızca geliştirme)</p>
              <ul className="mt-3 space-y-2">
                {demoUsers.map((demo) => (
                  <li key={demo.email}>
                    <button
                      type="button"
                      onClick={() => {
                        setEmail(demo.email)
                        setPassword(demo.password)
                      }}
                      className="flex w-full items-center justify-between gap-3 rounded-lg px-2 py-1.5 text-left hover:bg-slate-50"
                    >
                      <span className="font-medium text-slate-700">{demo.label}</span>
                      <code className="truncate font-mono text-xs text-slate-500">{demo.email}</code>
                    </button>
                  </li>
                ))}
              </ul>
            </div>
          )}
        </div>
      </main>
    </div>
  )
}
