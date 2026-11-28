import { Link } from 'react-router'

/** 403 screen rendered by RequirePermission instead of the protected page. */
export function ForbiddenPage() {
  return (
    <div className="mx-auto mt-16 max-w-md text-center">
      <p className="text-sm font-semibold text-slate-500">403</p>
      <h1 className="mt-1 text-2xl font-semibold text-slate-900">Yetkiniz yok</h1>
      <p className="mt-2 text-slate-600">
        Bu sayfayı görüntüleme yetkiniz bulunmuyor. Erişmeniz gerekiyorsa yöneticinizle iletişime geçin.
      </p>
      <Link to="/" className="mt-6 inline-block text-sm font-medium text-indigo-700 hover:underline">
        Panele dön
      </Link>
    </div>
  )
}
