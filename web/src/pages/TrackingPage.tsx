import { Ban, Bus, Check, Clock, PackageSearch, Ruler, Search, ShieldCheck } from 'lucide-react'
import type { FormEvent } from 'react'
import { useNavigate, useParams } from 'react-router'
import { useTracking } from '../api/queries'
import type { StopInfo, TrackingResult } from '../api/types'
import PageHeader from '../components/PageHeader'
import StatusMessage from '../components/StatusMessage'
import TrackingTimeline from '../components/TrackingTimeline'
import { useDocumentMeta } from '../hooks/useDocumentMeta'
import { getErrorMessage, isNotFound } from '../lib/errors'
import { formatDateTime, formatNumber, formatPrice, formatTime } from '../lib/format'
import { paths } from '../lib/paths'

/**
 * Progress stages of an order, keyed by the API's `status` (OrderStatus name).
 * These are stage captions for the progress bar; the current status itself is shown
 * with the API's own `statusText`.
 */
const stages = [
  { status: 'Paid', label: 'Sipariş' },
  { status: 'Accepted', label: 'Teslim alındı' },
  { status: 'InTransit', label: 'Yolda' },
  { status: 'ReadyForPickup', label: 'Varışta' },
  { status: 'Delivered', label: 'Teslim edildi' },
]

function StageProgress({ status }: { status: string }) {
  const currentIndex = stages.findIndex((stage) => stage.status === status)
  if (currentIndex === -1) return null

  return (
    <ol className="mt-6 grid grid-cols-5 gap-1" aria-label="Gönderi aşamaları">
      {stages.map((stage, index) => {
        const isDone = index < currentIndex
        const isCurrent = index === currentIndex
        return (
          <li key={stage.status} className="flex flex-col items-center text-center" aria-current={isCurrent ? 'step' : undefined}>
            <div className="flex w-full items-center">
              <span className={`h-1 flex-1 rounded ${index === 0 ? 'invisible' : index <= currentIndex ? 'bg-brand-600' : 'bg-slate-200'}`} />
              <span
                className={`flex size-8 shrink-0 items-center justify-center rounded-full text-xs font-bold ${
                  isDone
                    ? 'bg-brand-600 text-white'
                    : isCurrent
                      ? 'bg-accent-600 text-white ring-4 ring-accent-100'
                      : 'bg-slate-100 text-slate-400 ring-1 ring-slate-200'
                }`}
              >
                {isDone ? <Check className="size-4" strokeWidth={3} aria-hidden="true" /> : index + 1}
              </span>
              <span className={`h-1 flex-1 rounded ${index === stages.length - 1 ? 'invisible' : index < currentIndex ? 'bg-brand-600' : 'bg-slate-200'}`} />
            </div>
            <span className={`mt-2 text-[0.6875rem] leading-tight font-semibold sm:text-xs ${isCurrent ? 'text-slate-900' : 'text-slate-500'}`}>
              {stage.label}
            </span>
          </li>
        )
      })}
    </ol>
  )
}

function RoutePoint({ label, stop, time }: { label: string; stop: StopInfo; time: string | null }) {
  return (
    <div className="min-w-0">
      <p className="text-xs font-semibold text-slate-500">{label}</p>
      <p className="truncate text-lg font-extrabold text-slate-900">{stop.cityName}</p>
      <p className="truncate text-sm text-slate-600">
        {stop.stationName} · {stop.districtName}
      </p>
      {time ? <p className="mt-0.5 text-xs font-semibold text-slate-500">{time}</p> : null}
    </div>
  )
}

/** Summary of a shipment: status, progress, route and the declared vs. measured size. */
function TrackingSummary({ tracking }: { tracking: TrackingResult }) {
  const { cargo } = tracking
  const isMeasured = cargo.actualKg !== null && cargo.actualDesi !== null
  const isCancelled = tracking.status === 'Cancelled'
  const isInsured = tracking.insurance.length > 0

  return (
    <section className="card animate-fade-in overflow-hidden p-0 sm:p-0" aria-labelledby="tracking-status">
      <div className={`p-4 sm:p-6 ${isCancelled ? 'bg-red-50' : 'bg-gradient-to-br from-brand-50 to-white'}`}>
        <div className="flex flex-wrap items-start justify-between gap-3">
          <div>
            <p className="text-xs font-semibold tracking-wide text-slate-500">
              Takip no: <span className="font-bold text-slate-700">{tracking.trackingNumber}</span>
            </p>
            <h2
              id="tracking-status"
              className={`mt-1 flex items-center gap-2 text-2xl font-extrabold ${isCancelled ? 'text-red-700' : 'text-brand-900'}`}
            >
              {isCancelled ? <Ban className="size-6" aria-hidden="true" /> : null}
              {tracking.statusText}
            </h2>
          </div>
          <div className="flex flex-wrap gap-2">
            {isInsured ? (
              <span className="badge bg-emerald-50 text-emerald-700 ring-1 ring-emerald-200">
                <ShieldCheck className="size-3.5" aria-hidden="true" />
                Sigortalı
              </span>
            ) : null}
            <span className="badge bg-white text-slate-700 ring-1 ring-slate-200">
              <Bus className="size-3.5 text-brand-600" aria-hidden="true" />
              {tracking.companyName}
            </span>
          </div>
        </div>
        {isCancelled ? null : <StageProgress status={tracking.status} />}
      </div>

      <div className="grid gap-6 border-t border-slate-100 p-4 sm:p-6 md:grid-cols-2">
        <div className="grid grid-cols-[minmax(0,1fr)_auto_minmax(0,1fr)] items-start gap-3">
          <RoutePoint label="Çıkış" stop={tracking.from} time={tracking.from.departureAt ? `Kalkış ${formatTime(tracking.from.departureAt)}` : null} />
          <span className="mt-7 h-0.5 w-8 rounded bg-slate-300 sm:w-12" aria-hidden="true" />
          <RoutePoint label="Varış" stop={tracking.to} time={null} />
        </div>

        <div className="flex items-center gap-3 rounded-2xl bg-slate-50 p-4">
          <span className="flex size-10 shrink-0 items-center justify-center rounded-xl bg-white text-brand-700 shadow-card">
            <Clock className="size-5" aria-hidden="true" />
          </span>
          <div>
            <p className="text-xs font-semibold text-slate-500">Tahmini varış</p>
            <p className="font-bold text-slate-900">{formatDateTime(tracking.estimatedArrivalAt)}</p>
          </div>
        </div>
      </div>

      <dl className="grid gap-px border-t border-slate-100 bg-slate-100 text-sm sm:grid-cols-2">
        <div className="bg-white p-4 sm:px-6">
          <dt className="flex items-center gap-1.5 text-xs font-semibold text-slate-500">
            <PackageSearch className="size-3.5" aria-hidden="true" />
            Beyan edilen
          </dt>
          <dd className="mt-1 font-bold text-slate-900">
            {formatNumber(cargo.declaredKg)} kg · {formatNumber(cargo.declaredDesi)} desi
          </dd>
        </div>
        <div className="bg-white p-4 sm:px-6">
          <dt className="flex items-center gap-1.5 text-xs font-semibold text-slate-500">
            <Ruler className="size-3.5" aria-hidden="true" />
            Ölçülen
          </dt>
          <dd className={`mt-1 font-bold ${isMeasured ? 'text-slate-900' : 'text-slate-400'}`}>
            {isMeasured
              ? `${formatNumber(cargo.actualKg ?? 0)} kg · ${formatNumber(cargo.actualDesi ?? 0)} desi`
              : 'Teslimde ölçülecek'}
          </dd>
        </div>
        {isInsured ? (
          <div className="bg-white p-4 sm:col-span-2 sm:px-6">
            <dt className="flex items-center gap-1.5 text-xs font-semibold text-slate-500">
              <ShieldCheck className="size-3.5" aria-hidden="true" />
              Sigorta
            </dt>
            <dd className="mt-1 font-bold text-slate-900">
              {tracking.insurance.map((line) => line.name).join(', ')}
            </dd>
          </div>
        ) : null}
        {cargo.priceDifference !== null && cargo.priceDifference !== 0 ? (
          <div className={`p-4 sm:col-span-2 sm:px-6 ${cargo.priceDifference > 0 ? 'bg-amber-50' : 'bg-emerald-50'}`}>
            <dt className="text-xs font-semibold text-slate-600">
              {cargo.priceDifference > 0 ? 'Tahsil edilen fiyat farkı' : 'Kartınıza iade edilen fiyat farkı'}
            </dt>
            {/* ASSUMPTION: positive = extra charge, negative = refund; amounts are in TRY. */}
            <dd className="mt-1 text-lg font-extrabold text-slate-900">
              {formatPrice(Math.abs(cargo.priceDifference), 'TRY')}
            </dd>
            <dd className="text-xs text-slate-600">
              {cargo.priceDifference > 0
                ? 'Ölçüm beyanınızdan yüksek çıktığı için aradaki fark tahsil edildi.'
                : 'Ölçüm beyanınızdan düşük çıktığı için aradaki fark iade edildi.'}
            </dd>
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
    <div className="container-page max-w-4xl py-8 sm:py-12">
      <PageHeader title="Gönderi Sorgula" eyebrow="Takip">
        Takip numaranızı girerek gönderinizin hangi durakta olduğunu görün.
      </PageHeader>

      {/* key: re-mounts the uncontrolled input when the tracking number in the URL changes. */}
      <form
        key={trackingNumber ?? ''}
        onSubmit={handleSubmit}
        className="card flex flex-col gap-3 p-3 sm:flex-row sm:items-end sm:p-4"
      >
        <div className="flex-1">
          <label htmlFor="trackingNumber" className="sr-only">
            Takip numarası
          </label>
          <input
            id="trackingNumber"
            name="trackingNumber"
            className="field-input min-h-13 font-bold tracking-wider uppercase placeholder:font-normal placeholder:tracking-normal placeholder:normal-case"
            defaultValue={trackingNumber ?? ''}
            placeholder="Takip numaranızı yazın, örn. OBK2611280001"
            autoComplete="off"
            autoCapitalize="characters"
            required
          />
        </div>
        <button type="submit" className="btn btn-accent btn-lg">
          <Search className="size-5" aria-hidden="true" />
          Sorgula
        </button>
      </form>

      {trackingNumber ? (
        <div className="mt-6 space-y-6">
          {tracking.isPending ? (
            <StatusMessage variant="loading" title="Gönderi sorgulanıyor…" />
          ) : tracking.isError ? (
            isNotFound(tracking.error) ? (
              <StatusMessage variant="empty" icon={PackageSearch} title="Gönderi bulunamadı">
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
              <section className="card animate-fade-in">
                <h2 className="section-title mb-5">Gönderi hareketleri</h2>
                <TrackingTimeline events={tracking.data.events} />
              </section>
            </>
          )}
        </div>
      ) : (
        <p className="mt-4 text-center text-sm text-slate-500">
          Takip numaranız sipariş onay e-postanızda ve onay sayfasında yer alır.
        </p>
      )}
    </div>
  )
}
