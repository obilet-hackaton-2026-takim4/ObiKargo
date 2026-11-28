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
