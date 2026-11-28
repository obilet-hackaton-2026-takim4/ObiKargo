import { Link } from 'react-router'
import type { StopInfo, TripSearchResult } from '../api/types'
import type { CheckoutState } from '../lib/checkout'
import { formatDateTime, formatDuration, formatNumber, formatPrice, formatTime } from '../lib/format'
import { paths } from '../lib/paths'

interface TripCardProps {
  trip: TripSearchResult
  /** The cargo size the user searched with; carried over to the payment step. */
  kg: number
  desi: number
}

function StopLabel({ stop }: { stop: StopInfo }) {
  return (
    <>
      <span className="font-medium text-slate-900">{stop.stationName}</span>
      <span className="text-slate-500">
        {' '}
        · {stop.districtName}, {stop.cityName}
      </span>
    </>
  )
}

/** One search result. Placeholder design: all the data is here, the styling is up for grabs. */
export default function TripCard({ trip, kg, desi }: TripCardProps) {
  const checkoutState: CheckoutState = { trip, kg, desi }
  const stops = [...trip.stops].sort((a, b) => a.sequence - b.sequence)

  return (
    <article className="card">
      <header className="flex flex-wrap items-baseline justify-between gap-x-4 gap-y-1">
        <h2 className="text-lg font-semibold text-slate-900">{trip.company.name}</h2>
        <p className="text-sm text-slate-500">
          {trip.bus.brand} {trip.bus.model}
        </p>
      </header>

      <dl className="mt-4 grid gap-4 sm:grid-cols-3">
        <div>
          <dt className="text-xs font-medium tracking-wide text-slate-500 uppercase">Kalkış</dt>
          <dd className="mt-1 text-sm">
            <span className="block text-xl font-bold text-slate-900">
              {formatTime(trip.fromStop.departureAt)}
            </span>
            <StopLabel stop={trip.fromStop} />
          </dd>
        </div>
        <div>
          <dt className="text-xs font-medium tracking-wide text-slate-500 uppercase">
            Tahmini varış
          </dt>
          <dd className="mt-1 text-sm">
            <span className="block text-xl font-bold text-slate-900">
              {formatTime(trip.toStop.arrivalAt)}
            </span>
            <StopLabel stop={trip.toStop} />
            <span className="block text-slate-500">{formatDateTime(trip.toStop.arrivalAt)}</span>
          </dd>
        </div>
        <div>
          <dt className="text-xs font-medium tracking-wide text-slate-500 uppercase">Süre</dt>
          <dd className="mt-1 text-sm text-slate-700">
            {formatDuration(trip.durationMinutes)}
            <span className="block text-slate-500">
              Uygun kapasite: {formatNumber(trip.availableKg)} kg ·{' '}
              {formatNumber(trip.availableDesi)} desi
            </span>
          </dd>
        </div>
      </dl>

      <details className="mt-4 text-sm">
        <summary className="inline-flex min-h-11 cursor-pointer items-center font-medium text-brand-700">
          Duraklar ({stops.length})
        </summary>
        <ol className="mt-1 space-y-2 border-l-2 border-slate-200 pl-4">
          {stops.map((stop) => {
            const isOnRoute =
              stop.sequence >= trip.fromStop.sequence && stop.sequence <= trip.toStop.sequence
            return (
              <li key={stop.stopId} className={isOnRoute ? '' : 'opacity-50'}>
                <span className="font-semibold tabular-nums">
                  {formatTime(stop.departureAt ?? stop.arrivalAt)}
                </span>{' '}
                <StopLabel stop={stop} />
              </li>
            )
          })}
        </ol>
      </details>

      <footer className="mt-4 flex flex-wrap items-center justify-between gap-3 border-t border-slate-100 pt-4">
        <p>
          <span className="text-2xl font-bold text-slate-900">
            {formatPrice(trip.price, trip.currency)}
          </span>
          <span className="block text-xs text-slate-500">
            {formatNumber(kg)} kg · {formatNumber(desi)} desi için
          </span>
        </p>
        <Link to={paths.payment} state={checkoutState} className="btn btn-primary w-full sm:w-auto">
          Bu seferi seç
        </Link>
      </footer>
    </article>
  )
}
