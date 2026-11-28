import { Link, useLocation, useParams } from 'react-router'
import MeasurementNotice from '../components/MeasurementNotice'
import PageHeader from '../components/PageHeader'
import { useDocumentMeta } from '../hooks/useDocumentMeta'
import { isOrderConfirmationState } from '../lib/checkout'
import { formatPrice } from '../lib/format'
import { paths } from '../lib/paths'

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

  return (
    <>
      <PageHeader title="Siparişiniz alındı">
        Kargonuzu seçtiğiniz seferin kalkış durağına teslim etmeyi unutmayın.
      </PageHeader>

      <div className="space-y-6">
        <section className="card text-center">
          <p className="text-sm text-slate-500">Takip numaranız</p>
          <p className="mt-1 text-2xl font-bold tracking-wider break-all text-slate-900 select-all">
            {trackingNumber}
          </p>
          {order ? (
            <p className="mt-2 text-sm text-slate-600">
              Ödenen tutar: <strong>{formatPrice(order.totalPrice, order.currency)}</strong>
            </p>
          ) : null}
          <div className="mt-4 flex flex-col justify-center gap-3 sm:flex-row">
            <Link to={paths.tracking(trackingNumber)} className="btn btn-primary">
              Gönderiyi takip et
            </Link>
            <Link to={paths.home} className="btn btn-secondary">
              Yeni gönderi oluştur
            </Link>
          </div>
        </section>

        <MeasurementNotice />
      </div>
    </>
  )
}
