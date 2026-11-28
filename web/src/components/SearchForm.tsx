import { useState, type FormEvent } from 'react'
import { useNavigate } from 'react-router'
import { useCities } from '../api/queries'
import type { TripSearchParams } from '../api/types'
import { getErrorMessage } from '../lib/errors'
import { todayIsoDate } from '../lib/format'
import { paths } from '../lib/paths'
import { buildTripSearchQuery } from '../lib/tripSearch'

interface SearchFormProps {
  /** Pre-fills the form, e.g. when the user comes back from the results to change the search. */
  initial?: Partial<TripSearchParams>
}

/**
 * Trip search form. On submit it only navigates to /seferler with the search in the
 * query string; the results page owns the actual API call.
 */
export default function SearchForm({ initial }: SearchFormProps) {
  const navigate = useNavigate()
  const cities = useCities()
  const today = todayIsoDate()

  // Kept as strings because they mirror the raw input values.
  const [fromCityId, setFromCityId] = useState(initial?.fromCityId?.toString() ?? '')
  const [toCityId, setToCityId] = useState(initial?.toCityId?.toString() ?? '')
  const [date, setDate] = useState(initial?.date ?? today)
  const [kg, setKg] = useState(initial?.kg?.toString() ?? '')
  const [desi, setDesi] = useState(initial?.desi?.toString() ?? '')
  const [formError, setFormError] = useState<string | null>(null)

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    // Required/min checks are handled by native validation; only cross-field rules live here.
    if (fromCityId === toCityId) {
      setFormError('Çıkış ve varış şehri aynı olamaz.')
      return
    }
    setFormError(null)

    const params: TripSearchParams = {
      fromCityId: Number(fromCityId),
      toCityId: Number(toCityId),
      date,
      kg: Number(kg),
      desi: Number(desi),
    }
    navigate(`${paths.trips}?${buildTripSearchQuery(params)}`)
  }

  const cityPlaceholder = cities.isPending ? 'Şehirler yükleniyor…' : 'Şehir seçin'
  const cityOptions = cities.data?.map((city) => (
    <option key={city.id} value={city.id}>
      {city.name}
    </option>
  ))

  return (
    <form onSubmit={handleSubmit} className="card grid gap-4 sm:grid-cols-2 lg:grid-cols-6">
      <div className="lg:col-span-2">
        <label htmlFor="search-from" className="field-label">
          Nereden
        </label>
        <select
          id="search-from"
          className="field-input"
          required
          disabled={!cities.data}
          value={fromCityId}
          onChange={(event) => setFromCityId(event.target.value)}
        >
          <option value="">{cityPlaceholder}</option>
          {cityOptions}
        </select>
      </div>

      <div className="lg:col-span-2">
        <label htmlFor="search-to" className="field-label">
          Nereye
        </label>
        <select
          id="search-to"
          className="field-input"
          required
          disabled={!cities.data}
          value={toCityId}
          onChange={(event) => setToCityId(event.target.value)}
        >
          <option value="">{cityPlaceholder}</option>
          {cityOptions}
        </select>
      </div>

      <div className="sm:col-span-2">
        <label htmlFor="search-date" className="field-label">
          Tarih
        </label>
        <input
          id="search-date"
          type="date"
          className="field-input"
          required
          min={today}
          value={date}
          onChange={(event) => setDate(event.target.value)}
        />
      </div>

      <div className="lg:col-span-2">
        <label htmlFor="search-kg" className="field-label">
          Ağırlık (kg)
        </label>
        <input
          id="search-kg"
          type="number"
          inputMode="decimal"
          className="field-input"
          required
          min={0.1}
          step="any"
          placeholder="Örn. 5"
          value={kg}
          onChange={(event) => setKg(event.target.value)}
        />
      </div>

      <div className="lg:col-span-2">
        <label htmlFor="search-desi" className="field-label">
          Hacim (desi)
        </label>
        <input
          id="search-desi"
          type="number"
          inputMode="decimal"
          className="field-input"
          required
          min={0.1}
          step="any"
          placeholder="Örn. 12"
          aria-describedby="search-desi-hint"
          value={desi}
          onChange={(event) => setDesi(event.target.value)}
        />
        <p id="search-desi-hint" className="mt-1 text-xs text-slate-500">
          Desi = en × boy × yükseklik (cm) ÷ 3000
        </p>
      </div>

      <div className="flex items-start sm:col-span-2 lg:pt-6">
        <button type="submit" className="btn btn-primary w-full" disabled={!cities.data}>
          Sefer Ara
        </button>
      </div>

      {formError ? (
        <p role="alert" className="text-sm text-red-700 sm:col-span-2 lg:col-span-6">
          {formError}
        </p>
      ) : null}

      {cities.isError ? (
        <p role="alert" className="text-sm text-red-700 sm:col-span-2 lg:col-span-6">
          Şehir listesi yüklenemedi. {getErrorMessage(cities.error)}{' '}
          <button type="button" className="link" onClick={() => cities.refetch()}>
            Tekrar dene
          </button>
        </p>
      ) : null}
    </form>
  )
}
