import { useSearchParams } from 'react-router'
import type { TripSearchParams } from '../api/types'
import SearchForm from '../components/SearchForm'
import { useDocumentMeta } from '../hooks/useDocumentMeta'

const steps = [
  {
    title: '1. Sefer arayın',
    body: 'Çıkış ve varış şehrini, tarihi ve kargonuzun ölçülerini girin.',
  },
  {
    title: '2. Otobüsünüzü seçin',
    body: 'Uygun seferleri karşılaştırın, size uyanı seçip ödemeyi tamamlayın.',
  },
  {
    title: '3. Teslim edin, takip edin',
    body: 'Kargonuzu kalkış durağına bırakın, takip numaranızla yolculuğunu izleyin.',
  },
]

/** Lenient read of the query string so "Aramayı değiştir" on the results page can pre-fill the form. */
function readInitialSearch(search: URLSearchParams): Partial<TripSearchParams> {
  const number = (key: string) => {
    const value = Number(search.get(key))
    return Number.isFinite(value) && value > 0 ? value : undefined
  }
  return {
    fromCityId: number('fromCityId'),
    toCityId: number('toCityId'),
    date: search.get('date') ?? undefined,
    kg: number('kg'),
    desi: number('desi'),
  }
}

export default function HomePage() {
  useDocumentMeta(
    'Otobüsle şehirler arası kargo gönderimi',
    'ObiKargo ile kargonuzu şehirler arası otobüs seferlerinin boş bagaj kapasitesinde gönderin. Sefer arayın, otobüsünüzü seçin, gönderinizi takip edin.',
  )
  const [searchParams] = useSearchParams()

  return (
    <>
      <section className="mb-6 sm:mb-8">
        <h1 className="text-3xl font-bold tracking-tight text-slate-900 sm:text-4xl">
          Kargonuz otobüsle yola çıksın
        </h1>
        <p className="mt-2 max-w-2xl text-slate-600">
          Şehirler arası otobüs seferlerinin boş bagaj kapasitesini kullanın; kargonuz uygun
          fiyatla, bildiğiniz bir seferle yola çıksın.
        </p>
      </section>

      <SearchForm initial={readInitialSearch(searchParams)} />

      {/* TODO: placeholder section; replace with the real landing content. */}
      <section aria-labelledby="how-it-works" className="mt-10">
        <h2 id="how-it-works" className="text-xl font-semibold text-slate-900">
          Nasıl çalışır?
        </h2>
        <ol className="mt-4 grid gap-4 sm:grid-cols-3">
          {steps.map((step) => (
            <li key={step.title} className="card">
              <h3 className="font-semibold text-slate-900">{step.title}</h3>
              <p className="mt-1 text-sm text-slate-600">{step.body}</p>
            </li>
          ))}
        </ol>
      </section>
    </>
  )
}
