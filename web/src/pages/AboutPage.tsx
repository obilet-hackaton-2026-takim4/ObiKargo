import PageHeader from '../components/PageHeader'
import { useDocumentMeta } from '../hooks/useDocumentMeta'

/** Placeholder page. TODO: replace with the real "about us" content. */
export default function AboutPage() {
  useDocumentMeta(
    'Hakkımızda',
    'ObiKargo, şehirler arası otobüs seferlerinin boş bagaj kapasitesini kargo gönderimi için kullanıma açar.',
  )

  return (
    <div className="container-page max-w-3xl py-8 sm:py-12">
      <PageHeader title="Hakkımızda" eyebrow="Kurumsal" />
      <div className="card space-y-4 leading-relaxed text-slate-700">
        <p>
          ObiKargo, şehirler arası otobüs firmalarının seferlerindeki boş bagaj kapasitesini kargo
          göndermek isteyenlerle buluşturur.
        </p>
        <p>
          Gönderici uygun seferi seçer, kargosunu kalkış durağına teslim eder; alıcı kargoyu varış
          durağından teslim alır. Gönderi, takip numarasıyla adım adım izlenebilir.
        </p>
        <p className="text-sm text-slate-500">Bu site bir hackathon projesidir.</p>
      </div>
    </div>
  )
}
