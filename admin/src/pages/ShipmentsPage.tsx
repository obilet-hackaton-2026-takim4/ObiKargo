import { keepPreviousData, useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import { Link, useNavigate, useSearchParams } from 'react-router'
import { api, getErrorMessage } from '../api/client'
import type { Company, Paged, ShipmentListItem } from '../api/types'
import { useAuth } from '../auth/useAuth'
import { Badge } from '../components/Badge'
import { ErrorNotice } from '../components/ErrorNotice'
import { PageHeader } from '../components/PageHeader'
import { Pagination } from '../components/Pagination'
import { StatusBadge } from '../components/StatusBadge'
import { Switch } from '../components/ui/Switch'
import { formatDateTime, formatMoney, formatSignedMoney } from '../lib/format'
import { formatMeasurement, ORDER_STATUS_OPTIONS, priceDifferenceClass } from '../lib/shipments'
import { useDebouncedValue } from '../lib/useDebouncedValue'

const PAGE_SIZE = 20
const COLUMN_COUNT = 10

interface Filters {
  status: string
  date: string
  companyId: string
}

const EMPTY_FILTERS: Filters = { status: '', date: '', companyId: '' }

const fieldClass = 'field-input'

const labelClass = 'field-label'

export function ShipmentsPage() {
  const { user } = useAuth()
  const navigate = useNavigate()
  const isSiteAdmin = user?.isSiteAdmin === true

  // Links from the top bar search (?takip=) and the dashboard (?durum=) open the list pre-filtered.
  const [searchParams] = useSearchParams()
  const [filters, setFilters] = useState<Filters>(() => ({ ...EMPTY_FILTERS, status: searchParams.get('durum') ?? '' }))
  const [page, setPage] = useState(1)
  // Typing a tracking number must not fire a request per key.
  const [trackingInput, setTrackingInput] = useState(() => searchParams.get('takip') ?? '')
  const takipParam = searchParams.get('takip')
  const [lastTakipParam, setLastTakipParam] = useState(takipParam)
  if (takipParam !== lastTakipParam) {
    // A new top bar search while this page is open.
    setLastTakipParam(takipParam)
    setTrackingInput(takipParam ?? '')
    setPage(1)
  }
  const debouncedTracking = useDebouncedValue(trackingInput)
  // On: only orders paid online that the sender never brought to the station, although the bus has left.
  const [notDroppedOff, setNotDroppedOff] = useState(false)

  const companiesQuery = useQuery({
    queryKey: ['admin', 'companies'],
    queryFn: ({ signal }) => api.get<Company[]>('/api/admin/companies', { signal }),
    enabled: isSiteAdmin,
    staleTime: 5 * 60_000,
  })

  const shipmentsQuery = useQuery({
    queryKey: ['admin', 'shipments', filters.status, filters.date, debouncedTracking, filters.companyId, notDroppedOff, page],
    queryFn: ({ signal }) =>
      api.get<Paged<ShipmentListItem>>('/api/admin/shipments', {
        query: {
          status: filters.status,
          date: filters.date,
          trackingNumber: debouncedTracking,
          companyId: filters.companyId,
          notDroppedOff,
          page,
          pageSize: PAGE_SIZE,
        },
        signal,
      }),
    placeholderData: keepPreviousData,
  })

  function updateFilter(key: keyof Filters, value: string) {
    setFilters((current) => ({ ...current, [key]: value }))
    setPage(1)
  }

  function updateTrackingInput(value: string) {
    setTrackingInput(value)
    setPage(1)
  }

  function updateNotDroppedOff(checked: boolean) {
    setNotDroppedOff(checked)
    setPage(1)
  }

  function clearFilters() {
    setFilters(EMPTY_FILTERS)
    setTrackingInput('')
    setNotDroppedOff(false)
    setPage(1)
  }

  const hasFilters =
    Object.values(filters).some((value) => value !== '') || trackingInput !== '' || notDroppedOff
  const data = shipmentsQuery.data

  return (
    <>
      <PageHeader title="Kargo Hareketleri" description="Gönderileri izleyin, gişede ölçüm girin ve teslimleri işaretleyin." />

      <div className="space-y-4">
        <div className="card p-4">
          <div className="mb-3 flex flex-wrap items-center justify-between gap-2">
            <div className="flex items-baseline gap-3">
              <h2 className="text-sm font-semibold text-slate-900">Filtreler</h2>
              {shipmentsQuery.isFetching && !shipmentsQuery.isPending && (
                <span className="text-xs text-slate-500">Güncelleniyor…</span>
              )}
            </div>
            {hasFilters && (
              <button
                type="button"
                onClick={clearFilters}
                className="text-sm font-medium text-brand-700 hover:underline"
              >
                Filtreleri temizle
              </button>
            )}
          </div>

          <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
            <div>
              <label htmlFor="status" className={labelClass}>
                Durum
              </label>
              <select
                id="status"
                value={filters.status}
                onChange={(event) => updateFilter('status', event.target.value)}
                className={fieldClass}
              >
                <option value="">Tüm durumlar</option>
                {ORDER_STATUS_OPTIONS.map((option) => (
                  <option key={option.value} value={option.value}>
                    {option.label}
                  </option>
                ))}
              </select>
            </div>

            <div>
              <label htmlFor="date" className={labelClass}>
                Sefer tarihi
              </label>
              <input
                id="date"
                type="date"
                value={filters.date}
                onChange={(event) => updateFilter('date', event.target.value)}
                className={fieldClass}
              />
            </div>

            <div>
              <label htmlFor="trackingNumber" className={labelClass}>
                Takip numarası
              </label>
              <input
                id="trackingNumber"
                type="search"
                value={trackingInput}
                onChange={(event) => updateTrackingInput(event.target.value)}
                placeholder="OBK…"
                autoComplete="off"
                className={fieldClass}
              />
            </div>

            {isSiteAdmin && (
              <div>
                <label htmlFor="companyId" className={labelClass}>
                  Firma
                </label>
                <select
                  id="companyId"
                  value={filters.companyId}
                  onChange={(event) => updateFilter('companyId', event.target.value)}
                  disabled={companiesQuery.isPending}
                  className={fieldClass}
                >
                  <option value="">
                    {companiesQuery.isPending ? 'Firmalar yükleniyor…' : 'Tüm firmalar'}
                  </option>
                  {(companiesQuery.data ?? []).map((company) => (
                    <option key={company.id} value={company.id}>
                      {company.name}
                    </option>
                  ))}
                </select>
              </div>
            )}
          </div>

          <div className="mt-4">
            <Switch
              label="Gişeye getirilmeyenler"
              checked={notDroppedOff}
              onChange={updateNotDroppedOff}
            />
          </div>
        </div>

        {shipmentsQuery.isError ? (
          <ErrorNotice message={getErrorMessage(shipmentsQuery.error)} onRetry={() => void shipmentsQuery.refetch()} />
        ) : (
          <div className="card overflow-hidden">
            <div className="overflow-x-auto">
              <table className="table-base">
                <thead>
                  <tr>
                    <th scope="col" className="px-4 py-3">
                      Takip no
                    </th>
                    <th scope="col" className="px-4 py-3">
                      Durum
                    </th>
                    <th scope="col" className="px-4 py-3">
                      Firma
                    </th>
                    <th scope="col" className="px-4 py-3">
                      Gönderici → Alıcı
                    </th>
                    <th scope="col" className="px-4 py-3">
                      Nereden → Nereye
                    </th>
                    <th scope="col" className="px-4 py-3">
                      Sefer kalkışı
                    </th>
                    <th scope="col" className="px-4 py-3">
                      Beyan / gerçek
                    </th>
                    <th scope="col" className="px-4 py-3 text-right">
                      Tutar
                    </th>
                    <th scope="col" className="px-4 py-3 text-right">
                      Fark
                    </th>
                    <th scope="col" className="px-4 py-3">
                      Kayıt
                    </th>
                  </tr>
                </thead>
                <tbody>
                  {shipmentsQuery.isPending ? (
                    <tr>
                      <td colSpan={COLUMN_COUNT} className="px-4 py-10 text-center text-slate-500">
                        Kargolar yükleniyor…
                      </td>
                    </tr>
                  ) : !data || data.items.length === 0 ? (
                    <tr>
                      <td colSpan={COLUMN_COUNT} className="px-4 py-10 text-center text-slate-500">
                        Bu filtrelerle eşleşen kargo bulunamadı.
                      </td>
                    </tr>
                  ) : (
                    data.items.map((shipment) => (
                      <tr
                        key={shipment.orderId}
                        onClick={() => navigate(`/kargolar/${shipment.orderId}`)}
                        className="table-row-link"
                      >
                        <td className="px-4 py-3 whitespace-nowrap">
                          <Link
                            to={`/kargolar/${shipment.orderId}`}
                            onClick={(event) => event.stopPropagation()}
                            className="font-mono text-sm font-medium text-brand-700 hover:underline"
                          >
                            {shipment.trackingNumber}
                          </Link>
                        </td>
                        <td className="px-4 py-3 whitespace-nowrap">
                          <span className="flex items-center gap-1.5">
                            <StatusBadge status={shipment.status} label={shipment.statusText} />
                            {shipment.isInsured && (
                              <Badge className="bg-emerald-50 text-emerald-700 ring-emerald-200">Sigortalı</Badge>
                            )}
                          </span>
                        </td>
                        <td className="px-4 py-3 whitespace-nowrap text-slate-700">{shipment.companyName}</td>
                        <td className="px-4 py-3 whitespace-nowrap">
                          <span className="block text-slate-900">{shipment.senderName}</span>
                          <span className="block text-xs text-slate-500">→ {shipment.receiverName}</span>
                        </td>
                        <td className="px-4 py-3 whitespace-nowrap text-slate-700">
                          {shipment.fromCity} → {shipment.toCity}
                        </td>
                        <td className="px-4 py-3 whitespace-nowrap text-slate-700">
                          {formatDateTime(shipment.tripDepartureAt)}
                        </td>
                        <td className="px-4 py-3 whitespace-nowrap">
                          <span className="block text-xs text-slate-500">
                            Beyan: {formatMeasurement(shipment.declaredKg, shipment.declaredDesi)}
                          </span>
                          <span className="block text-xs text-slate-500">
                            Gerçek: {formatMeasurement(shipment.actualKg, shipment.actualDesi)}
                          </span>
                        </td>
                        <td className="px-4 py-3 text-right whitespace-nowrap font-medium text-slate-900">
                          {formatMoney(shipment.totalPrice)}
                        </td>
                        <td
                          className={`px-4 py-3 text-right whitespace-nowrap font-medium ${priceDifferenceClass(
                            shipment.priceDifference,
                          )}`}
                        >
                          {shipment.priceDifference === null ? '—' : formatSignedMoney(shipment.priceDifference)}
                        </td>
                        <td className="px-4 py-3 whitespace-nowrap text-slate-700">
                          {formatDateTime(shipment.createdAt)}
                        </td>
                      </tr>
                    ))
                  )}
                </tbody>
              </table>
            </div>

            {data && (
              <div className="border-t border-slate-100 px-4 py-3">
                <Pagination
                  page={page}
                  pageSize={PAGE_SIZE}
                  totalCount={data.totalCount}
                  onPageChange={setPage}
                  disabled={shipmentsQuery.isFetching}
                />
              </div>
            )}
          </div>
        )}
      </div>
    </>
  )
}
