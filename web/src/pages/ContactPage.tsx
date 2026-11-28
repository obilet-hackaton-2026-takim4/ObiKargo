import { Mail, MessageCircle } from 'lucide-react'
import PageHeader from '../components/PageHeader'
import TicketForm from '../components/TicketForm'
import { useDocumentMeta } from '../hooks/useDocumentMeta'

/** Contact page: fictional contact channels plus the real support ticket form (C7 backend). */
export default function ContactPage() {
  useDocumentMeta(
    'İletişim',
    'ObiKargo destek ekibine ulaşın: sorularınız ve gönderinizle ilgili talepleriniz için iletişim kanalları.',
  )

  return (
    <div className="container-page max-w-3xl py-8 sm:py-12">
      <PageHeader title="İletişim" eyebrow="Kurumsal">
        Sorularınız için bize ulaşın.
      </PageHeader>

      <div className="grid gap-6 sm:grid-cols-2">
        <div className="card space-y-4 leading-relaxed text-slate-700">
          <h2 className="section-title">
            <Mail className="size-5 text-brand-700" aria-hidden="true" />
            Bize yazın
          </h2>
          <p>
            E-posta:{' '}
            <a href="mailto:destek@obikargo.example" className="link">
              destek@obikargo.example
            </a>
          </p>
          <p className="flex items-start gap-2">
            <MessageCircle className="mt-0.5 size-4 shrink-0 text-brand-700" aria-hidden="true" />
            Hızlı yanıt için sayfanın sağ alt köşesindeki <strong>Destek</strong> düğmesinden bize
            yazabilirsiniz.
          </p>
          <p className="text-sm text-slate-500">
            Bu sayfadaki iletişim bilgileri hackathon için hazırlanmış örnek bilgilerdir.
          </p>
        </div>

        <div className="card space-y-4">
          <h2 className="section-title">
            <MessageCircle className="size-5 text-brand-700" aria-hidden="true" />
            Destek talebi oluşturun
          </h2>
          <TicketForm />
        </div>
      </div>
    </div>
  )
}
