import type { CreateOrderResponse, StopInfo, TripSearchResult } from '../api/types'

/**
 * Data handed from one step of the purchase flow to the next via React Router
 * location state (stored in history.state, so it survives a page refresh but is
 * absent when the URL is opened directly).
 *
 * The /seferler -> /odeme selection is also mirrored into the /odeme URL by
 * buildCheckoutQuery, so the payment step still has it on a direct visit or a
 * shared link.
 */

/** /seferler -> /odeme */
export interface CheckoutState {
  trip: TripSearchResult
  kg: number
  desi: number
}

/** /odeme -> /siparis/:trackingNumber */
export interface OrderConfirmationState {
  order: CreateOrderResponse
}

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null
}

export function isCheckoutState(value: unknown): value is CheckoutState {
  return (
    isRecord(value) &&
    isRecord(value.trip) &&
    typeof value.trip.tripId === 'number' &&
    typeof value.kg === 'number' &&
    typeof value.desi === 'number'
  )
}

export function isOrderConfirmationState(value: unknown): value is OrderConfirmationState {
  return (
    isRecord(value) && isRecord(value.order) && typeof value.order.trackingNumber === 'string'
  )
}

/**
 * The checkout selection also lives in the /odeme URL
 * (/odeme?tripId=..&kg=..&desi=..&fromStopId=..&...) so it survives opening the
 * page directly or sharing the link. These helpers are the only place that knows
 * the query parameter names.
 */

function numberFrom(search: URLSearchParams, name: string): number | null {
  const raw = search.get(name)
  if (raw === null || raw.trim() === '') return null
  const value = Number(raw)
  return Number.isFinite(value) ? value : null
}

function integerFrom(search: URLSearchParams, name: string): number | null {
  const value = numberFrom(search, name)
  return value !== null && Number.isInteger(value) ? value : null
}

function textFrom(search: URLSearchParams, name: string): string | null {
  const raw = search.get(name)
  return raw === null || raw.trim() === '' ? null : raw
}

const STOP_PREFIXES = ['fromStop', 'toStop'] as const
type StopPrefix = (typeof STOP_PREFIXES)[number]

function appendStop(params: URLSearchParams, prefix: StopPrefix, stop: StopInfo) {
  params.set(`${prefix}Id`, String(stop.stopId))
  params.set(`${prefix}Sequence`, String(stop.sequence))
  params.set(`${prefix}StationName`, stop.stationName)
  params.set(`${prefix}CityName`, stop.cityName)
  params.set(`${prefix}DistrictName`, stop.districtName)
  // arrivalAt/departureAt are null at the ends of the route, so they are optional in the URL.
  if (stop.arrivalAt !== null) params.set(`${prefix}ArrivalAt`, stop.arrivalAt)
  if (stop.departureAt !== null) params.set(`${prefix}DepartureAt`, stop.departureAt)
}

function stopFrom(search: URLSearchParams, prefix: StopPrefix): StopInfo | null {
  const stopId = integerFrom(search, `${prefix}Id`)
  const sequence = integerFrom(search, `${prefix}Sequence`)
  const stationName = textFrom(search, `${prefix}StationName`)
  const cityName = textFrom(search, `${prefix}CityName`)
  const districtName = textFrom(search, `${prefix}DistrictName`)
  if (
    stopId === null ||
    sequence === null ||
    stationName === null ||
    cityName === null ||
    districtName === null
  ) {
    return null
  }
  return {
    stopId,
    sequence,
    stationName,
    cityName,
    districtName,
    arrivalAt: textFrom(search, `${prefix}ArrivalAt`),
    departureAt: textFrom(search, `${prefix}DepartureAt`),
  }
}

/** Query string (without "?") that carries a checkout selection in the /odeme URL. */
export function buildCheckoutQuery(state: CheckoutState): string {
  const { trip, kg, desi } = state
  const params = new URLSearchParams({
    tripId: String(trip.tripId),
    companyId: String(trip.company.id),
    companyName: trip.company.name,
    busBrand: trip.bus.brand,
    busModel: trip.bus.model,
    durationMinutes: String(trip.durationMinutes),
    availableKg: String(trip.availableKg),
    availableDesi: String(trip.availableDesi),
    price: String(trip.price),
    currency: trip.currency,
    kg: String(kg),
    desi: String(desi),
  })
  // `stops` is every stop between the two ends; the payment step never renders it, so it stays out of the URL.
  appendStop(params, 'fromStop', trip.fromStop)
  appendStop(params, 'toStop', trip.toStop)
  return params.toString()
}

/** Returns null when any parameter is missing or invalid. */
export function parseCheckoutQuery(search: URLSearchParams): CheckoutState | null {
  const tripId = integerFrom(search, 'tripId')
  const companyId = integerFrom(search, 'companyId')
  const companyName = textFrom(search, 'companyName')
  const busBrand = textFrom(search, 'busBrand')
  const busModel = textFrom(search, 'busModel')
  const durationMinutes = integerFrom(search, 'durationMinutes')
  const availableKg = numberFrom(search, 'availableKg')
  const availableDesi = numberFrom(search, 'availableDesi')
  const price = numberFrom(search, 'price')
  const currency = textFrom(search, 'currency')
  const kg = numberFrom(search, 'kg')
  const desi = numberFrom(search, 'desi')
  const fromStop = stopFrom(search, 'fromStop')
  const toStop = stopFrom(search, 'toStop')

  if (
    tripId === null ||
    companyId === null ||
    companyName === null ||
    busBrand === null ||
    busModel === null ||
    durationMinutes === null ||
    availableKg === null ||
    availableDesi === null ||
    price === null ||
    currency === null ||
    kg === null ||
    desi === null ||
    fromStop === null ||
    toStop === null
  ) {
    return null
  }

  const trip: TripSearchResult = {
    tripId,
    company: { id: companyId, name: companyName },
    bus: { brand: busBrand, model: busModel },
    fromStop,
    toStop,
    durationMinutes,
    stops: [],
    availableKg,
    availableDesi,
    price,
    currency,
  }
  return { trip, kg, desi }
}
