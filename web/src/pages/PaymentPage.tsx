import type { FormEvent } from 'react'
import { Link, useLocation, useNavigate } from 'react-router'
import { useCreateOrder } from '../api/queries'
import type { CreateOrderRequest } from '../api/types'
import MeasurementNotice from '../components/MeasurementNotice'
import Notice from '../components/Notice'
import PageHeader from '../components/PageHeader'
import StatusMessage from '../components/StatusMessage'
import { useDocumentMeta } from '../hooks/useDocumentMeta'
import { legalPath } from '../content/legal'
import { isCheckoutState, type OrderConfirmationState } from '../lib/checkout'
import { getErrorMessage } from '../lib/errors'
import { formatDateTime, formatNumber, formatPrice } from '../lib/format'
import { paths } from '../lib/paths'

/** Reads a text field from submitted form data. */
function text(data: FormData, name: string): string {
  const value = data.get(name)
  return typeof value === 'string' ? value.trim() : ''
}

/**
 * DUMMY payment step: collects sender/receiver/card fields and the legal acceptances,
 * then creates the order. No real payment happens anywhere.
 *
 * Placeholder form: fields are uncontrolled and rely on native validation only.
 * TODO: input masks, proper field-level validation and API validation error mapping.
 */
export default function PaymentPage() {
  useDocumentMeta(
    'Ödeme',
    'Gönderi bilgilerinizi girin, sözleşmeleri onaylayın ve siparişinizi tamamlayın.',
  )
  const location = useLocation()
  const navigate = useNavigate()
  const createOrder = useCreateOrder()

  // The selected trip arrives via router state from /seferler; it is missing on a direct visit.
  const checkout = isCheckoutState(location.state) ? location.state : null

  if (!checkout) {
    return (
      <>
        <PageHeader title="Ödeme" />
        <StatusMessage
          variant="empty"
          title="Önce bir sefer seçmelisiniz"
          action={
            <Link to={paths.home} className="btn btn-primary">
              Sefer ara
            </Link>
          }
        >
          Ödeme adımına, sefer sonuçlarından bir otobüs seçerek ulaşabilirsiniz.
        </StatusMessage>
      </>
    )
  }

  const { trip, kg, desi } = checkout

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const data = new FormData(event.currentTarget)

    const order: CreateOrderRequest = {
      tripId: trip.tripId,
      fromStopId: trip.fromStop.stopId,
      toStopId: trip.toStop.stopId,
      cargo: { kg, desi, description: text(data, 'cargoDescription') },
      sender: {
        fullName: text(data, 'senderFullName'),
        phone: text(data, 'senderPhone'),
        email: text(data, 'senderEmail'),
      },
      receiver: {
        fullName: text(data, 'receiverFullName'),
        phone: text(data, 'receiverPhone'),
      },
      payment: {
        cardHolder: text(data, 'cardHolder'),
        cardNumber: text(data, 'cardNumber'),
        expiry: text(data, 'cardExpiry'),
        cvv: text(data, 'cardCvv'),
      },
      acceptances: {
        kvkk: data.get('acceptKvkk') === 'on',
        distanceSales: data.get('acceptDistanceSales') === 'on',
        cargoTerms: data.get('acceptCargoTerms') === 'on',
      },
    }

    createOrder.mutate(order, {
      onSuccess: (response) => {
        const state: OrderConfirmationState = { order: response }
        // replace: going "back" from the confirmation must not land on a re-submittable form.
        navigate(paths.order(response.trackingNumber), { state, replace: true })
      },
    })
  }

  return (
    <>
      <PageHeader title="Ödeme">Gönderi bilgilerinizi girin ve siparişinizi tamamlayın.</PageHeader>

      <div className="grid gap-6 lg:grid-cols-3">
        <section aria-labelledby="order-summary" className="card h-fit lg:order-last">
          <h2 id="order-summary" className="font-semibold text-slate-900">
            Sipariş özeti
          </h2>
          <dl className="mt-3 space-y-2 text-sm">
            <div>
              <dt className="text-slate-500">Firma</dt>
              <dd className="font-medium">{trip.company.name}</dd>
            </div>
            <div>
              <dt className="text-slate-500">Kalkış</dt>
              <dd className="font-medium">
                {trip.fromStop.stationName}, {trip.fromStop.cityName} ·{' '}
                {formatDateTime(trip.fromStop.departureAt)}
              </dd>
            </div>
            <div>
              <dt className="text-slate-500">Tahmini varış</dt>
              <dd className="font-medium">
                {trip.toStop.stationName}, {trip.toStop.cityName} ·{' '}
                {formatDateTime(trip.toStop.arrivalAt)}
              </dd>
            </div>
            <div>
              <dt className="text-slate-500">Kargo (beyan)</dt>
              <dd className="font-medium">
                {formatNumber(kg)} kg · {formatNumber(desi)} desi
              </dd>
            </div>
            <div className="border-t border-slate-100 pt-2">
              <dt className="text-slate-500">Tutar</dt>
              <dd className="text-xl font-bold">{formatPrice(trip.price, trip.currency)}</dd>
            </div>
          </dl>
        </section>

        <form onSubmit={handleSubmit} className="space-y-6 lg:col-span-2">
          <fieldset className="card grid gap-4 sm:grid-cols-2">
            <legend className="sr-only">Gönderici bilgileri</legend>
            <h2 className="font-semibold text-slate-900 sm:col-span-2" aria-hidden="true">
              Gönderici bilgileri
            </h2>
            <div className="sm:col-span-2">
              <label htmlFor="senderFullName" className="field-label">
                Ad Soyad
              </label>
              <input
                id="senderFullName"
                name="senderFullName"
                className="field-input"
                autoComplete="name"
                required
              />
            </div>
            <div>
              <label htmlFor="senderPhone" className="field-label">
                Telefon
              </label>
              <input
                id="senderPhone"
                name="senderPhone"
                type="tel"
                className="field-input"
                autoComplete="tel"
                required
              />
            </div>
            <div>
              <label htmlFor="senderEmail" className="field-label">
                E-posta
              </label>
              <input
                id="senderEmail"
                name="senderEmail"
                type="email"
                className="field-input"
                autoComplete="email"
                required
              />
            </div>
          </fieldset>

          <fieldset className="card grid gap-4 sm:grid-cols-2">
            <legend className="sr-only">Alıcı bilgileri</legend>
            <h2 className="font-semibold text-slate-900 sm:col-span-2" aria-hidden="true">
              Alıcı bilgileri
            </h2>
            <div>
              <label htmlFor="receiverFullName" className="field-label">
                Ad Soyad
              </label>
              <input
                id="receiverFullName"
                name="receiverFullName"
                className="field-input"
                autoComplete="off"
                required
              />
            </div>
            <div>
              <label htmlFor="receiverPhone" className="field-label">
                Telefon
              </label>
              <input
                id="receiverPhone"
                name="receiverPhone"
                type="tel"
                className="field-input"
                autoComplete="off"
                required
              />
            </div>
            <div className="sm:col-span-2">
              <label htmlFor="cargoDescription" className="field-label">
                Kargo içeriği
              </label>
              <input
                id="cargoDescription"
                name="cargoDescription"
                className="field-input"
                placeholder="Örn. kitap, kıyafet"
                required
              />
            </div>
          </fieldset>

          <fieldset className="card grid gap-4 sm:grid-cols-2">
            <legend className="sr-only">Kart bilgileri</legend>
            <h2 className="font-semibold text-slate-900 sm:col-span-2" aria-hidden="true">
              Kart bilgileri
            </h2>
            <div className="sm:col-span-2">
              <Notice title="Bu bir demo ödeme ekranıdır">
                <p>
                  Gerçek bir tahsilat yapılmaz. Lütfen gerçek kart bilgilerinizi girmeyin; alanları
                  rastgele değerlerle doldurabilirsiniz.
                </p>
              </Notice>
            </div>
            {/* autoComplete="off" on purpose: do not invite the browser to fill in a real card. */}
            <div className="sm:col-span-2">
              <label htmlFor="cardHolder" className="field-label">
                Kart üzerindeki isim
              </label>
              <input
                id="cardHolder"
                name="cardHolder"
                className="field-input"
                autoComplete="off"
                required
              />
            </div>
            <div className="sm:col-span-2">
              <label htmlFor="cardNumber" className="field-label">
                Kart numarası
              </label>
              <input
                id="cardNumber"
                name="cardNumber"
                className="field-input"
                inputMode="numeric"
                autoComplete="off"
                placeholder="0000 0000 0000 0000"
                required
              />
            </div>
            <div>
              <label htmlFor="cardExpiry" className="field-label">
                Son kullanma (AA/YY)
              </label>
              <input
                id="cardExpiry"
                name="cardExpiry"
                className="field-input"
                inputMode="numeric"
                autoComplete="off"
                placeholder="AA/YY"
                required
              />
            </div>
            <div>
              <label htmlFor="cardCvv" className="field-label">
                CVV
              </label>
              <input
                id="cardCvv"
                name="cardCvv"
                className="field-input"
                inputMode="numeric"
                autoComplete="off"
                placeholder="000"
                required
              />
            </div>
          </fieldset>

          <MeasurementNotice />

          <fieldset className="card space-y-1">
            <legend className="sr-only">Onaylar</legend>
            <h2 className="font-semibold text-slate-900" aria-hidden="true">
              Onaylar
            </h2>
            {/* Legal links open in a new tab so the filled-in form is not lost. */}
            <label className="flex min-h-11 items-center gap-3 text-sm">
              <input type="checkbox" name="acceptKvkk" className="size-5 shrink-0" required />
              <span>
                <a href={legalPath('kvkk')} target="_blank" rel="noreferrer" className="link">
                  KVKK Aydınlatma Metni
                </a>
                'ni okudum.
              </span>
            </label>
            <label className="flex min-h-11 items-center gap-3 text-sm">
              <input
                type="checkbox"
                name="acceptDistanceSales"
                className="size-5 shrink-0"
                required
              />
              <span>
                <a
                  href={legalPath('mesafeli-satis-sozlesmesi')}
                  target="_blank"
                  rel="noreferrer"
                  className="link"
                >
                  Mesafeli Satış Sözleşmesi
                </a>
                'ni kabul ediyorum.
              </span>
            </label>
            <label className="flex min-h-11 items-center gap-3 text-sm">
              <input type="checkbox" name="acceptCargoTerms" className="size-5 shrink-0" required />
              <span>
                <a
                  href={legalPath('tasima-kosullari')}
                  target="_blank"
                  rel="noreferrer"
                  className="link"
                >
                  Taşıma Koşulları
                </a>
                'nı kabul ediyorum.
              </span>
            </label>
          </fieldset>

          {createOrder.isError ? (
            <StatusMessage variant="error" title="Sipariş oluşturulamadı">
              {getErrorMessage(createOrder.error)}
            </StatusMessage>
          ) : null}

          <button
            type="submit"
            className="btn btn-primary w-full text-base"
            disabled={createOrder.isPending}
          >
            {createOrder.isPending
              ? 'Sipariş oluşturuluyor…'
              : `${formatPrice(trip.price, trip.currency)} öde ve siparişi tamamla`}
          </button>
        </form>
      </div>
    </>
  )
}
