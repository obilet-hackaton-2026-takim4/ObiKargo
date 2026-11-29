import { Check, Copy, MapPinned, PackageOpen, PackageSearch, Plus, ShieldCheck } from 'lucide-react'
import { useState } from 'react'
import { Link, useLocation, useParams } from 'react-router'
import CheckoutSteps from '../components/CheckoutSteps'
import MeasurementNotice from '../components/MeasurementNotice'
import Notice from '../components/Notice'
import { useDocumentMeta } from '../hooks/useDocumentMeta'
import { isOrderConfirmationState } from '../lib/checkout'
import { formatPrice } from '../lib/format'
import { paths } from '../lib/paths'

const nextSteps = [
  {
    icon: PackageOpen,
    title: 'Kargonuzu paketleyin',
    body: 'Sağlam bir kutu kullanın ve paketin üzerine takip numaranızı yazın.',
  },
  {
    icon: MapPinned,
    title: 'Kalkış durağına teslim edin',
    body: 'Seçtiğiniz seferin kalkış durağına, otobüs kalkmadan önce bırakın. Kargonuz orada tartılıp ölçülür.',
  },
  {
    icon: PackageSearch,
    title: 'Yolculuğunu izleyin',
    body: 'Takip numarasını alıcıyla paylaşın; kargo varışa ulaşınca durağından teslim alabilir.',
  },
]

function CopyButton({ value }: { value: string }) {
  const [isCopied, setIsCopied] = useState(false)

  async function copy() {
    try {
      await navigator.clipboard.writeText(value)
      setIsCopied(true)
      window.setTimeout(() => setIsCopied(false), 2000)
    } catch {
      // Clipboard can be blocked (insecure context, permissions); the number stays selectable.
    }
  }

  return (
    <button type="button" className="btn btn-secondary" onClick={copy}>
      {isCopied ? (
        <Check className="size-4 text-emerald-600" aria-hidden="true" />
      ) : (
        <Copy className="size-4" aria-hidden="true" />
      )}
      <span aria-live="polite">{isCopied ? 'Kopyalandı' : 'Kopyala'}</span>
    </button>
  )
}

/**
 * Shown right after a successful order. The tracking number comes from the URL, so the
 * page also works on refresh; the price is only known when we arrive from the payment step.
 */
export default function OrderConfirmationPage() {
  useDocumentMeta(
    'Siparişiniz alındı',
    'Siparişiniz oluşturuldu. Takip numaranızla gönderinizi izleyebilirsiniz.',
  )
  const { trackingNumber = '' } = useParams()
  const location = useLocation()
  const order = isOrderConfirmationState(location.state) ? location.state.order : null
  // A history entry from before insurance existed has no `insurance` field.
  const insurance = Array.isArray(order?.insurance) ? order.insurance : []

  return (
    <div className="container-page max-w-3xl py-6 sm:py-10">
      <CheckoutSteps current={2} />

      <section className="card animate-pop-in overflow-hidden p-0 text-center sm:p-0">
        <div className="bg-gradient-to-b from-emerald-50 to-white px-4 pt-8 pb-6 sm:px-8">
          <span className="mx-auto flex size-16 items-center justify-center rounded-full bg-emerald-600 text-white shadow-raised ring-8 ring-emerald-100">
            <Check className="size-8" strokeWidth={3} aria-hidden="true" />
          </span>
          <h1 className="mt-5 text-2xl font-extrabold text-slate-900 sm:text-3xl">
            Siparişiniz alındı
          </h1>
          <p className="mt-2 text-slate-600">
            Kargonuzu seçtiğiniz seferin kalkış durağına teslim etmeyi unutmayın.
          </p>
        </div>

        <div className="px-4 pb-8 sm:px-8">
          <div className="rounded-2xl border-2 border-dashed border-brand-200 bg-brand-50/50 p-5">
            <p className="text-sm font-semibold text-slate-600">Takip numaranız</p>
            <p className="mt-1 text-2xl font-extrabold tracking-widest break-all text-brand-900 select-all sm:text-3xl">
              {trackingNumber}
            </p>
            <div className="mt-4 flex justify-center">
              <CopyButton value={trackingNumber} />
            </div>
          </div>

          {order ? (
            <p className="mt-4 text-sm text-slate-600">
              Ödenen tutar:{' '}
              <strong className="text-slate-900">{formatPrice(order.totalPrice, order.currency)}</strong>
            </p>
          ) : null}
          {insurance.length > 0 ? (
            <p className="mt-3 flex flex-wrap items-center justify-center gap-2 text-sm text-slate-600">
              <span className="badge bg-emerald-50 text-emerald-700 ring-1 ring-emerald-200">
                <ShieldCheck className="size-3.5" aria-hidden="true" />
                Sigortalı
              </span>
              {insurance.map((line) => line.name).join(', ')}
            </p>
          ) : null}
          {order?.emailStatus === 'failed' ? (
            <div className="mt-4 text-left">
              <Notice tone="warning" title="Onay e-postası hakkında">
                <p>
                  Onay e-postası şu anda gönderilemedi. Siparişiniz oluştu; takip numaranızla
                  gönderinizi takip edebilirsiniz.
                </p>
              </Notice>
            </div>
          ) : null}

          <div className="mt-6 flex flex-col justify-center gap-3 sm:flex-row">
            <Link to={paths.tracking(trackingNumber)} className="btn btn-primary btn-lg">
              <PackageSearch className="size-5" aria-hidden="true" />
              Gönderiyi takip et
            </Link>
            <Link to={paths.home} className="btn btn-secondary btn-lg">
              <Plus className="size-5" aria-hidden="true" />
              Yeni gönderi oluştur
            </Link>
          </div>
        </div>
      </section>

      <section aria-labelledby="next-steps" className="mt-8">
        <h2 id="next-steps" className="text-lg font-bold text-slate-900">
          Şimdi ne yapmalıyım?
        </h2>
        <ol className="mt-4 space-y-3">
          {nextSteps.map(({ icon: Icon, title, body }, index) => (
            <li key={title} className="card flex gap-4 p-4 sm:p-5">
              <span className="relative flex size-11 shrink-0 items-center justify-center rounded-xl bg-brand-50 text-brand-700">
                <Icon className="size-5.5" aria-hidden="true" />
                <span className="absolute -top-1.5 -right-1.5 flex size-5 items-center justify-center rounded-full bg-accent-600 text-[0.6875rem] font-bold text-white">
                  {index + 1}
                </span>
              </span>
              <div>
                <h3 className="font-bold text-slate-900">{title}</h3>
                <p className="mt-0.5 text-sm leading-relaxed text-slate-600">{body}</p>
              </div>
            </li>
          ))}
        </ol>
      </section>

      <div className="mt-6">
        <MeasurementNotice />
      </div>
    </div>
  )
}
