import { ArrowRight, Bus, ChevronDown, Clock, Package } from 'lucide-react'
import { Link } from 'react-router'
import type { StopInfo, TripSearchResult } from '../api/types'
import { buildCheckoutQuery, type CheckoutState } from '../lib/checkout'
import {
  dayDifference,
  formatDateTime,
  formatDuration,
  formatNumber,
  formatPrice,
  formatTime,
} from '../lib/format'
import { paths } from '../lib/paths'
import CompanyAvatar from './CompanyAvatar'

interface TripCardProps {
  trip: TripSearchResult
  /** The cargo size the user searched with; carried over to the payment step. */
  kg: number
  desi: number
}

function StopEnd({
  label,
  time,
  stop,
  align,
  dayOffset = 0,
}: {
  label: string
  time: string
  stop: StopInfo
  align: 'start' | 'end'
  /** Days after the departure day; shown as "+1" next to the time. */
  dayOffset?: number
}) {
  return (
    <div className={`min-w-0 ${align === 'end' ? 'text-right' : ''}`}>
      <p className="sr-only">{label}</p>
      <p className="text-2xl font-extrabold text-slate-900 tabular-nums">
        {time}
        {dayOffset > 0 ? (
          <sup className="ml-0.5 text-xs font-bold text-accent-600" title="Ertesi gün">
            +{dayOffset}
            <span className="sr-only"> gün</span>
          </sup>
        ) : null}
      </p>
      <p className="truncate text-sm font-semibold text-slate-700">{stop.cityName}</p>
      <p className="truncate text-xs text-slate-500">
        {stop.stationName} · {stop.districtName}
      </p>
    </div>
  )
}

/** One search result, laid out like a bus ticket row: company, times, duration, price, action. */
export default function TripCard({ trip, kg, desi }: TripCardProps) {
  const checkoutState: CheckoutState = { trip, kg, desi }
  const stops = [...trip.stops].sort((a, b) => a.sequence - b.sequence)

  return (
    <article className="overflow-hidden rounded-2xl border border-slate-200/80 bg-white shadow-card transition-shadow duration-200 hover:shadow-raised">
      <div className="grid gap-4 p-4 sm:p-5 md:grid-cols-[minmax(0,1fr)_13rem] md:gap-6">
        <div className="min-w-0">
          <header className="flex items-center gap-3">
            <CompanyAvatar name={trip.company.name} />
            <div className="min-w-0">
              <h2 className="truncate font-bold text-slate-900">{trip.company.name}</h2>
              <p className="flex items-center gap-1 truncate text-xs text-slate-500">
                <Bus className="size-3.5 shrink-0" aria-hidden="true" />
                {trip.bus.brand} {trip.bus.model}
              </p>
            </div>
          </header>

          <div className="mt-4 grid grid-cols-[minmax(0,1fr)_auto_minmax(0,1fr)] items-center gap-3 lg:grid-cols-[minmax(0,11rem)_minmax(0,1fr)_minmax(0,11rem)]">
            <StopEnd label="Kalkış" time={formatTime(trip.fromStop.departureAt)} stop={trip.fromStop} align="start" />

            <div className="flex w-20 flex-col items-center sm:w-28 lg:w-full lg:px-2">
              <span className="inline-flex items-center gap-1 text-xs font-semibold whitespace-nowrap text-slate-500">
                <Clock className="size-3.5" aria-hidden="true" />
                <span className="sr-only">Süre:</span>
                {formatDuration(trip.durationMinutes)}
              </span>
              <span className="relative mt-1.5 block h-0.5 w-full rounded bg-slate-200" aria-hidden="true">
                <span className="absolute top-1/2 left-0 size-2 -translate-y-1/2 rounded-full bg-brand-600" />
                <span className="absolute top-1/2 right-0 size-2 -translate-y-1/2 rounded-full border-2 border-brand-600 bg-white" />
              </span>
              {stops.length > 2 ? (
                <span className="mt-1 text-[0.6875rem] font-medium whitespace-nowrap text-slate-400">
                  {stops.length - 2} ara durak
                </span>
              ) : null}
            </div>

            <StopEnd
              label="Tahmini varış"
              time={formatTime(trip.toStop.arrivalAt)}
              stop={trip.toStop}
              align="end"
              dayOffset={dayDifference(trip.fromStop.departureAt, trip.toStop.arrivalAt)}
            />
          </div>
        </div>

        <div className="flex items-center justify-between gap-4 border-t border-dashed border-slate-200 pt-4 md:flex-col md:items-stretch md:justify-center md:border-t-0 md:border-l md:pt-0 md:pl-6">
          <p className="md:text-right">
            <span className="block text-2xl font-extrabold text-slate-900 tabular-nums">
              {formatPrice(trip.price, trip.currency)}
            </span>
            <span className="block text-xs text-slate-500">
              {formatNumber(kg)} kg · {formatNumber(desi)} desi için
            </span>
          </p>
          <Link
            to={{ pathname: paths.payment, search: `?${buildCheckoutQuery(checkoutState)}` }}
            state={checkoutState}
            className="btn btn-accent min-h-12 px-5 md:w-full"
            aria-label={`${trip.company.name}, ${formatTime(trip.fromStop.departureAt)} seferini seç`}
          >
            Seç
            <ArrowRight className="size-4" aria-hidden="true" />
          </Link>
        </div>
      </div>

      <details className="group border-t border-slate-100 bg-slate-50/70 text-sm">
        <summary className="focus-ring flex min-h-11 list-none flex-wrap items-center justify-between gap-x-4 gap-y-1 px-4 py-2 sm:px-5 [&::-webkit-details-marker]:hidden">
          <span className="inline-flex items-center gap-1.5 font-semibold text-brand-700">
            Sefer detayı ve duraklar
            <ChevronDown className="size-4 transition-transform duration-200 group-open:rotate-180" aria-hidden="true" />
          </span>
          <span className="inline-flex items-center gap-1.5 text-xs text-slate-600">
            <Package className="size-3.5 text-emerald-600" aria-hidden="true" />
            Uygun kapasite:{' '}
            <strong className="font-semibold text-slate-800">
              {formatNumber(trip.availableKg)} kg · {formatNumber(trip.availableDesi)} desi
            </strong>
          </span>
        </summary>

        <ol className="mx-4 mb-4 ml-6 border-l-2 border-slate-200 sm:mx-5 sm:ml-7">
          {stops.map((stop) => {
            const isBoarding = stop.stopId === trip.fromStop.stopId
            const isDropOff = stop.stopId === trip.toStop.stopId
            const isOnRoute =
              stop.sequence >= trip.fromStop.sequence && stop.sequence <= trip.toStop.sequence
            return (
              <li key={stop.stopId} className={`relative py-2 pl-5 ${isOnRoute ? '' : 'opacity-50'}`}>
                <span
                  aria-hidden="true"
                  className={`absolute top-3.5 -left-[7px] size-3 rounded-full ring-4 ring-slate-50 ${
                    isBoarding || isDropOff ? 'bg-brand-600' : 'bg-slate-300'
                  }`}
                />
                <p className="flex flex-wrap items-baseline gap-x-2">
                  <span className="font-bold text-slate-900 tabular-nums">
                    {formatTime(stop.departureAt ?? stop.arrivalAt)}
                  </span>
                  <span className="font-medium text-slate-800">{stop.stationName}</span>
                  <span className="text-slate-500">
                    {stop.districtName}, {stop.cityName}
                  </span>
                  {isBoarding ? <span className="badge bg-brand-100 text-brand-800">Teslim noktası</span> : null}
                  {isDropOff ? <span className="badge bg-accent-100 text-accent-700">Varış noktası</span> : null}
                </p>
                {isDropOff ? (
                  <p className="text-xs text-slate-500">Tahmini varış: {formatDateTime(stop.arrivalAt)}</p>
                ) : null}
              </li>
            )
          })}
        </ol>
      </details>
    </article>
  )
}
