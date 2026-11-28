/**
 * Single source of truth for route paths (Turkish slugs).
 * Keep in sync with src/router.tsx and public/sitemap.xml.
 * Legal page paths are derived from the content map in src/content/legal.ts.
 */
export const paths = {
  home: '/',
  trips: '/seferler',
  payment: '/odeme',
  order: (trackingNumber: string) => `/siparis/${encodeURIComponent(trackingNumber)}`,
  tracking: (trackingNumber?: string) =>
    trackingNumber ? `/gonderi-sorgula/${encodeURIComponent(trackingNumber)}` : '/gonderi-sorgula',
  about: '/hakkimizda',
  contact: '/iletisim',
} as const

/**
 * href for a link that opens in a new tab. The mobile app (mobile/) sets VITE_SITE_URL, so there
 * such links open the live site in the system browser and the app keeps its filled-in form.
 */
export function newTabHref(path: string): string {
  const site = (import.meta.env.VITE_SITE_URL ?? '').replace(/\/+$/, '')
  return `${site}${path}`
}
