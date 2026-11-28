import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { ArrowLeft, Ban, Bus, Clock, MapPin, Package, Users } from 'lucide-react'
import { useState } from 'react'
import { Link, useParams } from 'react-router'
import { ApiError, api, getErrorMessage } from '../api/client'
import type { TripDetail } from '../api/types'
import { Permissions } from '../auth/permissions'
import { useAuth } from '../auth/useAuth'
import { Badge } from '../components/Badge'
import { ErrorNotice } from '../components/ErrorNotice'
import { PageHeader } from '../components/PageHeader'
import { SectionCard } from '../components/SectionCard'
import { Meter } from '../components/ui/Meter'
import { Modal } from '../components/ui/Modal'
import { SkeletonBlock } from '../components/ui/Skeleton'
import { StatCard } from '../components/ui/StatCard'
import { formatDate, formatDuration, formatNumber, formatTime } from '../lib/format'
import { tripStatusClass, tripStatusLabel } from '../lib/trips'

const BACK = (
  <Link to="/seferler" className="inline-flex items-center gap-1 font-medium text-slate-500 hover:text-slate-800">
    <ArrowLeft className="size-3.5" aria-hidden="true" /> Seferler
  </Link>
)

function parseId(raw: string | undefined): number | null {
  if (!raw || !/^\d+$/.test(raw)) return null
  const value = Number(raw)
  return Number.isSafeInteger(value) && value > 0 ? value : null
}

export function TripDetailPage() {
  const tripId = parseId(useParams().tripId)
  const tripQuery = useQuery({
    queryKey: ['admin', 'trip', tripId],
    queryFn: ({ signal }) => api.get<TripDetail>(`/api/admin/trips/${tripId}`, { signal }),
    enabled: tripId !== null,
    retry: (count, error) => !(error instanceof ApiError && error.status === 404) && count < 2,
  })

  if (tripId === null || (tripQuery.error instanceof ApiError && tripQuery.error.status === 404)) {
    return (
      <>
        <PageHeader title="Sefer bulunamadı" eyebrow={BACK} />
        <div className="card p-8 text-center text-sm text-slate-600">Bu sefer bulunamadı veya görüntüleme yetkiniz yok.</div>
      </>
    )
  }

  if (tripQuery.isError) {
    return (
      <>
        <PageHeader title="Sefer" eyebrow={BACK} />
        <ErrorNotice message={getErrorMessage(tripQuery.error)} onRetry={() => void tripQuery.refetch()} />
      </>
    )
  }

  if (tripQuery.isPending) {
    return (
      <div className="space-y-4">
        <SkeletonBlock className="h-16" />
        <div className="grid gap-4 sm:grid-cols-4">
          {Array.from({ length: 4 }, (_, i) => (
            <SkeletonBlock key={i} className="h-28" />
          ))}
        </div>
        <SkeletonBlock className="h-80" />
      </div>
    )
  }

  return <TripDetailBody detail={tripQuery.data} />
}

function TripDetailBody({ detail }: { detail: TripDetail }) {
  const { hasPermission } = useAuth()
  const queryClient = useQueryClient()
  const [confirming, setConfirming] = useState(false)
  const { trip, stops, segments } = detail

  const cancelMutation = useMutation({
    mutationFn: () => api.post<TripDetail>(`/api/admin/trips/${trip.id}/cancel`),
    onSuccess: async (updated) => {
      queryClient.setQueryData(['admin', 'trip', trip.id], updated)
      setConfirming(false)
      await queryClient.invalidateQueries({ queryKey: ['admin', 'trips'] })
      await queryClient.invalidateQueries({ queryKey: ['admin', 'dashboard'] })
    },
  })

  const canCancel = hasPermission(Permissions.TripsManage) && trip.status === 'Scheduled'
  const totalKm = stops[stops.length - 1]?.distanceFromStartKm ?? 0
  const maxFreeKg = segments.length ? Math.min(...segments.map((s) => s.freeKg)) : 0
  const maxFreeDesi = segments.length ? Math.min(...segments.map((s) => s.freeDesi)) : 0

  return (
    <>
      <PageHeader
        eyebrow={BACK}
        title={trip.route.split(' - ').filter((c, i, a) => i === 0 || a[i - 1] !== c).join(' – ')}
        description={
          <span className="inline-flex flex-wrap items-center gap-2">
            <Badge className={tripStatusClass(trip.status)}>{tripStatusLabel(trip.status)}</Badge>
            <span>
              {formatDate(trip.departureAt)} · {trip.companyName}
            </span>
          </span>
        }
        actions={
          canCancel && (
            <button type="button" onClick={() => setConfirming(true)} className="btn btn-danger-outline">
              <Ban className="size-4" aria-hidden="true" />
              Seferi iptal et
            </button>
          )
        }
      />

      <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
        <StatCard
          label="Kalkış → varış"
          value={`${formatTime(trip.departureAt)} → ${formatTime(trip.arrivalAt)}`}
          icon={Clock}
          hint={`${formatDuration(trip.departureAt, trip.arrivalAt)} · ${formatNumber(totalKm)} km`}
        />
        <StatCard label="Otobüs" value={<span className="font-mono">{trip.busPlate}</span>} icon={Bus} tone="slate" hint={trip.busModel} />
        <StatCard
          label="En yüksek koltuk doluluğu"
          value={`%${trip.seatOccupancyPercent}`}
          icon={Users}
          tone="violet"
          hint={`${trip.stopCount} durak, ${segments.length} bölüm`}
        />
        <StatCard
          label="Tüm yol boyunca boş kargo yeri"
          value={`${formatNumber(maxFreeKg)} kg`}
          icon={Package}
          tone="emerald"
          hint={`${formatNumber(maxFreeDesi)} desi · rezerve ${formatNumber(trip.bookedCargoKg)} kg`}
        />
      </div>

      <div className="mt-6 grid gap-6 xl:grid-cols-5">
        <div className="xl:col-span-2">
          <SectionCard title="Duraklar" description="Saatler Türkiye saatiyle.">
            <ol className="relative">
              {stops.map((stop, index) => {
                const isFirst = index === 0
                const isLast = index === stops.length - 1
                return (
                  <li key={stop.stopId} className="relative flex gap-4 pb-6 last:pb-0">
                    {!isLast && <span className="absolute top-5 left-[9px] h-full w-0.5 bg-slate-200" aria-hidden="true" />}
                    <span
                      className={`relative z-10 mt-0.5 flex size-5 shrink-0 items-center justify-center rounded-full ring-4 ring-white ${
                        isFirst || isLast ? 'bg-brand-600' : 'border-2 border-brand-500 bg-white'
                      }`}
                    >
                      {(isFirst || isLast) && <MapPin className="size-3 text-white" aria-hidden="true" />}
                    </span>
                    <div className="min-w-0 flex-1">
                      <div className="flex flex-wrap items-baseline justify-between gap-x-3">
                        <p className="font-semibold text-slate-900">{stop.stationName}</p>
                        <p className="tabular text-sm font-medium text-slate-700">
                          {isFirst ? formatTime(stop.departureAt) : formatTime(stop.arrivalAt)}
                          {!isFirst && !isLast && (
                            <span className="font-normal text-slate-400"> – {formatTime(stop.departureAt)}</span>
                          )}
                        </p>
                      </div>
                      <p className="text-sm text-slate-500">
                        {stop.cityName} / {stop.districtName} · {formatNumber(stop.distanceFromStartKm)} km
                      </p>
                    </div>
                  </li>
                )
              })}
            </ol>
          </SectionCard>
        </div>

        <div className="xl:col-span-3">
          <SectionCard
            title="Bölüm bazında kapasite"
            description="Kargo, bindiği duraktan indiği durağa kadar her bölümde yer kaplar. Boş yer, yolcu bagajı düşüldükten sonra kalan kısımdır."
            flush
          >
            <div className="overflow-x-auto">
              <table className="table-base">
                <thead>
                  <tr>
                    <th scope="col">Bölüm</th>
                    <th scope="col" className="text-right">
                      Yolcu
                    </th>
                    <th scope="col">Kargo (kg)</th>
                    <th scope="col">Kargo (desi)</th>
                  </tr>
                </thead>
                <tbody>
                  {segments.map((segment) => {
                    const from = stops.find((s) => s.sequence === segment.sequence)
                    const to = stops.find((s) => s.sequence === segment.sequence + 1)
                    const kgTotal = segment.cargoKg + segment.freeKg
                    const desiTotal = segment.cargoDesi + segment.freeDesi
                    return (
                      <tr key={segment.sequence}>
                        <td className="min-w-44">
                          <span className="block font-medium text-slate-900">
                            {from?.cityName ?? '?'} → {to?.cityName ?? '?'}
                          </span>
                          <span className="block text-xs text-slate-500">
                            {from?.stationName} → {to?.stationName}
                          </span>
                        </td>
                        <td className="tabular text-right">{segment.soldSeats}</td>
                        <td className="min-w-40">
                          <Meter percent={kgTotal === 0 ? 100 : (segment.cargoKg / kgTotal) * 100} label="Kargo ağırlık doluluğu" />
                          <span className="tabular mt-1 block text-xs text-slate-500">
                            {formatNumber(segment.cargoKg)} dolu · {formatNumber(segment.freeKg)} boş
                          </span>
                        </td>
                        <td className="min-w-40">
                          <Meter percent={desiTotal === 0 ? 100 : (segment.cargoDesi / desiTotal) * 100} label="Kargo hacim doluluğu" />
                          <span className="tabular mt-1 block text-xs text-slate-500">
                            {formatNumber(segment.cargoDesi)} dolu · {formatNumber(segment.freeDesi)} boş
                          </span>
                        </td>
                      </tr>
                    )
                  })}
                </tbody>
              </table>
            </div>
          </SectionCard>
        </div>
      </div>

      <Modal
        open={confirming}
        onClose={() => !cancelMutation.isPending && setConfirming(false)}
        title="Sefer iptal edilsin mi?"
        description={`${trip.route}, ${formatDate(trip.departureAt)} ${formatTime(trip.departureAt)}`}
        footer={
          <>
            <button type="button" className="btn btn-secondary" onClick={() => setConfirming(false)} disabled={cancelMutation.isPending}>
              Vazgeç
            </button>
            <button type="button" className="btn btn-danger" onClick={() => cancelMutation.mutate()} disabled={cancelMutation.isPending}>
              {cancelMutation.isPending ? 'İptal ediliyor…' : 'Evet, iptal et'}
            </button>
          </>
        }
      >
        <p className="text-sm text-slate-600">
          İptal edilen sefer müşteri aramasında görünmez. Seferde aktif kargo varsa iptal reddedilir; önce gönderileri iptal edin.
        </p>
        {cancelMutation.isError && (
          <p role="alert" className="mt-3 rounded-lg bg-red-50 px-3 py-2 text-sm text-red-700">
            {getErrorMessage(cancelMutation.error)}
          </p>
        )}
      </Modal>
    </>
  )
}
