import { Bus, LineChart, MapPinned, PackageCheck, Search, ShieldCheck } from 'lucide-react'
import PageHeader from '../components/PageHeader'
import { useDocumentMeta } from '../hooks/useDocumentMeta'

const STEPS = [
  {
    icon: Search,
    title: 'Seferinizi bulun',
    text: 'Nereden, nereye ve hangi gün göndereceğinizi seçin; bagajında yer olan otobüs seferlerini fiyatlarıyla listeleriz.',
  },
  {
    icon: PackageCheck,
    title: 'Ödeyin, teslim edin',
    text: 'Ödemenizi tamamlayın ve kargonuzu seçtiğiniz kalkış istasyonuna, otobüs hareket etmeden önce bırakın.',
  },
  {
    icon: MapPinned,
    title: 'Takip edin',
    text: 'Kargonuz otobüsle yola çıkar; takip numaranızla gönderinizi adım adım izler, alıcı varış istasyonundan teslim alır.',
  },
] as const

const VALUES = [
  {
    icon: Bus,
    title: 'Boş kapasite, dolu güzergâhlar',
    text: 'Türkiye genelinde her gün yüzlerce otobüs, bagajının bir kısmını boş götürür. ObiKargo bu kapasiteyi kargo gönderileriyle buluşturur: hızlı, ekonomik ve çevreye ek yük bindirmeyen bir taşıma.',
  },
  {
    icon: LineChart,
    title: 'Şeffaf fiyat',
    text: 'Fiyat, beyan ettiğiniz ağırlık veya desi ile mesafeye göre açık bir formülle hesaplanır. Gişedeki gerçek ölçüm beyandan farklıysa aradaki fark size iade edilir ya da tahsil edilir; sürpriz yok.',
  },
  {
    icon: ShieldCheck,
    title: 'Her adımda izlenebilir',
    text: 'Sipariş oluşturulduğu andan teslimata kadar her hareket kayıt altındadır. Takip numaranızla gönderinizin hangi şehirde, hangi istasyonda olduğunu görebilir, sorunuz olursa canlı desteğe yazabilirsiniz.',
  },
] as const

/** About us with fictional company storytelling (hackathon rule: no real company data). */
export default function AboutPage() {
  useDocumentMeta(
    'Hakkımızda',
    'ObiKargo, şehirler arası otobüs seferlerinin boş bagaj kapasitesini kargo gönderimi için kullanıma açar.',
  )

  return (
    <div className="container-page max-w-3xl space-y-8 py-8 sm:py-12">
      <PageHeader title="Hakkımızda" eyebrow="Kurumsal">
        Otobüslerin boş giden bagajını, ihtiyaç sahibi göndericilerle buluşturuyoruz.
      </PageHeader>

      <div className="card space-y-4 leading-relaxed text-slate-700">
        <p>
          ObiKargo, otobüs terminallerinde her gün gözlemlediğimiz basit bir eşitsizlikten doğdu:
          yola çıkan otobüslerin bagajlarında yer kalırken, şehirler arasında küçük paket göndermek
          isteyenler pahalı ve yavaş seçeneklere mahkûm kalıyordu.
        </p>
        <p>
          Biz bu boş kapasiteyi kargo gönderimi için kullanıma açıyoruz. Gönderici uygun seferi
          seçer, kargosunu kalkış istasyonuna teslim eder; alıcı kargoyu varış istasyonından teslim
          alır. Gönderi, takip numarasıyla adım adım izlenebilir.
        </p>
      </div>

      <section aria-labelledby="how-it-works">
        <h2 id="how-it-works" className="section-title">
          Nasıl çalışır?
        </h2>
        <ol className="mt-4 grid gap-4 sm:grid-cols-3">
          {STEPS.map((step, index) => (
            <li key={step.title} className="card space-y-2">
              <span className="flex size-10 items-center justify-center rounded-xl bg-brand-50 text-brand-700">
                <step.icon className="size-5" aria-hidden="true" />
              </span>
              <h3 className="font-bold text-slate-900">
                {index + 1}. {step.title}
              </h3>
              <p className="text-sm leading-relaxed text-slate-600">{step.text}</p>
            </li>
          ))}
        </ol>
      </section>

      <section aria-labelledby="why-obikargo">
        <h2 id="why-obikargo" className="section-title">
          Neden ObiKargo?
        </h2>
        <div className="mt-4 space-y-4">
          {VALUES.map((value) => (
            <article key={value.title} className="card flex gap-4">
              <span className="flex size-10 shrink-0 items-center justify-center rounded-xl bg-brand-50 text-brand-700">
                <value.icon className="size-5" aria-hidden="true" />
              </span>
              <div>
                <h3 className="font-bold text-slate-900">{value.title}</h3>
                <p className="mt-1 text-sm leading-relaxed text-slate-600">{value.text}</p>
              </div>
            </article>
          ))}
        </div>
      </section>

      <p className="text-sm text-slate-500">
        Bu site bir hackathon projesidir; şirket, sefer ve kişi bilgileri kurgusaldır.
      </p>
    </div>
  )
}
