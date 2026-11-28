import {
  BadgePercent,
  Bus,
  ChevronDown,
  MapPinned,
  PackageCheck,
  PackageSearch,
  Route,
  Search,
  ShieldCheck,
  type LucideIcon,
} from 'lucide-react'
import type { FormEvent } from 'react'
import { useNavigate, useSearchParams } from 'react-router'
import type { TripSearchParams } from '../api/types'
import SearchForm from '../components/SearchForm'
import { useDocumentMeta } from '../hooks/useDocumentMeta'
import { paths } from '../lib/paths'

const benefits: { icon: LucideIcon; title: string; body: string }[] = [
  {
    icon: BadgePercent,
    title: 'Uygun fiyat',
    body: 'Otobüsün zaten yaptığı yolculuğun boş bagaj alanını kullanırsınız; ayrı kurye maliyeti yok.',
  },
  {
    icon: Route,
    title: 'Bildiğiniz sefer',
    body: 'Firma, otobüs, kalkış ve tahmini varış saati baştan belli. Kargonuz hangi otobüste, bilirsiniz.',
  },
  {
    icon: ShieldCheck,
    title: 'Adım adım takip',
    body: 'Takip numaranızla teslimden varışa kadar her durağı ve saati görürsünüz.',
  },
]

const steps: { icon: LucideIcon; title: string; body: string }[] = [
  {
    icon: Search,
    title: 'Sefer arayın',
    body: 'Çıkış ve varış şehrini, tarihi ve kargonuzun ağırlığı ile desisini girin.',
  },
  {
    icon: Bus,
    title: 'Otobüsünüzü seçin',
    body: 'Uygun seferleri saat, süre ve fiyata göre karşılaştırın, ödemeyi tamamlayın.',
  },
  {
    icon: MapPinned,
    title: 'Teslim edin',
    body: 'Kargonuzu kalkıştan önce seçtiğiniz durağa bırakın; ölçümü orada yapılır.',
  },
  {
    icon: PackageCheck,
    title: 'Alıcı teslim alır',
    body: 'Otobüs varış durağına ulaşınca alıcı, kargoyu takip numarasıyla teslim alır.',
  },
]

const faqs = [
  {
    question: 'Desi nedir, nasıl hesaplanır?',
    answer:
      'Desi, paketin kapladığı hacmi gösterir. Paketin eni, boyu ve yüksekliği santimetre cinsinden çarpılıp 3000’e bölünür. Arama formundaki “Desi nedir? Hesapla” bağlantısıyla hesaplayabilirsiniz.',
  },
  {
    question: 'Kargomu nereye ve ne zaman teslim etmeliyim?',
    answer:
      'Seçtiğiniz seferin kalkış durağına, otobüsün kalkış saatinden önce teslim etmelisiniz. Durak adı ve saat, sipariş onayında ve takip sayfasında yazar.',
  },
  {
    question: 'Beyan ettiğim ölçü farklı çıkarsa ne olur?',
    answer:
      'Kargonuz teslim noktasında tartılır ve ölçülür. Gerçek ölçüm beyanınızdan yüksekse aradaki fark tahsil edilir, düşükse fark kartınıza iade edilir.',
  },
  {
    question: 'Alıcı kargoyu nasıl teslim alır?',
    answer:
      'Otobüs varış durağına ulaştığında gönderi “Teslime hazır” olur. Alıcı, kimliği ve takip numarasıyla durağa gidip kargoyu teslim alır.',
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

/** Decorative route lines behind the hero: a dashed bus route between a few dots. */
function HeroPattern() {
  return (
    <svg
      aria-hidden="true"
      className="pointer-events-none absolute inset-0 h-full w-full opacity-[0.18]"
      preserveAspectRatio="xMidYMid slice"
      viewBox="0 0 1200 420"
      fill="none"
    >
      <path
        d="M-20 330 C 180 250, 260 360, 430 280 S 700 120, 880 190 S 1120 300, 1240 120"
        stroke="white"
        strokeWidth="2"
        strokeDasharray="2 10"
        strokeLinecap="round"
      />
      <path
        d="M-40 120 C 140 160, 300 60, 520 110 S 860 260, 1240 230"
        stroke="white"
        strokeWidth="1.5"
        strokeDasharray="1 12"
        strokeLinecap="round"
      />
      {[
        [430, 280],
        [880, 190],
        [520, 110],
        [1080, 240],
      ].map(([cx, cy]) => (
        <circle key={`${cx}-${cy}`} cx={cx} cy={cy} r="5" fill="white" />
      ))}
    </svg>
  )
}

function QuickTracking() {
  const navigate = useNavigate()

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const value = new FormData(event.currentTarget).get('trackingNumber')
    const next = typeof value === 'string' ? value.trim() : ''
    if (next) navigate(paths.tracking(next))
  }

  return (
    <section
      aria-labelledby="quick-tracking"
      className="card flex flex-col gap-5 bg-gradient-to-br from-white to-brand-50/70 md:flex-row md:items-center md:justify-between"
    >
      <div className="flex items-start gap-4">
        <span className="flex size-12 shrink-0 items-center justify-center rounded-2xl bg-brand-700 text-white">
          <PackageSearch className="size-6" aria-hidden="true" />
        </span>
        <div>
          <h2 id="quick-tracking" className="text-lg font-bold text-slate-900">
            Gönderiniz nerede?
          </h2>
          <p className="mt-0.5 text-sm text-slate-600">
            Takip numaranızı girin, kargonuzun hangi durakta olduğunu görün.
          </p>
        </div>
      </div>
      <form onSubmit={handleSubmit} className="flex w-full gap-2 md:max-w-md">
        <label htmlFor="quick-tracking-number" className="sr-only">
          Takip numarası
        </label>
        <input
          id="quick-tracking-number"
          name="trackingNumber"
          className="field-input font-semibold tracking-wide uppercase placeholder:font-normal placeholder:tracking-normal placeholder:normal-case"
          placeholder="Örn. OBK2611280001"
          autoComplete="off"
          autoCapitalize="characters"
          required
        />
        <button type="submit" className="btn btn-primary min-h-12 px-5">
          Sorgula
        </button>
      </form>
    </section>
  )
}

export default function HomePage() {
  useDocumentMeta(
    'Otobüsle şehirler arası kargo gönderimi',
    'ObiKargo ile kargonuzu şehirler arası otobüs seferlerinin boş bagaj kapasitesinde gönderin. Sefer arayın, otobüsünüzü seçin, gönderinizi takip edin.',
  )
  const [searchParams] = useSearchParams()

  return (
    <>
      {/* Hero: a full-bleed brand band; the search card overlaps its bottom edge. */}
      <section className="relative overflow-hidden bg-gradient-to-br from-brand-950 via-brand-900 to-brand-700 pb-32 text-white sm:pb-28">
        <HeroPattern />
        <div className="container-page relative pt-10 sm:pt-16">
          <p className="inline-flex items-center gap-2 rounded-full bg-white/10 px-3 py-1 text-xs font-semibold text-brand-100 ring-1 ring-white/15">
            <Bus className="size-3.5 text-accent-400" aria-hidden="true" />
            Şehirler arası otobüs kargosu
          </p>
          <h1 className="mt-4 max-w-2xl text-3xl leading-tight font-extrabold sm:text-5xl">
            Kargonuz <span className="text-accent-400">otobüsle</span> yola çıksın
          </h1>
          <p className="mt-4 max-w-xl text-base text-brand-100 sm:text-lg">
            Otobüs seferlerinin boş bagaj kapasitesini kullanın: uygun fiyat, belli kalkış saati ve
            durak durak takip.
          </p>
        </div>
      </section>

      <div className="container-page relative z-10 -mt-24 sm:-mt-20">
        <div className="rounded-3xl border border-slate-200/70 bg-white p-4 shadow-float sm:p-6">
          <h2 className="sr-only">Sefer ara</h2>
          <SearchForm initial={readInitialSearch(searchParams)} />
        </div>
      </div>

      <div className="container-page">
        <section aria-label="Neden ObiKargo" className="mt-10 grid gap-4 sm:grid-cols-3">
          {benefits.map(({ icon: Icon, title, body }) => (
            <div key={title} className="flex gap-4 rounded-2xl p-2 sm:flex-col sm:gap-3">
              <span className="flex size-11 shrink-0 items-center justify-center rounded-xl bg-accent-50 text-accent-600">
                <Icon className="size-5.5" aria-hidden="true" />
              </span>
              <div>
                <h2 className="font-bold text-slate-900">{title}</h2>
                <p className="mt-1 text-sm leading-relaxed text-slate-600">{body}</p>
              </div>
            </div>
          ))}
        </section>

        <section aria-labelledby="how-it-works" className="mt-14">
          <p className="eyebrow">4 adımda gönderim</p>
          <h2 id="how-it-works" className="mt-1 text-2xl font-extrabold text-slate-900">
            Nasıl çalışır?
          </h2>
          <ol className="mt-6 grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
            {steps.map(({ icon: Icon, title, body }, index) => (
              <li key={title} className="card relative">
                <div className="flex items-center justify-between">
                  <span className="flex size-11 items-center justify-center rounded-xl bg-brand-50 text-brand-700">
                    <Icon className="size-5.5" aria-hidden="true" />
                  </span>
                  <span className="text-3xl font-extrabold text-slate-200" aria-hidden="true">
                    {index + 1}
                  </span>
                </div>
                <h3 className="mt-4 font-bold text-slate-900">{title}</h3>
                <p className="mt-1 text-sm leading-relaxed text-slate-600">{body}</p>
              </li>
            ))}
          </ol>
        </section>

        <div className="mt-14">
          <QuickTracking />
        </div>

        <section aria-labelledby="faq" className="mt-14 grid gap-6 lg:grid-cols-3">
          <div>
            <p className="eyebrow">Sık sorulanlar</p>
            <h2 id="faq" className="mt-1 text-2xl font-extrabold text-slate-900">
              Merak edilenler
            </h2>
            <p className="mt-2 text-sm text-slate-600">
              Başka bir sorunuz mu var? Sağ alttaki destek düğmesinden bize yazın.
            </p>
          </div>
          <div className="divide-y divide-slate-200 rounded-2xl border border-slate-200/80 bg-white shadow-card lg:col-span-2">
            {faqs.map((faq) => (
              <details key={faq.question} className="group px-4 sm:px-6">
                <summary className="focus-ring flex min-h-14 list-none items-center justify-between gap-4 rounded-lg py-3 font-semibold text-slate-900 [&::-webkit-details-marker]:hidden">
                  {faq.question}
                  <ChevronDown
                    className="size-5 shrink-0 text-slate-400 transition-transform duration-200 group-open:rotate-180"
                    aria-hidden="true"
                  />
                </summary>
                <p className="pb-4 text-sm leading-relaxed text-slate-600">{faq.answer}</p>
              </details>
            ))}
          </div>
        </section>
      </div>
    </>
  )
}
