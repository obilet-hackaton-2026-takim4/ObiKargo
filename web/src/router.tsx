import { createBrowserRouter } from 'react-router'
import Layout from './components/Layout'
import RouteErrorFallback from './components/RouteErrorFallback'
import { legalSlugs } from './content/legal'
import {
  AboutPage,
  ContactPage,
  HomePage,
  LegalPage,
  NotFoundPage,
  OrderConfirmationPage,
  PaymentPage,
  TrackingPage,
  TripsPage,
} from './pages/lazyPages'

/**
 * Route table (Turkish slugs). When adding or renaming a route, also update nginx.conf (its route list),
 * src/lib/paths.ts and public/sitemap.xml.
 */
export const router = createBrowserRouter([
  {
    path: '/',
    element: <Layout />,
    errorElement: <RouteErrorFallback />,
    children: [
      { index: true, element: <HomePage /> },
      { path: 'seferler', element: <TripsPage /> },
      { path: 'odeme', element: <PaymentPage /> },
      { path: 'siparis/:trackingNumber', element: <OrderConfirmationPage /> },
      // Optional segment: /gonderi-sorgula and /gonderi-sorgula/:trackingNumber
      { path: 'gonderi-sorgula/:trackingNumber?', element: <TrackingPage /> },
      { path: 'hakkimizda', element: <AboutPage /> },
      { path: 'iletisim', element: <ContactPage /> },
      // /kvkk, /mesafeli-satis-sozlesmesi, /tasima-kosullari, /cerez-politikasi
      ...legalSlugs.map((slug) => ({ path: slug, element: <LegalPage slug={slug} /> })),
      { path: '*', element: <NotFoundPage /> },
    ],
  },
])
