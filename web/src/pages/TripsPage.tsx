import { ArrowRight, ChevronLeft, ChevronRight, PencilLine, SearchX, X } from 'lucide-react'
import { useMemo, useState } from 'react'
import { Link, useNavigate, useSearchParams } from 'react-router'
import { useCities, useTripSearch } from '../api/queries'
import type { TripSearchResult } from '../api/types'
import SearchForm from '../components/SearchForm'
import StatusMessage from '../components/StatusMessage'
import TripCard from '../components/TripCard'
import { useDocumentMeta } from '../hooks/useDocumentMeta'
import { getErrorMessage } from '../lib/errors'
import { addDaysIsoDate, formatNumber, formatShortDate, todayIsoDate } from '../lib/format'
import { paths } from '../lib/paths'
import { buildTripSearchQuery, parseTripSearchParams } from '../lib/tripSearch'

type SortKey = 'departure' | 'price' | 'duration'

const sortOptions: { key: SortKey; label: string }[] = [
  { key: 'departure', label: 'Erken kalkış' },
  { key: 'price', label: 'En uygun' },
  { key: 'duration', label: 'En kısa süre' },
]

function sortTrips(trips: TripSearchResult[], key: SortKey): TripSearchResult[] {
  const departure = (trip: TripSearchResult) => trip.fromStop.departureAt ?? ''
  return [...trips].sort((a, b) => {
    if (key === 'price') return a.price - b.price
    if (key === 'duration') return a.durationMinutes - b.durationMinutes
    return departure(a).localeCompare(departure(b))
  })
}

function TripCardSkeleton() {
  return (
    <div className="rounded-2xl border border-slate-200/80 bg-white p-5 shadow-card" aria-hidden="true">
      <div className="flex items-center gap-3">
        <div className="skeleton size-11 rounded-xl" />
        <div className="flex-1 space-y-2">
          <div className="skeleton h-4 w-40" />
          <div className="skeleton h-3 w-28" />
        </div>
        <div className="skeleton hidden h-8 w-28 md:block" />
      </div>
      <div className="mt-5 flex items-center justify-between gap-6">
        <div className="skeleton h-10 w-24" />
        <div className="skeleton h-1 flex-1" />
        <div className="skeleton h-10 w-24" />
      </div>
    </div>
  )
}

export default function TripsPage() {
  useDocumentMeta(
    'Seferler',
    'Aramanıza uygun otobüs seferleri: firma, duraklar, tahmini varış saati, uygun kapasite ve fiyat.',
  )
  const navigate = useNavigate()
  const [searchParams] = useSearchParams()
  // null when the query string is incomplete or invalid; the search hook then stays idle.
  const params = parseTripSearchParams(searchParams)
  const cities = useCities()
  const search = useTripSearch(params)
  const [sortKey, setSortKey] = useState<SortKey>('departure')
  const [isEditing, setIsEditing] = useState(false)

  const sortedTrips = useMemo(
    () => (search.data ? sortTrips(search.data, sortKey) : []),
    [search.data, sortKey],
  )

  if (!params) {
    return (
      <div className="container-page py-10">
        <h1 className="sr-only">Seferler</h1>
        <StatusMessage
          variant="empty"
          icon={SearchX}
          title="Arama bilgileri eksik veya hatalı"
          action={
            <Link to={paths.home} className="btn btn-accent">
              Sefer ara
            </Link>
          }
        >
          Seferleri görmek için çıkış ve varış şehri, tarih ve kargo ölçülerini girin.
        </StatusMessage>
      </div>
    )
  }

  const cityName = (id: number) => cities.data?.find((city) => city.id === id)?.name
  const fromName = cityName(params.fromCityId) ?? '…'
  const toName = cityName(params.toCityId) ?? '…'
  const today = todayIsoDate()
  const canGoBack = params.date > today

  function goToDay(offset: number) {
    if (!params) return
    navigate(`${paths.trips}?${buildTripSearchQuery({ ...params, date: addDaysIsoDate(params.date, offset) })}`)
  }

  return (
    <>
      {/* Search summary band, like the compact bar on travel sites' result pages. */}
      <section className="bg-brand-950 text-white">
        <div className="container-page flex flex-col gap-3 py-4 md:flex-row md:items-center md:justify-between">
          <div className="min-w-0">
            <h1 className="text-xl font-extrabold sm:text-2xl">
              <span className="sr-only">
                {fromName} – {toName} seferleri
              </span>
              <span className="flex flex-wrap items-center gap-x-2" aria-hidden="true">
                {fromName}
                <ArrowRight className="size-5 text-accent-400" />
                {toName}
              </span>
            </h1>
            <p className="mt-0.5 text-sm text-brand-100/80">
              {formatNumber(params.kg)} kg · {formatNumber(params.desi)} desi kargo
            </p>
          </div>

          <div className="flex items-center gap-2">
            <div className="flex flex-1 items-center rounded-xl bg-white/10 ring-1 ring-white/15 md:flex-none">
              <button
                type="button"
                className="icon-btn text-white hover:bg-white/10 disabled:opacity-30"
                onClick={() => goToDay(-1)}
                disabled={!canGoBack}
                aria-label="Önceki gün"
              >
                <ChevronLeft className="size-5" aria-hidden="true" />
              </button>
              <p className="flex-1 px-2 text-center text-sm font-semibold whitespace-nowrap md:min-w-36">
                {formatShortDate(params.date)}
              </p>
              <button
                type="button"
                className="icon-btn text-white hover:bg-white/10"
                onClick={() => goToDay(1)}
                aria-label="Sonraki gün"
              >
                <ChevronRight className="size-5" aria-hidden="true" />
              </button>
            </div>
            <button
              type="button"
              className="btn min-h-11 bg-white text-brand-900 hover:bg-brand-50"
              aria-expanded={isEditing}
              aria-controls="edit-search"
              onClick={() => setIsEditing((open) => !open)}
            >
              {isEditing ? (
                <X className="size-4" aria-hidden="true" />
              ) : (
                <PencilLine className="size-4" aria-hidden="true" />
              )}
              <span className="hidden sm:inline">{isEditing ? 'Kapat' : 'Aramayı düzenle'}</span>
              <span className="sm:hidden">{isEditing ? 'Kapat' : 'Düzenle'}</span>
            </button>
          </div>
        </div>
      </section>

      {isEditing ? (
        <div id="edit-search" className="animate-fade-in border-b border-slate-200 bg-white py-5">
          <div className="container-page">
            {/* key: a fresh form for every search, so it always starts from the current values. */}
            <SearchForm key={searchParams.toString()} initial={params} onSearch={() => setIsEditing(false)} />
          </div>
        </div>
      ) : null}

      <div className="container-page py-6 sm:py-8">
        {search.isPending ? (
          <div className="space-y-4" role="status" aria-busy="true">
            <p className="sr-only">Seferler aranıyor…</p>
            {[0, 1, 2].map((index) => (
              <TripCardSkeleton key={index} />
            ))}
          </div>
        ) : search.isError ? (
          <StatusMessage
            variant="error"
            title="Seferler yüklenemedi"
            action={
              <button type="button" className="btn btn-secondary" onClick={() => search.refetch()}>
                Tekrar dene
              </button>
            }
          >
            {getErrorMessage(search.error)}
          </StatusMessage>
        ) : sortedTrips.length === 0 ? (
          <StatusMessage
            variant="empty"
            icon={SearchX}
            title="Bu arama için uygun sefer bulunamadı"
            action={
              <>
                <button type="button" className="btn btn-secondary" onClick={() => goToDay(1)}>
                  Ertesi günü dene
                </button>
                <button type="button" className="btn btn-primary" onClick={() => setIsEditing(true)}>
                  Aramayı düzenle
                </button>
              </>
            }
          >
            Farklı bir tarih deneyebilir ya da kargo ölçülerini küçültebilirsiniz. Büyük gönderileri
            birden fazla sefere bölmek de bir seçenek.
          </StatusMessage>
        ) : (
          <>
            <div className="mb-4 flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
              <p className="text-sm text-slate-600" aria-live="polite">
                <strong className="text-slate-900">{sortedTrips.length} sefer</strong> bulundu
              </p>
              <div
                className="-mx-4 flex gap-2 overflow-x-auto px-4 pb-1 sm:mx-0 sm:px-0 sm:pb-0"
                role="group"
                aria-label="Sıralama"
              >
                {sortOptions.map((option) => (
                  <button
                    key={option.key}
                    type="button"
                    className="chip shrink-0"
                    aria-pressed={sortKey === option.key}
                    onClick={() => setSortKey(option.key)}
                  >
                    {option.label}
                  </button>
                ))}
              </div>
            </div>
            <ul className="space-y-4">
              {sortedTrips.map((trip) => (
                <li key={`${trip.tripId}-${trip.fromStop.stopId}-${trip.toStop.stopId}`} className="animate-fade-in">
                  <TripCard trip={trip} kg={params.kg} desi={params.desi} />
                </li>
              ))}
            </ul>
          </>
        )}
      </div>
    </>
  )
}
