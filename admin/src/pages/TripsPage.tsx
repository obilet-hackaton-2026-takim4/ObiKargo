import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { ChevronLeft, ChevronRight, Plus, Route } from 'lucide-react'
import { useState } from 'react'
import { Link, useNavigate } from 'react-router'
import { api, getErrorMessage } from '../api/client'
import type { Paged, TripListItem } from '../api/types'
import { Permissions } from '../auth/permissions'
import { useAuth } from '../auth/useAuth'
import { Badge } from '../components/Badge'
import { CompanySelect } from '../components/CompanySelect'
import { ErrorNotice } from '../components/ErrorNotice'
import { PageHeader } from '../components/PageHeader'
import { Pagination } from '../components/Pagination'
import { EmptyState } from '../components/ui/EmptyState'
import { Field } from '../components/ui/Field'
import { Meter } from '../components/ui/Meter'
import { SkeletonRows } from '../components/ui/Skeleton'
import { formatDuration, formatNumber, formatTime, formatWeekdayDay, todayIso } from '../lib/format'
import { tripStatusClass, tripStatusLabel } from '../lib/trips'

const PAGE_SIZE = 25

/** "Mersin - Mersin - Adana" -> "Mersin - Adana": two stops in one city read as one. */
function compactRoute(route: string): string {
  return route
    .split(' - ')
    .filter((city, index, all) => index === 0 || all[index - 1] !== city)
    .join(' – ')
}

function shiftDay(day: string, days: number): string {
  const date = new Date(`${day}T12:00:00Z`)
  date.setUTCDate(date.getUTCDate() + days)
  return date.toISOString().slice(0, 10)
}

export function TripsPage() {
  const { user, hasPermission } = useAuth()
  const navigate = useNavigate()
  const [date, setDate] = useState(() => todayIso())
  const [companyId, setCompanyId] = useState('')
  const [page, setPage] = useState(1)

  const tripsQuery = useQuery({
    queryKey: ['admin', 'trips', date, companyId, page],
    queryFn: ({ signal }) =>
      api.get<Paged<TripListItem>>('/api/admin/trips', {
        query: { date, companyId, page, pageSize: PAGE_SIZE },
        signal,
      }),
    placeholderData: keepPreviousData,
  })

  function changeDate(value: string) {
    setDate(value)
    setPage(1)
  }

  const data = tripsQuery.data
  const columns = 6
  const isToday = date === todayIso()

  return (
    <>
      <PageHeader
        title="Seferler"
        description="Günlük sefer planı, doluluk ve bagajdaki kargo yükü."
        actions={
          hasPermission(Permissions.TripsManage) && (
            <Link to="/seferler/yeni" className="btn btn-primary">
              <Plus className="size-4" aria-hidden="true" />
              Yeni sefer
            </Link>
          )
        }
      />

      <div className="card mb-4 flex flex-wrap items-end gap-4 p-4">
        <Field label="Kalkış günü" htmlFor="trip-date">
          <div className="flex items-center gap-1.5">
            <button type="button" aria-label="Önceki gün" onClick={() => changeDate(shiftDay(date, -1))} className="btn btn-secondary px-2">
              <ChevronLeft className="size-4" aria-hidden="true" />
            </button>
            <input
              id="trip-date"
              type="date"
              value={date}
              onChange={(event) => event.target.value && changeDate(event.target.value)}
              className="field-input w-40"
            />
            <button type="button" aria-label="Sonraki gün" onClick={() => changeDate(shiftDay(date, 1))} className="btn btn-secondary px-2">
              <ChevronRight className="size-4" aria-hidden="true" />
            </button>
            {!isToday && (
              <button type="button" onClick={() => changeDate(todayIso())} className="btn btn-ghost">
                Bugün
              </button>
            )}
          </div>
        </Field>
        {user?.isSiteAdmin && (
          <Field label="Firma" htmlFor="trip-company" className="w-full sm:w-64">
            <CompanySelect
              id="trip-company"
              value={companyId}
              emptyLabel="Tüm firmalar"
              onChange={(value) => {
                setCompanyId(value)
                setPage(1)
              }}
            />
          </Field>
        )}
        <p className="ml-auto self-center text-sm text-slate-500">{formatWeekdayDay(date)}</p>
      </div>

      {tripsQuery.isError ? (
        <ErrorNotice message={getErrorMessage(tripsQuery.error)} onRetry={() => void tripsQuery.refetch()} />
      ) : (
        <div className="card overflow-hidden">
          <div className="overflow-x-auto">
            <table className="table-base">
              <thead>
                <tr>
                  <th scope="col">Kalkış</th>
                  <th scope="col">Güzergâh</th>
                  <th scope="col">{user?.isSiteAdmin ? 'Firma ve otobüs' : 'Otobüs'}</th>
                  <th scope="col">Koltuk doluluğu</th>
                  <th scope="col" className="text-right">
                    Kargo yükü
                  </th>
                  <th scope="col">Durum</th>
                </tr>
              </thead>
              <tbody>
                {tripsQuery.isPending ? (
                  <SkeletonRows columns={columns} />
                ) : !data || data.items.length === 0 ? (
                  <tr>
                    <td colSpan={columns}>
                      <EmptyState
                        icon={Route}
                        title="Bu gün için sefer yok"
                        description="Başka bir gün seçin ya da yeni bir sefer oluşturun."
                      />
                    </td>
                  </tr>
                ) : (
                  data.items.map((trip) => (
                    <tr key={trip.id} className="table-row-link" onClick={() => navigate(`/seferler/${trip.id}`)}>
                      <td className="whitespace-nowrap">
                        <Link
                          to={`/seferler/${trip.id}`}
                          onClick={(event) => event.stopPropagation()}
                          className="tabular text-[15px] font-semibold text-slate-900 hover:text-brand-700"
                        >
                          {formatTime(trip.departureAt)}
                        </Link>
                        <span className="tabular block text-xs text-slate-500">
                          {formatTime(trip.arrivalAt)} varış · {formatDuration(trip.departureAt, trip.arrivalAt)}
                        </span>
                      </td>
                      <td className="max-w-80 min-w-56">
                        <span className="block font-medium text-slate-900">{compactRoute(trip.route)}</span>
                        <span className="block text-xs text-slate-500">{trip.stopCount} durak</span>
                      </td>
                      <td className="whitespace-nowrap">
                        {user?.isSiteAdmin && <span className="block font-medium text-slate-900">{trip.companyName}</span>}
                        <span className="block text-xs text-slate-500">
                          <span className="font-mono font-medium text-slate-700">{trip.busPlate}</span> · {trip.busModel}
                        </span>
                      </td>
                      <td className="w-40">
                        <Meter percent={trip.seatOccupancyPercent} label="Koltuk doluluğu" />
                      </td>
                      <td className="tabular text-right whitespace-nowrap">
                        <span className="block font-medium text-slate-900">{formatNumber(trip.bookedCargoKg)} kg</span>
                        <span className="block text-xs text-slate-500">{formatNumber(trip.bookedCargoDesi)} desi</span>
                      </td>
                      <td>
                        <Badge className={tripStatusClass(trip.status)}>{tripStatusLabel(trip.status)}</Badge>
                      </td>
                    </tr>
                  ))
                )}
              </tbody>
            </table>
          </div>
          {data && data.totalCount > 0 && (
            <div className="border-t border-slate-100 px-4 py-3">
              <Pagination
                page={page}
                pageSize={PAGE_SIZE}
                totalCount={data.totalCount}
                onPageChange={setPage}
                disabled={tripsQuery.isFetching}
              />
            </div>
          )}
        </div>
      )}
    </>
  )
}
