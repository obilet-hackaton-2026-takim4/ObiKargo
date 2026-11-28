import { lazy } from 'react'

/**
 * Lazy-loaded page components: every page becomes its own chunk, and <Layout>
 * shows a fallback while one downloads. Register new pages here, then add the
 * route in src/router.tsx.
 */
export const HomePage = lazy(() => import('./HomePage'))
export const TripsPage = lazy(() => import('./TripsPage'))
export const PaymentPage = lazy(() => import('./PaymentPage'))
export const OrderConfirmationPage = lazy(() => import('./OrderConfirmationPage'))
export const TrackingPage = lazy(() => import('./TrackingPage'))
export const AboutPage = lazy(() => import('./AboutPage'))
export const ContactPage = lazy(() => import('./ContactPage'))
export const LegalPage = lazy(() => import('./LegalPage'))
export const NotFoundPage = lazy(() => import('./NotFoundPage'))
