import { useEffect } from 'react'

const SITE_NAME = 'ObiKargo'

function setMetaContent(selector: string, content: string) {
  document.head.querySelector<HTMLMetaElement>(selector)?.setAttribute('content', content)
}

/**
 * Sets the document title and description (plus the matching Open Graph tags) for a page.
 * Call it once at the top of every page component.
 *
 * Note: this runs in the browser only. Crawlers that do not execute JS see the
 * defaults in index.html; prerendering/SSR would be the next step if that matters.
 */
export function useDocumentMeta(title: string, description: string) {
  useEffect(() => {
    const fullTitle = `${title} | ${SITE_NAME}`
    document.title = fullTitle
    setMetaContent('meta[name="description"]', description)
    setMetaContent('meta[property="og:title"]', fullTitle)
    setMetaContent('meta[property="og:description"]', description)
  }, [title, description])
}
