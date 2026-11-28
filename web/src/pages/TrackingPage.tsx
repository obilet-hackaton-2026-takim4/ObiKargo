import type { FormEvent } from 'react'
import { useNavigate, useParams } from 'react-router'
import { useTracking } from '../api/queries'
import type { StopInfo, TrackingResult } from '../api/types'
import PageHeader from '../components/PageHeader'
import StatusMessage from '../components/StatusMessage'
import TrackingTimeline from '../components/TrackingTimeline'
import { useDocumentMeta } from '../hooks/useDocumentMeta'
import { getErrorMessage, isNotFound } from '../lib/errors'
import { formatDateTime, formatNumber, formatPrice } from '../lib/format'
import { paths } from '../lib/paths'

function stopLabel(stop: StopInfo): string {
  return `${stop.stationName}, ${stop.districtName} / ${stop.cityName}`
}

/** Placeholder summary of a shipment: every field of the tracking response is surfaced once. */
function TrackingSummary({ tracking }: { tracking: TrackingResult }) {
  const { cargo } = tracking
  const isMeasured = cargo.actualKg !== null && cargo.actualDesi !== null

  return (
    <section className="card">
      <p className="text-sm text-slate-500">Takip no: {tracking.trackingNumber}</p>
      <h2 className="mt-1 text-xl font-bold text-brand-700">{tracking.statusText}</h2>

      <dl className="mt-4 grid gap-4 text-sm sm:grid-cols-2">
        <div>
          <dt className="text-slate-500">Taşıyıcı firma</dt>
          <dd className="font-medium">{tracking.companyName}</dd>
        </div>
        <div>
          <dt className="text-slate-500">Tahmini varış</dt>
          <dd className="font-medium">{formatDateTime(tracking.estimatedArrivalAt)}</dd>
        </div>
        <div>
          <dt className="text-slate-500">Çıkış</dt>
          <dd className="font-medium">{stopLabel(tracking.from)}</dd>
        </div>
        <div>
          <dt className="text-slate-500">Varış</dt>
          <dd className="font-medium">{stopLabel(tracking.to)}</dd>
        </div>
        <div>
          <dt className="text-slate-500">Beyan edilen</dt>
          <dd className="font-medium">
            {formatNumber(cargo.declaredKg)} kg · {formatNumber(cargo.declaredDesi)} desi
          </dd>
        </div>
        <div>
          <dt className="text-slate-500">Ölçülen</dt>
          <dd className="font-medium">
            {isMeasured
              ? `${formatNumber(cargo.actualKg ?? 0)} kg · ${formatNumber(cargo.actualDesi ?? 0)} desi`
              : 'Henüz ölçülmedi'}
          </dd>
        </div>
        {cargo.priceDifference !== null && cargo.priceDifference !== 0 ? (
          <div className="sm:col-span-2">
            <dt className="text-slate-500">
              {cargo.priceDifference > 0 ? 'Tahsil edilecek fiyat farkı' : 'İade edilecek fiyat farkı'}
            </dt>
            {/* ASSUMPTION: positive = extra charge, negative = refund; amounts are in TRY. */}
            <dd className="font-medium">{formatPrice(Math.abs(cargo.priceDifference), 'TRY')}</dd>
          </div>
        ) : null}
      </dl>
    </section>
  )
}

export default function TrackingPage() {
  useDocumentMeta(
    'Gönderi Sorgula',
    'Takip numaranızı girerek ObiKargo gönderinizin durumunu ve hareket geçmişini görüntüleyin.',
  )
  const { trackingNumber } = useParams()
  const navigate = useNavigate()
  const tracking = useTracking(trackingNumber)

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const value = new FormData(event.currentTarget).get('trackingNumber')
    const next = typeof value === 'string' ? value.trim() : ''
    if (next) navigate(paths.tracking(next))
  }

  return (
    <>
      <PageHeader title="Gönderi Sorgula">
        Takip numaranızı girerek gönderinizin nerede olduğunu görün.
      </PageHeader>

      {/* key: re-mounts the uncontrolled input when the tracking number in the URL changes. */}
      <form
        key={trackingNumber ?? ''}
        onSubmit={handleSubmit}
        className="card flex flex-col gap-3 sm:flex-row sm:items-end"
      >
        <div className="flex-1">
          <label htmlFor="trackingNumber" className="field-label">
            Takip numarası
          </label>
          <input
            id="trackingNumber"
            name="trackingNumber"
            className="field-input"
            defaultValue={trackingNumber ?? ''}
            placeholder="Takip numaranızı yazın"
            autoComplete="off"
            autoCapitalize="characters"
            required
          />
        </div>
        <button type="submit" className="btn btn-primary">
          Sorgula
        </button>
      </form>

      {trackingNumber ? (
        <div className="mt-6 space-y-6">
          {tracking.isPending ? (
            <StatusMessage variant="loading" title="Gönderi sorgulanıyor…" />
          ) : tracking.isError ? (
            isNotFound(tracking.error) ? (
              <StatusMessage variant="empty" title="Gönderi bulunamadı">
                Bu takip numarasına ait bir gönderi yok. Numarayı kontrol edip tekrar deneyin.
              </StatusMessage>
            ) : (
              <StatusMessage
                variant="error"
                title="Gönderi sorgulanamadı"
                action={
                  <button
                    type="button"
                    className="btn btn-secondary"
                    onClick={() => tracking.refetch()}
                  >
                    Tekrar dene
                  </button>
                }
              >
                {getErrorMessage(tracking.error)}
              </StatusMessage>
            )
          ) : (
            <>
              <TrackingSummary tracking={tracking.data} />
              <section className="card">
                <h2 className="mb-4 font-semibold text-slate-900">Gönderi hareketleri</h2>
                <TrackingTimeline events={tracking.data.events} />
              </section>
            </>
          )}
        </div>
      ) : null}
    </>
  )
}
