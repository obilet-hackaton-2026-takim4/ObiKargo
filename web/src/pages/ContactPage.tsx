import PageHeader from '../components/PageHeader'
import { useDocumentMeta } from '../hooks/useDocumentMeta'

/**
 * Placeholder page with fictional contact details.
 * TODO: add a support ticket form here, wired to useCreateTicket() from src/api/queries.ts.
 */
export default function ContactPage() {
  useDocumentMeta(
    'İletişim',
    'ObiKargo destek ekibine ulaşın: sorularınız ve gönderinizle ilgili talepleriniz için iletişim kanalları.',
  )

  return (
    <div className="container-page max-w-3xl py-8 sm:py-12">
      <PageHeader title="İletişim" eyebrow="Kurumsal">Sorularınız için bize ulaşın.</PageHeader>
      <div className="card space-y-4 leading-relaxed text-slate-700">
        <p>
          E-posta:{' '}
          <a href="mailto:destek@obikargo.example" className="link">
            destek@obikargo.example
          </a>
        </p>
        <p>
          Hızlı yanıt için sayfanın sağ alt köşesindeki <strong>Destek</strong> düğmesinden bize
          yazabilirsiniz.
        </p>
        <p className="text-sm text-slate-500">
          Bu sayfadaki iletişim bilgileri hackathon için hazırlanmış örnek bilgilerdir.
        </p>
      </div>
    </div>
  )
}
