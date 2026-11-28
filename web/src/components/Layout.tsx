import { Suspense } from 'react'
import { Outlet, ScrollRestoration } from 'react-router'
import Footer from './Footer'
import Header from './Header'
import StatusMessage from './StatusMessage'
import SupportWidget from './SupportWidget'

/** Shared shell for every page: header, page content, footer and the support widget. */
export default function Layout() {
  return (
    <div className="flex min-h-dvh flex-col">
      <a
        href="#icerik"
        className="sr-only focus:not-sr-only focus:fixed focus:top-2 focus:left-2 focus:z-50 focus:rounded-lg focus:bg-white focus:px-4 focus:py-2 focus:shadow"
      >
        İçeriğe geç
      </a>
      <Header />
      <main id="icerik" className="mx-auto w-full max-w-5xl flex-1 px-4 py-6 sm:px-6 sm:py-10">
        {/* Pages are lazy-loaded; the shell stays visible while a page chunk downloads. */}
        <Suspense fallback={<StatusMessage variant="loading" title="Yükleniyor…" />}>
          <Outlet />
        </Suspense>
      </main>
      <Footer />
      <SupportWidget />
      <ScrollRestoration />
    </div>
  )
}
