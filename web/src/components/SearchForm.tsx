import { ArrowLeftRight, Box, CalendarDays, MapPin, Navigation, Search, Weight } from 'lucide-react'
import { useState, type FormEvent } from 'react'
import { useNavigate } from 'react-router'
import { useCities } from '../api/queries'
import type { TripSearchParams } from '../api/types'
import { getErrorMessage } from '../lib/errors'
import { addDaysIsoDate, formatWeekday, todayIsoDate } from '../lib/format'
import { paths } from '../lib/paths'
import { buildTripSearchQuery } from '../lib/tripSearch'
import CitySelect from './CitySelect'
import DatePicker from './DatePicker'
import DesiCalculator from './DesiCalculator'

interface SearchFormProps {
  /** Pre-fills the form, e.g. when the user comes back from the results to change the search. */
  initial?: Partial<TripSearchParams>
  /** Called after a valid search was submitted (the results page uses it to close the edit panel). */
  onSearch?: () => void
}

/**
 * Trip search form, laid out like the search boxes of travel sites: tall field boxes with
 * an icon and a small label, a swap button between origin and destination and one-tap
 * "Bugün / Yarın" shortcuts. On submit it only navigates to /seferler with the search in
 * the query string; the results page owns the actual API call.
 */
export default function SearchForm({ initial, onSearch }: SearchFormProps) {
  const navigate = useNavigate()
  const cities = useCities()
  const today = todayIsoDate()
  const tomorrow = addDaysIsoDate(today, 1)

  // Kept as strings because they mirror the raw input values.
  const [fromCityId, setFromCityId] = useState(initial?.fromCityId?.toString() ?? '')
  const [toCityId, setToCityId] = useState(initial?.toCityId?.toString() ?? '')
  const [date, setDate] = useState(initial?.date && initial.date >= today ? initial.date : today)
  const [kg, setKg] = useState(initial?.kg?.toString() ?? '')
  const [desi, setDesi] = useState(initial?.desi?.toString() ?? '')
  const [isCalculatorOpen, setIsCalculatorOpen] = useState(false)
  const [formError, setFormError] = useState<string | null>(null)

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    // Validated here, in submission order, instead of relying on native required/min: the city
    // fields are a custom combobox with no native constraint, so letting the browser's own
    // validation run first (noValidate off) would jump straight to kg/desi and skip the city
    // check whenever they are both still filled in from a previous search.
    if (!fromCityId) {
      setFormError('Çıkış şehrini seçin.')
      document.getElementById('search-from')?.focus()
      return
    }
    if (!toCityId) {
      setFormError('Varış şehrini seçin.')
      document.getElementById('search-to')?.focus()
      return
    }
    if (fromCityId === toCityId) {
      setFormError('Çıkış ve varış şehri aynı olamaz.')
      return
    }
    const kgValue = Number(kg)
    if (!kg || !(kgValue > 0)) {
      setFormError('Geçerli bir ağırlık girin.')
      document.getElementById('search-kg')?.focus()
      return
    }
    const desiValue = Number(desi)
    if (!desi || !(desiValue > 0)) {
      setFormError('Geçerli bir hacim (desi) girin.')
      document.getElementById('search-desi')?.focus()
      return
    }
    setFormError(null)

    const params: TripSearchParams = {
      fromCityId: Number(fromCityId),
      toCityId: Number(toCityId),
      date,
      kg: kgValue,
      desi: desiValue,
    }
    navigate(`${paths.trips}?${buildTripSearchQuery(params)}`)
    onSearch?.()
  }

  function swapCities() {
    setFromCityId(toCityId)
    setToCityId(fromCityId)
  }

  const cityPlaceholder = cities.isPending ? 'Yükleniyor…' : 'Şehir ara…'
  // Shown first in both city dropdowns, ahead of the rest of the list.
  const priorityCityNames = ['İstanbul', 'Ankara', 'İzmir', 'Bursa', 'Antalya']

  const quickDates = [
    { label: 'Bugün', value: today },
    { label: 'Yarın', value: tomorrow },
  ]

  return (
    <form onSubmit={handleSubmit} className="grid gap-3 lg:grid-cols-12" noValidate>
      {/* Origin / destination with a swap button sitting on the seam between the two boxes. */}
      <div className="relative grid gap-3 sm:grid-cols-2 lg:col-span-8">
        <div className="field-box">
          <MapPin className="field-box-icon" aria-hidden="true" />
          <label htmlFor="search-from" className="field-box-label">
            Nereden
          </label>
          <CitySelect
            id="search-from"
            className="pr-14 sm:pr-8"
            cities={cities.data}
            disabled={!cities.data}
            value={fromCityId}
            onChange={setFromCityId}
            placeholder={cityPlaceholder}
            onSelected={() => document.getElementById('search-to')?.focus()}
            excludeCityId={toCityId}
            priorityNames={priorityCityNames}
          />
        </div>

        <button
          type="button"
          onClick={swapCities}
          disabled={!cities.data}
          aria-label="Çıkış ve varış şehrini değiştir"
          className="icon-btn absolute top-1/2 right-3 z-10 -translate-y-1/2 border border-slate-300 bg-white text-brand-700 shadow-card hover:border-brand-400 hover:bg-brand-50 sm:right-auto sm:left-1/2 sm:-translate-x-1/2"
        >
          <ArrowLeftRight className="size-4.5 rotate-90 sm:rotate-0" aria-hidden="true" />
        </button>

        <div className="field-box">
          {/* Shifted right on wider screens so the swap button on the seam does not cover the icon. */}
          <Navigation className="field-box-icon sm:left-7" aria-hidden="true" />
          <label htmlFor="search-to" className="field-box-label sm:left-15">
            Nereye
          </label>
          <CitySelect
            id="search-to"
            className="pr-14 sm:pr-3 sm:pl-15"
            cities={cities.data}
            disabled={!cities.data}
            value={toCityId}
            onChange={setToCityId}
            placeholder={cityPlaceholder}
            onSelected={() => document.getElementById('search-date')?.focus()}
            excludeCityId={fromCityId}
            priorityNames={priorityCityNames}
          />
        </div>
      </div>

      <div className="field-box lg:col-span-4">
        <CalendarDays className="field-box-icon" aria-hidden="true" />
        <label htmlFor="search-date" className="field-box-label">
          Gönderim tarihi<span className="hidden font-medium text-slate-400 min-[420px]:inline"> · {formatWeekday(date)}</span>
        </label>
        {/* Custom calendar popover; no native <input type="date"> so the look matches the form. */}
        <DatePicker id="search-date" className="pr-32" min={today} value={date} onChange={setDate} />
        <div
          className="absolute top-1/2 right-2.5 flex -translate-y-1/2 gap-1"
          role="group"
          aria-label="Hızlı tarih seçimi"
        >
          {quickDates.map((quick) => (
            <button
              key={quick.label}
              type="button"
              className="chip min-h-9 px-2.5 text-xs font-semibold"
              aria-pressed={date === quick.value}
              onClick={() => setDate(quick.value)}
            >
              {quick.label}
            </button>
          ))}
        </div>
      </div>

      <div className="grid grid-cols-2 gap-3 lg:col-span-8">
        <div>
          <div className="field-box">
            <Weight className="field-box-icon" aria-hidden="true" />
            <label htmlFor="search-kg" className="field-box-label">
              Ağırlık
            </label>
            <input
              id="search-kg"
              type="number"
              inputMode="decimal"
              className="field-box-control pr-10"
              required
              min={0.1}
              step="any"
              placeholder="5"
              value={kg}
              onChange={(event) => setKg(event.target.value)}
            />
            <span className="pointer-events-none absolute top-1/2 right-3.5 -translate-y-1/2 text-sm font-semibold text-slate-400">
              kg
            </span>
          </div>
        </div>

        <div>
          <div className="field-box">
            <Box className="field-box-icon" aria-hidden="true" />
            <label htmlFor="search-desi" className="field-box-label">
              Hacim
            </label>
            <input
              id="search-desi"
              type="number"
              inputMode="decimal"
              className="field-box-control pr-14"
              required
              min={0.1}
              step="any"
              placeholder="12"
              aria-describedby="search-desi-hint"
              value={desi}
              onChange={(event) => setDesi(event.target.value)}
            />
            <span className="pointer-events-none absolute top-1/2 right-3.5 -translate-y-1/2 text-sm font-semibold text-slate-400">
              desi
            </span>
          </div>
          <button
            type="button"
            id="search-desi-hint"
            className="mt-2 inline-flex min-h-8 items-center rounded text-xs font-semibold text-brand-700 underline decoration-brand-300 underline-offset-2 hover:text-brand-800 focus-ring"
            aria-expanded={isCalculatorOpen}
            aria-controls="desi-calculator"
            onClick={() => setIsCalculatorOpen((open) => !open)}
          >
            {isCalculatorOpen ? 'Hesaplayıcıyı kapat' : 'Desi nedir? Hesapla'}
          </button>
        </div>
      </div>

      <div className="lg:col-span-4">
        <button
          type="submit"
          className="btn btn-accent btn-lg h-15 w-full text-lg"
          disabled={!cities.data}
        >
          <Search className="size-5" aria-hidden="true" />
          Sefer Ara
        </button>
      </div>

      {isCalculatorOpen ? (
        <div id="desi-calculator" className="lg:col-span-12">
          <DesiCalculator
            onApply={(value) => {
              setDesi(String(value))
              setIsCalculatorOpen(false)
            }}
          />
        </div>
      ) : null}

      {formError ? (
        <p role="alert" className="text-sm font-medium text-red-700 lg:col-span-12">
          {formError}
        </p>
      ) : null}

      {cities.isError ? (
        <p role="alert" className="text-sm text-red-700 lg:col-span-12">
          Şehir listesi yüklenemedi. {getErrorMessage(cities.error)}{' '}
          <button type="button" className="link" onClick={() => cities.refetch()}>
            Tekrar dene
          </button>
        </p>
      ) : null}
    </form>
  )
}
