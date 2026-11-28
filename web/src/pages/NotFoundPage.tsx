import { useEffect } from 'react'
import { Link } from 'react-router'
import PageHeader from '../components/PageHeader'
import { useDocumentMeta } from '../hooks/useDocumentMeta'
import { paths } from '../lib/paths'

export default function NotFoundPage() {
  useDocumentMeta('Sayfa bulunamadı', 'Aradığınız sayfa bulunamadı.')

  // An unknown address must not be indexed as a page of its own (soft 404). The tag goes away with the page.
  useEffect(() => {
    const robots = document.createElement('meta')
    robots.name = 'robots'
    robots.content = 'noindex'
    document.head.appendChild(robots)
    return () => robots.remove()
  }, [])

  return (
    <div className="container-page max-w-3xl py-12 sm:py-20">
      <PageHeader title="Sayfa bulunamadı" eyebrow="404">
        Aradığınız sayfa taşınmış veya hiç var olmamış olabilir.
      </PageHeader>
      <div className="flex flex-col gap-3 sm:flex-row">
        <Link to={paths.home} className="btn btn-accent">
          Ana sayfaya dön
        </Link>
        <Link to={paths.tracking()} className="btn btn-secondary">
          Gönderi sorgula
        </Link>
      </div>
    </div>
  )
}
