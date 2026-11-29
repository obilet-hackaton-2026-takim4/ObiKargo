import { useDocumentMeta } from '../hooks/useDocumentMeta'

/**
 * Last-resort screen for unexpected render errors and failed page-chunk downloads
 * (e.g. the user has an old tab open after a new deploy). Rendered instead of the
 * whole layout, so it must not depend on anything that could itself be broken; the
 * only shared piece it uses is the document-meta hook, so the error page still gets
 * a title, canonical URL and og:url like every other page.
 */
export default function RouteErrorFallback() {
  useDocumentMeta('Bir şeyler ters gitti', 'Sayfa yüklenirken beklenmeyen bir hata oluştu.')

  return (
    <main className="mx-auto flex min-h-dvh max-w-md flex-col items-center justify-center gap-4 px-4 text-center">
      <h1 className="text-2xl font-extrabold text-slate-900">Bir şeyler ters gitti</h1>
      <p className="text-slate-600">Sayfa yüklenirken beklenmeyen bir hata oluştu.</p>
      <button type="button" className="btn btn-primary" onClick={() => window.location.reload()}>
        Sayfayı yenile
      </button>
    </main>
  )
}
