import { useEffect } from 'react'
import { useLocation } from 'react-router'

const SITE_NAME = 'ObiKargo'

function setMetaContent(selector: string, content: string) {
  document.head.querySelector<HTMLMetaElement>(selector)?.setAttribute('content', content)
}

/**
 * Canonical URL of the page in the address bar: origin + path, without query
 * string, hash or trailing slash (the root keeps its slash).
 */
function currentCanonicalUrl(): string {
  const { origin, pathname } = window.location
  const path = pathname.replace(/\/+$/, '')
  return `${origin}${path || '/'}`
}

/**
 * Keeps exactly one <link rel="canonical"> in <head> and points it at `url`.
 * Reuses the first one found and removes any other; creates it when there is none.
 */
function setCanonicalLink(url: string) {
  const links = document.head.querySelectorAll<HTMLLinkElement>('link[rel~="canonical"]')
  const link = links[0] ?? document.head.appendChild(document.createElement('link'))
  link.rel = 'canonical'
  link.setAttribute('href', url)
  links.forEach((duplicate, index) => {
    if (index > 0) duplicate.remove()
  })
}

/**
 * Sets the document title and description (plus the matching Open Graph tags) for a page.
 * Call it once at the top of every page component.
 *
 * It also keeps <link rel="canonical"> and og:url equal to the canonical URL of the
 * page (see currentCanonicalUrl).
 *
 * Note: this runs in the browser only. Crawlers that do not execute JS see the
 * defaults in index.html; prerendering/SSR would be the next step if that matters.
 */
export function useDocumentMeta(title: string, description: string) {
  // A page can stay mounted while the address changes (TrackingPage serves both
  // /gonderi-sorgula and /gonderi-sorgula/:trackingNumber with the same title), so the
  // canonical URL follows the route, not the title and description.
  const { pathname } = useLocation()

  useEffect(() => {
    const fullTitle = `${title} | ${SITE_NAME}`
    document.title = fullTitle
    setMetaContent('meta[name="description"]', description)
    setMetaContent('meta[property="og:title"]', fullTitle)
    setMetaContent('meta[property="og:description"]', description)
  }, [title, description])

  useEffect(() => {
    const canonicalUrl = currentCanonicalUrl()
    setCanonicalLink(canonicalUrl)
    setMetaContent('meta[property="og:url"]', canonicalUrl)
  }, [pathname])
}
