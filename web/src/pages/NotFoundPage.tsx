import { Link } from 'react-router'
import PageHeader from '../components/PageHeader'
import { useDocumentMeta } from '../hooks/useDocumentMeta'
import { paths } from '../lib/paths'

export default function NotFoundPage() {
  useDocumentMeta('Sayfa bulunamadı', 'Aradığınız sayfa bulunamadı.')

  return (
    <>
      <PageHeader title="Sayfa bulunamadı">
        Aradığınız sayfa taşınmış veya hiç var olmamış olabilir.
      </PageHeader>
      <div className="flex flex-col gap-3 sm:flex-row">
        <Link to={paths.home} className="btn btn-primary">
          Ana sayfaya dön
        </Link>
        <Link to={paths.tracking()} className="btn btn-secondary">
          Gönderi sorgula
        </Link>
      </div>
    </>
  )
}
