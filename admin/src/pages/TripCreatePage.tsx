import { useMutation, useQuery } from '@tanstack/react-query'
import { ArrowDown, ArrowLeft, ArrowUp, Plus, Route, Trash2 } from 'lucide-react'
import { useMemo, useState, type FormEvent } from 'react'
import { Link, Navigate, useNavigate } from 'react-router'
import { api, getErrorMessage } from '../api/client'
import type { Bus, CreateTripRequest, RouteTemplate, Station, TripDetail } from '../api/types'
import { Permissions } from '../auth/permissions'
import { useAuth } from '../auth/useAuth'
import { CompanySelect } from '../components/CompanySelect'
import { PageHeader } from '../components/PageHeader'
import { SectionCard } from '../components/SectionCard'
import { Field } from '../components/ui/Field'
import { mutationErrorMessage } from '../lib/errors'
import { formatDuration, formatTime, todayIso } from '../lib/format'

interface StopRow {
  key: number
  stationId: string
  km: string
  /** Driving minutes from the previous stop's departure to this stop's arrival. */
  travel: string
  /** Waiting minutes at an intermediate stop. */
  dwell: string
}

let nextKey = 1
const newRow = (partial: Partial<StopRow> = {}): StopRow => ({
  key: nextKey++,
  stationId: '',
  km: '',
  travel: '60',
  dwell: '10',
  ...partial,
})

function rowsFromTemplate(template: RouteTemplate): StopRow[] {
  return template.stops.map((stop, index) =>
    newRow({
      stationId: String(stop.stationId),
      km: String(stop.distanceFromStartKm),
      travel: index === 0 ? '0' : String(stop.minutesFromStart - template.stops[index - 1].minutesFromStart),
      dwell: String(template.dwellMinutes),
    }),
  )
}

interface PlannedStop {
  stationId: number
  arrivalAt: string | null
  departureAt: string | null
  km: number
}

/** Turns the form rows into UTC stop times. Returns null while a number is missing. */
function plan(date: string, time: string, rows: StopRow[]): PlannedStop[] | null {
  if (!date || !time || rows.length < 2) return null
  let cursor = new Date(`${date}T${time}:00+03:00`).getTime()
  if (Number.isNaN(cursor)) return null
  const result: PlannedStop[] = []
  for (let i = 0; i < rows.length; i++) {
    const row = rows[i]
    const isFirst = i === 0
    const isLast = i === rows.length - 1
    const km = isFirst ? 0 : Number(row.km)
    const travel = Number(row.travel)
    const dwell = Number(row.dwell)
    if (!row.stationId || (!isFirst && (!Number.isFinite(km) || row.km === '' || !Number.isFinite(travel) || travel <= 0))) return null
    if (!isFirst && !isLast && (!Number.isFinite(dwell) || dwell < 0)) return null

    let arrivalAt: string | null = null
    if (!isFirst) {
      cursor += travel * 60_000
      arrivalAt = new Date(cursor).toISOString()
    }
    let departureAt: string | null = null
    if (!isLast) {
      if (!isFirst) cursor += dwell * 60_000
      departureAt = new Date(cursor).toISOString()
    }
    result.push({ stationId: Number(row.stationId), arrivalAt, departureAt, km })
  }
  return result
}

export function TripCreatePage() {
  const { user, hasPermission } = useAuth()
  const navigate = useNavigate()
  const isSiteAdmin = user?.isSiteAdmin === true
  // Users without trips.manage are sent back to the list below; their lookups would only get 403s.
  const canManage = hasPermission(Permissions.TripsManage)

  const [companyId, setCompanyId] = useState('')
  const [busId, setBusId] = useState('')
  const [templateKey, setTemplateKey] = useState('')
  const [date, setDate] = useState(() => todayIso(1))
  const [time, setTime] = useState('09:00')
  const [rows, setRows] = useState<StopRow[]>(() => [newRow({ km: '0', travel: '0' }), newRow()])

  const busesQuery = useQuery({
    queryKey: ['admin', 'buses', isSiteAdmin ? companyId : 'own'],
    queryFn: ({ signal }) => api.get<Bus[]>('/api/admin/buses', { query: { companyId }, signal }),
    enabled: canManage && (!isSiteAdmin || companyId !== ''),
  })
  const templatesQuery = useQuery({
    queryKey: ['admin', 'route-templates'],
    queryFn: ({ signal }) => api.get<RouteTemplate[]>('/api/admin/trips/route-templates', { signal }),
    staleTime: Infinity,
    enabled: canManage,
  })
  const stationsQuery = useQuery({
    queryKey: ['public', 'stations'],
    queryFn: ({ signal }) => api.get<Station[]>('/api/public/stations', { signal, auth: false }),
    staleTime: Infinity,
  })

  const stationsByCity = useMemo(() => {
    const groups = new Map<string, Station[]>()
    for (const station of stationsQuery.data ?? []) {
      groups.set(station.cityName, [...(groups.get(station.cityName) ?? []), station])
    }
    return [...groups.entries()]
  }, [stationsQuery.data])
  const stationName = (id: string) => stationsQuery.data?.find((s) => String(s.id) === id)

  const planned = plan(date, time, rows)

  const createMutation = useMutation({
    mutationFn: (body: CreateTripRequest) => api.post<TripDetail>('/api/admin/trips', body),
    onSuccess: (detail) => navigate(`/seferler/${detail.trip.id}`, { replace: true }),
  })

  if (!canManage) return <Navigate to="/seferler" replace />

  function updateRow(key: number, patch: Partial<StopRow>) {
    setRows((current) => current.map((row) => (row.key === key ? { ...row, ...patch } : row)))
  }

  function moveRow(index: number, delta: number) {
    setRows((current) => {
      const next = [...current]
      const [moved] = next.splice(index, 1)
      next.splice(index + delta, 0, moved)
      return next
    })
  }

  function applyTemplate(key: string) {
    setTemplateKey(key)
    const template = templatesQuery.data?.find((t) => t.key === key)
    if (template) setRows(rowsFromTemplate(template))
  }

  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!planned || !busId) return
    createMutation.mutate({
      companyId: isSiteAdmin && companyId ? Number(companyId) : null,
      busId: Number(busId),
      stops: planned.map((stop) => ({
        stationId: stop.stationId,
        arrivalAt: stop.arrivalAt,
        departureAt: stop.departureAt,
        distanceFromStartKm: stop.km,
      })),
    })
  }

  const activeBuses = (busesQuery.data ?? []).filter((bus) => bus.isActive)
  const first = planned?.[0]
  const last = planned?.[planned.length - 1]

  return (
    <>
      <PageHeader
        eyebrow={
          <Link to="/seferler" className="inline-flex items-center gap-1 font-medium text-slate-500 hover:text-slate-800">
            <ArrowLeft className="size-3.5" aria-hidden="true" /> Seferler
          </Link>
        }
        title="Yeni sefer"
        description="Hazır bir güzergâhla başlayın ya da durakları tek tek ekleyin. Saatler Türkiye saatidir."
      />

      <form onSubmit={submit} className="grid gap-6 xl:grid-cols-3">
        <div className="space-y-6 xl:col-span-2">
          <SectionCard title="Sefer bilgileri">
            <div className="grid gap-4 sm:grid-cols-2">
              {isSiteAdmin && (
                <Field label="Firma" htmlFor="company">
                  <CompanySelect
                    id="company"
                    value={companyId}
                    required
                    emptyLabel="Firma seçin"
                    onChange={(value) => {
                      setCompanyId(value)
                      setBusId('')
                    }}
                  />
                </Field>
              )}
              <Field
                label="Otobüs"
                htmlFor="bus"
                hint={busesQuery.isSuccess && activeBuses.length === 0 ? 'Bu firmanın aktif otobüsü yok.' : undefined}
                error={busesQuery.isError ? getErrorMessage(busesQuery.error) : null}
              >
                <select
                  id="bus"
                  required
                  value={busId}
                  onChange={(event) => setBusId(event.target.value)}
                  disabled={isSiteAdmin && !companyId}
                  className="field-input"
                >
                  <option value="">{isSiteAdmin && !companyId ? 'Önce firma seçin' : 'Otobüs seçin'}</option>
                  {activeBuses.map((bus) => (
                    <option key={bus.id} value={bus.id}>
                      {bus.plateNumber} · {bus.model.brand} {bus.model.model} ({bus.model.seatCount} koltuk)
                    </option>
                  ))}
                </select>
              </Field>
              <Field label="Hazır güzergâh" htmlFor="template" hint="Seçince duraklar, mesafeler ve süreler doldurulur.">
                <select id="template" value={templateKey} onChange={(event) => applyTemplate(event.target.value)} className="field-input">
                  <option value="">Güzergâh seçin (isteğe bağlı)</option>
                  {(templatesQuery.data ?? []).map((template) => (
                    <option key={template.key} value={template.key}>
                      {template.name} · {template.stops.length} durak
                    </option>
                  ))}
                </select>
              </Field>
              <div className="grid grid-cols-2 gap-3">
                <Field label="Kalkış günü" htmlFor="date">
                  <input id="date" type="date" required min={todayIso()} value={date} onChange={(e) => setDate(e.target.value)} className="field-input" />
                </Field>
                <Field label="Kalkış saati" htmlFor="time">
                  <input id="time" type="time" required value={time} onChange={(e) => setTime(e.target.value)} className="field-input" />
                </Field>
              </div>
            </div>
          </SectionCard>

          <SectionCard
            title="Duraklar"
            description="Süre, bir önceki duraktan kalkıştan bu durağa varışa kadar geçen sürüdür."
            actions={
              <button type="button" className="btn btn-secondary btn-sm" onClick={() => setRows((r) => [...r, newRow()])}>
                <Plus className="size-3.5" aria-hidden="true" /> Durak ekle
              </button>
            }
          >
            <ol className="space-y-3">
              {rows.map((row, index) => {
                const isFirst = index === 0
                const isLast = index === rows.length - 1
                return (
                  <li key={row.key} className="rounded-xl border border-slate-200 bg-slate-50/50 p-3">
                    <div className="flex flex-wrap items-end gap-3">
                      <span className="tabular mb-2 flex size-6 items-center justify-center rounded-full bg-brand-700 text-xs font-semibold text-white">
                        {index + 1}
                      </span>
                      <Field label="Durak" htmlFor={`station-${row.key}`} className="min-w-52 flex-1">
                        <select
                          id={`station-${row.key}`}
                          required
                          value={row.stationId}
                          onChange={(event) => updateRow(row.key, { stationId: event.target.value })}
                          className="field-input"
                        >
                          <option value="">{stationsQuery.isPending ? 'Duraklar yükleniyor…' : 'Durak seçin'}</option>
                          {stationsByCity.map(([city, stations]) => (
                            <optgroup key={city} label={city}>
                              {stations.map((station) => (
                                <option key={station.id} value={station.id}>
                                  {station.name} ({station.districtName})
                                </option>
                              ))}
                            </optgroup>
                          ))}
                        </select>
                      </Field>
                      {!isFirst && (
                        <>
                          <Field label="Mesafe (km)" htmlFor={`km-${row.key}`} className="w-24">
                            <input
                              id={`km-${row.key}`}
                              type="number"
                              min={1}
                              max={5000}
                              required
                              value={row.km}
                              onChange={(e) => updateRow(row.key, { km: e.target.value })}
                              className="field-input tabular"
                            />
                          </Field>
                          <Field label="Süre (dk)" htmlFor={`travel-${row.key}`} className="w-24">
                            <input
                              id={`travel-${row.key}`}
                              type="number"
                              min={1}
                              required
                              value={row.travel}
                              onChange={(e) => updateRow(row.key, { travel: e.target.value })}
                              className="field-input tabular"
                            />
                          </Field>
                        </>
                      )}
                      {!isFirst && !isLast && (
                        <Field label="Mola (dk)" htmlFor={`dwell-${row.key}`} className="w-20">
                          <input
                            id={`dwell-${row.key}`}
                            type="number"
                            min={0}
                            required
                            value={row.dwell}
                            onChange={(e) => updateRow(row.key, { dwell: e.target.value })}
                            className="field-input tabular"
                          />
                        </Field>
                      )}
                      <div className="mb-0.5 ml-auto flex gap-1">
                        <button type="button" aria-label="Yukarı taşı" disabled={isFirst} onClick={() => moveRow(index, -1)} className="btn btn-ghost btn-sm px-2">
                          <ArrowUp className="size-3.5" aria-hidden="true" />
                        </button>
                        <button type="button" aria-label="Aşağı taşı" disabled={isLast} onClick={() => moveRow(index, 1)} className="btn btn-ghost btn-sm px-2">
                          <ArrowDown className="size-3.5" aria-hidden="true" />
                        </button>
                        <button
                          type="button"
                          aria-label="Durağı sil"
                          disabled={rows.length <= 2}
                          onClick={() => setRows((r) => r.filter((x) => x.key !== row.key))}
                          className="btn btn-ghost btn-sm px-2 text-red-600 hover:bg-red-50 hover:text-red-700"
                        >
                          <Trash2 className="size-3.5" aria-hidden="true" />
                        </button>
                      </div>
                    </div>
                  </li>
                )
              })}
            </ol>
          </SectionCard>
        </div>

        <div className="xl:sticky xl:top-24 xl:self-start">
          <SectionCard title="Önizleme">
            {planned && first?.departureAt && last?.arrivalAt ? (
              <>
                <div className="mb-4 rounded-xl bg-brand-50 p-4 ring-1 ring-brand-100">
                  <p className="text-xs font-semibold tracking-wide text-brand-800 uppercase">Toplam</p>
                  <p className="tabular mt-1 text-lg font-semibold text-slate-900">
                    {formatTime(first.departureAt)} → {formatTime(last.arrivalAt)}
                  </p>
                  <p className="tabular text-sm text-slate-600">
                    {formatDuration(first.departureAt, last.arrivalAt)} · {last.km} km
                  </p>
                </div>
                <ol className="space-y-2 text-sm">
                  {planned.map((stop, index) => {
                    const station = stationName(String(stop.stationId))
                    return (
                      <li key={rows[index].key} className="flex items-baseline justify-between gap-3">
                        <span className="min-w-0 truncate text-slate-700">
                          {station ? `${station.cityName} · ${station.name}` : `${index + 1}. durak`}
                        </span>
                        <span className="tabular shrink-0 font-medium text-slate-900">
                          {stop.arrivalAt ? formatTime(stop.arrivalAt) : ''}
                          {stop.arrivalAt && stop.departureAt ? ' – ' : ''}
                          {stop.departureAt ? formatTime(stop.departureAt) : ''}
                        </span>
                      </li>
                    )
                  })}
                </ol>
              </>
            ) : (
              <div className="flex flex-col items-center py-6 text-center text-sm text-slate-500">
                <Route className="mb-2 size-6 text-slate-300" aria-hidden="true" />
                Durakları ve süreleri doldurdukça saatler burada görünür.
              </div>
            )}

            {createMutation.isError && (
              <p role="alert" className="mt-4 rounded-lg bg-red-50 px-3 py-2 text-sm text-red-700">
                {mutationErrorMessage(createMutation.error)}
              </p>
            )}

            <button type="submit" className="btn btn-accent mt-5 w-full" disabled={!planned || !busId || createMutation.isPending}>
              {createMutation.isPending ? 'Oluşturuluyor…' : 'Seferi oluştur'}
            </button>
          </SectionCard>
        </div>
      </form>
    </>
  )
}
