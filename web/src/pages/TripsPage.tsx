import { Link, useSearchParams } from 'react-router'
import { useCities, useTripSearch } from '../api/queries'
import PageHeader from '../components/PageHeader'
import StatusMessage from '../components/StatusMessage'
import TripCard from '../components/TripCard'
import { useDocumentMeta } from '../hooks/useDocumentMeta'
import { getErrorMessage } from '../lib/errors'
import { formatDate, formatNumber } from '../lib/format'
import { paths } from '../lib/paths'
import { parseTripSearchParams } from '../lib/tripSearch'

export default function TripsPage() {
  useDocumentMeta(
    'Seferler',
    'Aramanıza uygun otobüs seferleri: firma, duraklar, tahmini varış saati, uygun kapasite ve fiyat.',
  )
  const [searchParams] = useSearchParams()
  // null when the query string is incomplete or invalid; the search hook then stays idle.
  const params = parseTripSearchParams(searchParams)
  const cities = useCities()
  const search = useTripSearch(params)

  if (!params) {
    return (
      <>
        <PageHeader title="Seferler" />
        <StatusMessage
          variant="empty"
          title="Arama bilgileri eksik veya hatalı"
          action={
            <Link to={paths.home} className="btn btn-primary">
              Sefer ara
            </Link>
          }
        >
          Seferleri görmek için çıkış ve varış şehri, tarih ve kargo ölçülerini girin.
        </StatusMessage>
      </>
    )
  }

  const cityName = (id: number) => cities.data?.find((city) => city.id === id)?.name
  const fromName = cityName(params.fromCityId)
  const toName = cityName(params.toCityId)

  return (
    <>
      <PageHeader title={fromName && toName ? `${fromName} → ${toName} seferleri` : 'Seferler'}>
        {formatDate(params.date)} · {formatNumber(params.kg)} kg · {formatNumber(params.desi)} desi
        {' · '}
        <Link to={`${paths.home}?${searchParams.toString()}`} className="link">
          Aramayı değiştir
        </Link>
      </PageHeader>

      {search.isPending ? (
        <StatusMessage variant="loading" title="Seferler aranıyor…" />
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
      ) : search.data.length === 0 ? (
        <StatusMessage
          variant="empty"
          title="Bu arama için uygun sefer bulunamadı"
          action={
            <Link to={`${paths.home}?${searchParams.toString()}`} className="btn btn-primary">
              Aramayı değiştir
            </Link>
          }
        >
          Farklı bir tarih deneyebilir veya kargo ölçülerini güncelleyebilirsiniz.
        </StatusMessage>
      ) : (
        <ul className="space-y-4">
          {search.data.map((trip) => (
            <li key={`${trip.tripId}-${trip.fromStop.stopId}-${trip.toStop.stopId}`}>
              <TripCard trip={trip} kg={params.kg} desi={params.desi} />
            </li>
          ))}
        </ul>
      )}
    </>
  )
}
