import { useQuery } from '@tanstack/react-query'
import type { ReactNode } from 'react'
import { Link, useParams } from 'react-router'
import { ApiError, api, getErrorMessage } from '../api/client'
import type { ShipmentDetail } from '../api/types'
import { Permissions } from '../auth/permissions'
import { useAuth } from '../auth/useAuth'
import { Badge } from '../components/Badge'
import { ErrorNotice } from '../components/ErrorNotice'
import { PageHeader } from '../components/PageHeader'
import { SectionCard } from '../components/SectionCard'
import { ShipmentMeasureForm } from '../components/ShipmentMeasureForm'
import { ShipmentStatusActions } from '../components/ShipmentStatusActions'
import { StatusBadge } from '../components/StatusBadge'
import { formatDateTime, formatDateTimeLong, formatMoney, formatSignedMoney } from '../lib/format'
import {
  formatMeasurement,
  paymentStatusBadgeClass,
  paymentStatusLabel,
  paymentTypeBadgeClass,
  paymentTypeLabel,
  priceDifferenceClass,
  priceDifferenceLabel,
} from '../lib/shipments'

const BACK_LINK = (
  <Link to="/kargolar" className="text-sm font-medium text-brand-700 hover:underline">
    ← Kargo Hareketleri
  </Link>
)

/** Turkish labels of the confirmation e-mail outcomes; unknown values fall back to a dash. */
const EMAIL_STATUS_LABELS: Record<string, string> = {
  sent: 'Gönderildi',
  failed: 'Gönderilemedi',
  notAttempted: 'Gönderilmedi',
}

/** Route params are strings; only positive integers address an order. */
function parseOrderId(raw: string | undefined): number | null {
  if (!raw || !/^\d+$/.test(raw)) return null
  const value = Number(raw)
  return Number.isSafeInteger(value) && value > 0 ? value : null
}

function InfoRow({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div className="flex flex-wrap items-baseline justify-between gap-x-4 gap-y-1 py-2">
      <dt className="text-sm text-slate-500">{label}</dt>
      <dd className="text-right text-sm font-medium text-slate-900">{children}</dd>
    </div>
  )
}

function ShipmentNotFound() {
  return (
    <>
      <PageHeader title="Kargo detayı" />
      <div className="card p-8 text-center">
        <p className="text-lg font-semibold text-slate-900">Kayıt bulunamadı</p>
        <p className="mt-1 text-sm text-slate-600">Bu kargo kaydı bulunamadı veya görüntüleme yetkiniz yok.</p>
        <Link to="/kargolar" className="mt-4 inline-block text-sm font-medium text-brand-700 hover:underline">
          ← Kargo Hareketleri
        </Link>
      </div>
    </>
  )
}

function ShipmentHeader({ detail }: { detail: ShipmentDetail }) {
  const shipment = detail.shipment

  return (
    <div className="mb-6">
      <Link to="/kargolar" className="text-sm font-medium text-brand-700 hover:underline">
        ← Kargo Hareketleri
      </Link>
      <div className="mt-3 flex flex-wrap items-center gap-3">
        <h1 className="font-mono text-2xl font-semibold tracking-tight text-slate-900">
          {shipment.trackingNumber}
        </h1>
        <StatusBadge status={shipment.status} label={shipment.statusText} />
        {shipment.isInsured && (
          <Badge className="bg-emerald-50 text-emerald-700 ring-emerald-200">Sigortalı</Badge>
        )}
      </div>
      <p className="mt-1 text-sm text-slate-500">
        {shipment.companyName} · {shipment.fromCity} → {shipment.toCity}
      </p>
    </div>
  )
}

export function ShipmentDetailPage() {
  const { orderId: orderIdParam } = useParams()
  const orderId = parseOrderId(orderIdParam)
  const { hasPermission } = useAuth()

  const shipmentQuery = useQuery({
    queryKey: ['admin', 'shipment', orderId],
    queryFn: ({ signal }) => api.get<ShipmentDetail>(`/api/admin/shipments/${orderId}`, { signal }),
    enabled: orderId !== null,
  })

  if (orderId === null) return <ShipmentNotFound />

  if (shipmentQuery.isPending) {
    return (
      <>
        <PageHeader title="Kargo detayı" actions={BACK_LINK} />
        <div className="card p-6 text-sm text-slate-600">
          Kargo yükleniyor…
        </div>
      </>
    )
  }

  if (shipmentQuery.isError) {
    if (shipmentQuery.error instanceof ApiError && shipmentQuery.error.status === 404) {
      return <ShipmentNotFound />
    }

    return (
      <>
        <PageHeader title="Kargo detayı" actions={BACK_LINK} />
        <ErrorNotice message={getErrorMessage(shipmentQuery.error)} onRetry={() => void shipmentQuery.refetch()} />
      </>
    )
  }

  const detail = shipmentQuery.data
  const shipment = detail.shipment
  const events = [...detail.events].sort((a, b) => Date.parse(a.occurredAt) - Date.parse(b.occurredAt))

  return (
    <>
      <ShipmentHeader detail={detail} />

      <div className="space-y-6">
        {/* Status actions are limited to staff who may also record measurements. */}
        {hasPermission(Permissions.ShipmentsMeasure) && (
          <ShipmentStatusActions orderId={orderId} status={shipment.status} />
        )}

        <div className="grid gap-6 lg:grid-cols-2">
          <SectionCard title="Güzergâh ve sefer">
            <dl className="divide-y divide-slate-100">
              <InfoRow label="Firma">{shipment.companyName}</InfoRow>
              <InfoRow label="Güzergâh">
                {shipment.fromCity} → {shipment.toCity}
              </InfoRow>
              <InfoRow label="Sefer kalkışı">{formatDateTimeLong(shipment.tripDepartureAt)}</InfoRow>
              <InfoRow label="Kayıt zamanı">{formatDateTimeLong(shipment.createdAt)}</InfoRow>
              {detail.description && <InfoRow label="Açıklama">{detail.description}</InfoRow>}
            </dl>
          </SectionCard>

          <SectionCard title="İletişim">
            <div className="grid gap-5 sm:grid-cols-2">
              <div>
                <h3 className="text-xs font-semibold tracking-wide text-slate-500 uppercase">Gönderici</h3>
                <p className="mt-1 font-medium text-slate-900">{shipment.senderName}</p>
                <a href={`tel:${detail.senderPhone}`} className="mt-1 block text-sm text-brand-700 hover:underline">
                  {detail.senderPhone}
                </a>
                <a
                  href={`mailto:${detail.senderEmail}`}
                  className="block text-sm break-all text-brand-700 hover:underline"
                >
                  {detail.senderEmail}
                </a>
              </div>
              <div>
                <h3 className="text-xs font-semibold tracking-wide text-slate-500 uppercase">Alıcı</h3>
                <p className="mt-1 font-medium text-slate-900">{shipment.receiverName}</p>
                <a
                  href={`tel:${detail.receiverPhone}`}
                  className="mt-1 block text-sm text-brand-700 hover:underline"
                >
                  {detail.receiverPhone}
                </a>
              </div>
            </div>
            <dl className="mt-4 divide-y divide-slate-100 border-t border-slate-100 pt-2">
              <InfoRow label="Alıcı e-postası">
                {detail.receiverEmail === null ? (
                  <span className="font-normal text-slate-500">Verilmedi</span>
                ) : (
                  <a href={`mailto:${detail.receiverEmail}`} className="break-all text-brand-700 hover:underline">
                    {detail.receiverEmail}
                  </a>
                )}
              </InfoRow>
              <InfoRow label="Onay e-postası">
                {detail.emailStatus === 'failed' ? (
                  <Badge className="bg-red-50 text-red-800 ring-red-200">Gönderilemedi</Badge>
                ) : (
                  EMAIL_STATUS_LABELS[detail.emailStatus] ?? '—'
                )}
              </InfoRow>
            </dl>
          </SectionCard>

          <SectionCard title="Kargo ve fiyat">
            <dl className="divide-y divide-slate-100">
              <InfoRow label="Beyan edilen">{formatMeasurement(shipment.declaredKg, shipment.declaredDesi)}</InfoRow>
              <InfoRow label="Gerçek ölçüm">
                {shipment.actualKg === null && shipment.actualDesi === null ? (
                  <span className="font-normal text-slate-500">Henüz ölçülmedi</span>
                ) : (
                  formatMeasurement(shipment.actualKg, shipment.actualDesi)
                )}
              </InfoRow>
              <InfoRow label="Sigorta">
                {detail.insurance.length === 0 ? (
                  <span className="font-normal text-slate-500">Yok</span>
                ) : (
                  <ul className="space-y-0.5">
                    {detail.insurance.map((line) => (
                      <li key={line.code}>
                        {line.name}
                        <span className="ml-2 text-xs font-normal text-slate-500">{formatMoney(line.fee)}</span>
                      </li>
                    ))}
                  </ul>
                )}
              </InfoRow>
              <InfoRow label="Toplam tutar">{formatMoney(shipment.totalPrice)}</InfoRow>
              <InfoRow label="Fiyat farkı">
                {shipment.priceDifference === null ? (
                  <span className="font-normal text-slate-500">—</span>
                ) : (
                  <span className={priceDifferenceClass(shipment.priceDifference)}>
                    {formatSignedMoney(shipment.priceDifference)}
                    <span className="ml-2 text-xs font-normal text-slate-500">
                      {priceDifferenceLabel(shipment.priceDifference)}
                    </span>
                  </span>
                )}
              </InfoRow>
            </dl>
          </SectionCard>

          <SectionCard title="Ödemeler">
            {detail.payments.length === 0 ? (
              <p className="text-sm text-slate-500">Ödeme kaydı yok.</p>
            ) : (
              <div className="overflow-x-auto">
                <table className="min-w-full divide-y divide-slate-200 text-sm">
                  <thead className="text-left text-xs font-semibold tracking-wide text-slate-500 uppercase">
                    <tr>
                      <th scope="col" className="pr-3 pb-2">
                        Tür
                      </th>
                      <th scope="col" className="pr-3 pb-2">
                        Tutar
                      </th>
                      <th scope="col" className="pr-3 pb-2">
                        Durum
                      </th>
                      <th scope="col" className="pb-2">
                        Tarih
                      </th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-slate-100">
                    {detail.payments.map((payment, index) => (
                      <tr key={`${payment.type}-${payment.createdAt}-${index}`}>
                        <td className="py-2 pr-3">
                          <Badge className={paymentTypeBadgeClass(payment.type)}>{paymentTypeLabel(payment.type)}</Badge>
                        </td>
                        <td className="py-2 pr-3 font-medium whitespace-nowrap text-slate-900">
                          {formatMoney(payment.amount)}
                        </td>
                        <td className="py-2 pr-3">
                          <Badge className={paymentStatusBadgeClass(payment.status)}>
                            {paymentStatusLabel(payment.status)}
                          </Badge>
                        </td>
                        <td className="py-2 whitespace-nowrap text-slate-600">
                          {formatDateTime(payment.createdAt)}
                          {payment.cardLast4 && (
                            <span className="ml-2 text-xs text-slate-400">•••• {payment.cardLast4}</span>
                          )}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </SectionCard>
        </div>

        <SectionCard title="Hareketler" description="En eskiden en yeniye">
          {events.length === 0 ? (
            <p className="text-sm text-slate-500">Henüz hareket kaydı yok.</p>
          ) : (
            <ol className="relative ml-1 space-y-5 border-l border-slate-200 pl-5">
              {events.map((event, index) => {
                const location = [
                  event.stationName,
                  [event.districtName, event.cityName].filter(Boolean).join(' / '),
                ]
                  .filter(Boolean)
                  .join(' · ')

                return (
                  <li key={`${event.type}-${event.occurredAt}-${index}`} className="relative">
                    <span
                      aria-hidden="true"
                      className="absolute top-1.5 -left-[26px] size-2.5 rounded-full bg-brand-500 ring-4 ring-white"
                    />
                    <div className="flex flex-wrap items-baseline justify-between gap-2">
                      <p className="font-medium text-slate-900">{event.title}</p>
                      <time dateTime={event.occurredAt} className="text-xs text-slate-500">
                        {formatDateTime(event.occurredAt)}
                      </time>
                    </div>
                    {event.description && <p className="mt-1 text-sm text-slate-600">{event.description}</p>}
                    {location && <p className="mt-1 text-xs text-slate-500">{location}</p>}
                  </li>
                )
              })}
            </ol>
          )}
        </SectionCard>

        {/* Rendered only for users who may enter measurements; others never see this section. */}
        {hasPermission(Permissions.ShipmentsMeasure) && (
          <ShipmentMeasureForm
            orderId={orderId}
            declaredKg={shipment.declaredKg}
            declaredDesi={shipment.declaredDesi}
            status={shipment.status}
          />
        )}
      </div>
    </>
  )
}
