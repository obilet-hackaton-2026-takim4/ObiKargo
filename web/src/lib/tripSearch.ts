import type { TripSearchParams } from '../api/types'

/**
 * The trip search lives in the URL (/seferler?fromCityId=..&toCityId=..&date=..&kg=..&desi=..)
 * so results are shareable and survive a refresh. These helpers are the only place
 * that knows the query parameter names.
 */

const ISO_DATE = /^\d{4}-\d{2}-\d{2}$/

function positiveNumber(raw: string | null): number | null {
  if (raw === null || raw.trim() === '') return null
  const value = Number(raw)
  return Number.isFinite(value) && value > 0 ? value : null
}

function positiveInteger(raw: string | null): number | null {
  const value = positiveNumber(raw)
  return value !== null && Number.isInteger(value) ? value : null
}

/** Returns null when any parameter is missing or invalid. */
export function parseTripSearchParams(search: URLSearchParams): TripSearchParams | null {
  const fromCityId = positiveInteger(search.get('fromCityId'))
  const toCityId = positiveInteger(search.get('toCityId'))
  const date = search.get('date')
  const kg = positiveNumber(search.get('kg'))
  const desi = positiveNumber(search.get('desi'))

  if (fromCityId === null || toCityId === null || kg === null || desi === null) return null
  if (date === null || !ISO_DATE.test(date)) return null
  if (fromCityId === toCityId) return null

  return { fromCityId, toCityId, date, kg, desi }
}

export function buildTripSearchQuery(params: TripSearchParams): string {
  return new URLSearchParams({
    fromCityId: String(params.fromCityId),
    toCityId: String(params.toCityId),
    date: params.date,
    kg: String(params.kg),
    desi: String(params.desi),
  }).toString()
}
