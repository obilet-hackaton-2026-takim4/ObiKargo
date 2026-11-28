import { Suspense } from 'react'
import { Outlet, ScrollRestoration } from 'react-router'
import Footer from './Footer'
import Header from './Header'
import StatusMessage from './StatusMessage'
import SupportWidget from './SupportWidget'

/** Shared shell for every page: header, page content, footer and the support widget. */
export default function Layout() {
  return (
    <div className="flex min-h-dvh flex-col pr-[env(safe-area-inset-right)] pl-[env(safe-area-inset-left)]">
      <a
        href="#icerik"
        className="sr-only focus:not-sr-only focus:fixed focus:top-2 focus:left-2 focus:z-50 focus:rounded-lg focus:bg-white focus:px-4 focus:py-2 focus:font-semibold focus:shadow-raised"
      >
        İçeriğe geç
      </a>
      <Header />
      {/* Full width: each page wraps its content in .container-page, full-bleed bands sit outside it. */}
      <main id="icerik" className="flex-1">
        {/* Pages are lazy-loaded; the shell stays visible while a page chunk downloads. */}
        <Suspense
          fallback={
            <div className="container-page py-10">
              <StatusMessage variant="loading" title="Yükleniyor…" />
            </div>
          }
        >
          <Outlet />
        </Suspense>
      </main>
      <Footer />
      <SupportWidget />
      <ScrollRestoration />
    </div>
  )
}
