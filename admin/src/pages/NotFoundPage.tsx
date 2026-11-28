import { Link } from 'react-router'

export function NotFoundPage() {
  return (
    <div className="mx-auto mt-16 max-w-md text-center">
      <p className="text-sm font-semibold text-slate-500">404</p>
      <h1 className="mt-1 text-2xl font-semibold text-slate-900">Sayfa bulunamadı</h1>
      <p className="mt-2 text-slate-600">Aradığınız sayfa taşınmış veya hiç var olmamış olabilir.</p>
      <Link to="/" className="mt-6 inline-block text-sm font-medium text-indigo-700 hover:underline">
        Panele dön
      </Link>
    </div>
  )
}
