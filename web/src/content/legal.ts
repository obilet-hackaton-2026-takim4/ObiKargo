/**
 * Content for the legal pages, rendered by src/pages/LegalPage.tsx.
 *
 * IMPORTANT: everything below is HACKATHON SAMPLE TEXT. It is fictional placeholder
 * copy with no legal validity and must be replaced with reviewed legal documents
 * before any real launch. The object key is also the URL slug (/kvkk, ...).
 */

export interface LegalSection {
  heading: string
  body: string
}

export interface LegalDocument {
  /** Page heading and footer link label. */
  title: string
  /** Meta description. */
  description: string
  sections: LegalSection[]
}

export const legalDocuments = {
  kvkk: {
    title: 'KVKK Aydınlatma Metni',
    description: 'ObiKargo kişisel verilerin korunması aydınlatma metni (örnek metin).',
    sections: [
      {
        heading: 'Hangi verileri işliyoruz?',
        body: 'Gönderi oluştururken paylaştığınız ad soyad, telefon ve e-posta bilgileri ile gönderinize ait ağırlık, hacim ve güzergâh bilgileri işlenir.',
      },
      {
        heading: 'Verileri neden işliyoruz?',
        body: 'Bu bilgiler yalnızca gönderinizin taşınması, takip edilmesi ve sizinle iletişim kurulması amacıyla kullanılır.',
      },
      {
        heading: 'Verileri kimlerle paylaşıyoruz?',
        body: 'Gönderici ve alıcı iletişim bilgileri, yalnızca gönderiyi taşıyan otobüs firmasıyla ve teslimat için gerekli olduğu ölçüde paylaşılır.',
      },
    ],
  },
  'mesafeli-satis-sozlesmesi': {
    title: 'Mesafeli Satış Sözleşmesi',
    description: 'ObiKargo mesafeli satış sözleşmesi (örnek metin).',
    sections: [
      {
        heading: 'Sözleşmenin konusu',
        body: 'Bu sözleşme, gönderici ile ObiKargo arasında internet üzerinden satın alınan kargo taşıma hizmetinin koşullarını düzenler.',
      },
      {
        heading: 'Ücret ve ödeme',
        body: 'Hizmet bedeli, beyan edilen ağırlık ve hacme göre sipariş anında hesaplanır. Teslim noktasındaki ölçüm sonucuna göre fiyat farkı tahsil veya iade edilebilir.',
      },
      {
        heading: 'İptal ve iade',
        body: 'Kargo taşıyıcıya teslim edilmeden önce yapılan iptallerde hizmet bedeli iade edilir.',
      },
    ],
  },
  'tasima-kosullari': {
    title: 'Taşıma Koşulları',
    description: 'ObiKargo kargo taşıma koşulları (örnek metin).',
    sections: [
      {
        heading: 'Teslim ve ölçüm',
        body: 'Kargonuzu seçtiğiniz seferin kalkış durağına, kalkış saatinden önce teslim etmeniz gerekir. Kargonuz teslim sırasında tartılır ve ölçülür; beyanınızdan farklı çıkarsa fiyat farkı uygulanır.',
      },
      {
        heading: 'Taşınamayacak içerikler',
        body: 'Yanıcı, patlayıcı, bozulabilir veya mevzuat gereği taşınması yasak olan içerikler kabul edilmez.',
      },
      {
        heading: 'Teslim alma',
        body: 'Alıcı, kargoyu varış durağından kimlik ve takip numarası ile teslim alır.',
      },
    ],
  },
  'cerez-politikasi': {
    title: 'Çerez Politikası',
    description: 'ObiKargo çerez politikası (örnek metin).',
    sections: [
      {
        heading: 'Çerez nedir?',
        body: 'Çerezler, ziyaret ettiğiniz sitelerin tarayıcınıza kaydettiği küçük metin dosyalarıdır.',
      },
      {
        heading: 'Hangi çerezleri kullanıyoruz?',
        body: 'Bu sitede yalnızca sitenin çalışması için zorunlu olan çerezler kullanılır; reklam veya izleme çerezi kullanılmaz.',
      },
    ],
  },
} as const satisfies Record<string, LegalDocument>

export type LegalSlug = keyof typeof legalDocuments

export const legalSlugs = Object.keys(legalDocuments) as LegalSlug[]

export function legalPath(slug: LegalSlug): string {
  return `/${slug}`
}
