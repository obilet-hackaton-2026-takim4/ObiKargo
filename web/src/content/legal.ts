/**
 * Content for the legal pages, rendered by src/pages/LegalPage.tsx.
 *
 * Plain-Turkish texts written for the hackathon. They describe how the site actually behaves
 * (no real payment is collected) and use only the fictional "ObiKargo" identity: there is no
 * trade name, address or real company in them. They have not been reviewed by a lawyer; have
 * them checked before any real launch. The object key is also the URL slug (/kvkk, ...).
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
    description: 'ObiKargo’nun hangi kişisel verileri işlediği, ne için işlediği, kimlerle paylaştığı, ne kadar sakladığı ve KVKK kapsamındaki haklarınız.',
    sections: [
      {
        heading: 'Bu metnin amacı',
        body: '6698 sayılı Kişisel Verilerin Korunması Kanunu (KVKK), kişisel verileriniz işlenmeden önce size bunun ayrıntılarıyla açıklanmasını ister. Bu metin, ObiKargo aracılığıyla kargo gönderdiğinizde, gönderi sorguladığınızda ya da destek ekibimize yazdığınızda hangi verilerinizin işlendiğini, bunun neden yapıldığını ve haklarınızın neler olduğunu anlatır.',
      },
      {
        heading: 'Veri sorumlusu kimdir?',
        body: 'Kişisel verileriniz, obikargo.co internet sitesi üzerinden sunulan kargo gönderme hizmetinin işletmecisi olan ObiKargo tarafından işlenir. Sorularınız ve haklarınıza ilişkin talepleriniz için destek@obikargo.co adresine yazabilirsiniz. ObiKargo bir hackathon projesidir ve ödeme ekranı gerçek tahsilat yapmaz.',
      },
      {
        heading: 'Verileri nasıl topluyoruz?',
        body: 'Kişisel verilerinizi doğrudan sizden, internet sitemizdeki sipariş formu, destek talebi formu ve canlı destek penceresi aracılığıyla topluyoruz. IP adresi ve istek zamanı gibi teknik bilgiler ise siteyi kullanırken otomatik olarak elde edilir. Çerez ya da benzeri bir izleme teknolojisi kullanmıyoruz; ayrıntıları Çerez Politikası’nda bulabilirsiniz.',
      },
      {
        heading: 'Kimlik ve iletişim bilgileri',
        body: 'Sipariş verirken gönderici olarak adınızı, soyadınızı, telefon numaranızı ve e-posta adresinizi paylaşırsınız; alıcıya ait ad, soyad ve iletişim bilgilerini de siz iletirsiniz. Alıcıya ait bilgileri ObiKargo’ya aktarmadan önce lütfen alıcıyı bu metin hakkında bilgilendirin.',
      },
      {
        heading: 'Gönderi ve ödeme bilgileri',
        body: 'Gönderinizle birlikte içeriğinin tanımını, beyan ettiğiniz ağırlığı (kg) ve hacmi (desi), çıkış ve varış duraklarını, seçtiğiniz seferi, ödediğiniz tutarı ve takip numaranızı işleriz. Kargo istasyonda teslim alındığında gerçek ağırlık ve hacmi, oluşan fiyat farkını ve gönderinin hareket kayıtlarını da kaydederiz. Ödeme adımında girdiğiniz kartın yalnızca son dört hanesi saklanır; kart numarasının tamamı ve CVV kaydedilmez.',
      },
      {
        heading: 'Destek ve işlem bilgileri',
        body: 'Destek talebi açtığınızda adınızı, e-posta adresinizi, verdiğiniz takdirde telefon numaranızı ve takip numaranızı, konuyu ve mesajınızı işleriz. Canlı destek penceresine yazdıklarınız yanıtı üretebilmek için kullanılır ve sunucumuzda kalıcı olarak saklanmaz. Sitenin güvenli çalışması için IP adresinizi ve istek zamanlarını işleriz; siparişinizde hangi metinleri hangi zamanda onayladığınız da kayıt altına alınır.',
      },
      {
        heading: 'Verileri neden işliyoruz?',
        body: 'Bu verileri kullanarak siparişinizi oluşturur, seçtiğiniz seferin bagajında yer ayırtır, takip numaranızı üretir ve sipariş özetini e-postayla size ulaştırırız. Gönderinizin taşıyıcı otobüs firması ve istasyon personeli tarafından kabul edilmesi, tartılması ve alıcıya teslim edilmesi için gereken bilgileri aktarırız. Ölçüme göre fiyat farkını hesaplar, gönderinizi takip etmenizi sağlar, destek taleplerinizi yanıtlar ve siteyi kötüye kullanıma karşı koruruz.',
      },
      {
        heading: 'Hukuki dayanağı nedir?',
        body: 'Verilerinizin çoğunu, sizinle kurulan taşıma sözleşmesini kurmak ve yerine getirmek için işleriz; bu, KVKK’nın 5. maddesinin ikinci fıkrasının (c) bendinde öngörülen durumdur. Bazı işlemler yasal yükümlülüklerimizi yerine getirmemizle (ç bendi), bazıları ise hizmetin güvenli ve kesintisiz sunulması gibi meşru menfaatlerimizle (f bendi) doğrudan ilişkilidir. Bu durumlardan hiçbiri söz konusu değilse verilerinizi ancak açık rızanızla işleriz.',
      },
      {
        heading: 'Verileri kimlerle paylaşıyoruz?',
        body: 'Gönderi ve iletişim bilgilerini, teslimatın yapılabilmesi için seçtiğiniz seferi işleten otobüs firmasıyla ve bu firmanın kalkış ile varış istasyonlarındaki personeliyle paylaşırız. Sipariş özetinizi e-postayla gönderebilmek için e-posta gönderim hizmeti sağlayan firmayla, sitenin barındırılması ve güvenliğinin sağlanması için de altyapı sağlayıcılarıyla çalışırız. Canlı destek penceresine yazdıklarınız, destek asistanını sağlayan yapay zekâ hizmetine iletilir. Bunların dışında verileriniz yalnızca bir hukuki zorunluluk olduğunda yetkili kamu kurumlarına aktarılır. Bu alıcılardan bazıları yurt dışında bulunabilir; bu durumda KVKK’nın 9. maddesindeki yurt dışına aktarım hükümlerine uyulur.',
      },
      {
        heading: 'Veriler ne kadar saklanır?',
        body: 'Kişisel verileri, işleme amacı devam ettiği ve yasal saklama süresi dolmadığı sürece tutarız. Sipariş ve gönderi kayıtları, vergi ve ticaret mevzuatının öngördüğü süreler boyunca saklanır; bu süreler kaydın türüne göre 5 ile 10 yıl arasında değişir. Destek talepleri, talebiniz çözüldükten sonra olası uyuşmazlıkların çözümü için gereken süre boyunca tutulur. Süre dolduğunda veriler silinir ya da kimliğinizi belirlemeyi imkânsız kılacak biçimde anonimleştirilir.',
      },
      {
        heading: 'Haklarınız nelerdir?',
        body: 'KVKK’nın 11. maddesi size şu hakları verir: kişisel verilerinizin işlenip işlenmediğini öğrenme; işlenmişse bundan haberdar olma, bilgi alma ve işlenme amacını öğrenme; verilerinizin yurt içinde ya da yurt dışında kimlere aktarıldığını bilme; eksik ya da yanlış işlenmiş verilerinizin düzeltilmesini isteme; kanunda öngörülen şartlar oluştuğunda silinmesini ya da yok edilmesini isteme; bu işlemlerin verilerin paylaşıldığı üçüncü kişilere bildirilmesini isteme; yalnızca otomatik yollarla yapılan çözümlemeler sonucunda aleyhinize bir sonucun ortaya çıkmasına itiraz etme; verilerinizin başka bir veri sorumlusuna aktarılmasını isteme; işleme açık rızanıza dayanıyorsa rızanızı geri alma; uğradığınız zararın giderilmesini talep etme.',
      },
      {
        heading: 'Haklarınızı nasıl kullanırsınız?',
        body: 'Bu haklarınıza ilişkin talebinizi, kimliğinizi belirtecek biçimde destek@obikargo.co adresine yazmanız yeterlidir. Talebinizi en kısa sürede ve en geç 30 gün içinde, ücretsiz olarak yanıtlarız. Yanıtımızı yeterli bulmazsanız ya da süre içinde yanıt alamazsanız Kişisel Verileri Koruma Kurumu’na şikâyet edebilirsiniz; şikâyet, cevabı öğrendiğiniz tarihten itibaren 30 gün ve her hâlükârda başvuru tarihinden itibaren 60 gün içinde yapılmalıdır.',
      },
      {
        heading: 'Metindeki değişiklikler',
        body: 'Hizmetimiz değiştikçe bu metni güncelleyebiliriz. Güncel sürüm her zaman obikargo.co/kvkk adresinde yayımlanır; yeni bir sipariş vermeden önce en son sürümü okumanızı öneririz.',
      },
    ],
  },
  'mesafeli-satis-sozlesmesi': {
    title: 'Mesafeli Satış Sözleşmesi',
    description: 'ObiKargo ile internet üzerinden kurulan kargo taşıma sözleşmesinin koşulları: taraflar, teslimat, ödeme, fiyat farkı, cayma hakkı ve iptal.',
    sections: [
      {
        heading: 'Taraflar',
        body: 'SATICI (hizmet sağlayıcı): ObiKargo. İnternet sitesi: https://obikargo.co. E-posta: destek@obikargo.co. ALICI: Sipariş sırasında ödeme sayfasına adı, soyadı, telefon numarası ve e-posta adresi yazılan kişi; bu sözleşmede “gönderici” olarak anılır. TAŞIYICI: Göndericinin siparişte seçtiği seferi işleten otobüs firması. ObiKargo bir hackathon projesi olduğu için kayıtlı şirket unvanı ve adresi yerine yukarıdaki iletişim bilgileri geçerlidir ve ödeme ekranı gerçek tahsilat yapmaz.',
      },
      {
        heading: 'Sözleşmenin konusu',
        body: 'İşbu sözleşme, ALICI’nın, SATICI’ya ait internet sitesi üzerinden, şehirler arası bir otobüs seferinin boş bagaj kapasitesinden yararlanarak iki durak arasında kargo göndermesine ilişkin hizmetin satışına ve ifasına dair hak ve yükümlülükleri düzenler. Hizmetin temel özellikleri şunlardır: gönderici kargoyu seçtiği seferin kalkış istasyonuna teslim eder; kargo, seferi işleten firmanın otobüsüyle taşınır; alıcı kargoyu varış istasyonundan bizzat teslim alır. Kapıya teslim söz konusu değildir.',
      },
      {
        heading: 'Sözleşme nasıl kurulur?',
        body: 'ALICI sitede çıkış ve varış şehrini, tarihi ve gönderinin ağırlık ile hacim bilgilerini girer, listelenen seferlerden birini seçer, gönderici ve alıcı bilgilerini doldurur; bu sözleşmeyi, Taşıma Koşulları’nı ve KVKK Aydınlatma Metni’ni okuyup onayladığını işaretler ve ödeme adımını tamamlar. Sipariş kabul edildiğinde verilen takip numarası, sözleşmenin kurulduğunu gösterir. Sipariş sırasında girilen bilgiler, seçilen sefer ve ekranda gösterilen fiyat sözleşmenin ayrılmaz parçasıdır.',
      },
      {
        heading: 'Ödeme',
        body: 'Hizmet bedeli Türk lirasıdır, tüm vergiler dahildir ve sipariş anında, göndericinin beyan ettiği ağırlık ve hacim üzerinden hesaplanarak ödeme adımında gösterilir. Ağırlık ve hacimden büyük olanı esas alınır. Bedel, istasyonda yapılan ölçüme göre aşağıdaki “Ölçüm ve fiyat farkı” başlığında açıklandığı biçimde yükselebilir ya da düşebilir.',
      },
      {
        heading: 'Siparişin kapasiteye bağlı olması',
        body: 'Otobüsün bagajındaki boş yer sabit değildir: yolcu biletleri satıldıkça yolcu bagajına ayrılan pay artar, başka kargolar kabul edildikçe boş yer azalır. Gönderi, bindiği duraktan indiği durağa kadar olan yolculuğun her bölümünde hem ağırlık hem hacim olarak boş yere sığmak zorundadır. Sipariş verilirken yer kalmadıysa sözleşme kurulmaz ve ALICI’ya başka bir sefer seçmesi bildirilir. Siparişten sonra sefer iptal edilirse ya da seferdeki bir değişiklik nedeniyle gönderi taşınamazsa sipariş iptal edilir ve alınan bedel iade edilir.',
      },
      {
        heading: 'Teslimatın varış istasyonunda yapılması',
        body: 'Gönderici kargoyu, seçtiği seferin kalkış istasyonuna otobüs hareket etmeden önce teslim eder. Kargo, seferin varış istasyonunda alıcıya teslim edilir; adrese dağıtım yapılmaz. Alıcı, kimliğini ve takip numarasını göstererek kargoyu varış istasyonundan alır. Takip sayfasında gösterilen varış saati tahminîdir; yol, hava ve trafik koşulları nedeniyle değişebilir. Alıcı kargoyu makul bir süre içinde teslim almazsa gönderici ve alıcı ile iletişime geçilir.',
      },
      {
        heading: 'Ölçüm ve fiyat farkı',
        body: 'Kargo istasyonda teslim alınırken taşıyıcı firmanın personeli tarafından tartılır ve ölçülür. Gerçek ağırlık ya da hacim beyandan büyük çıkarsa aradaki fark, ödeme adımında kullanılan karttan tahsil edilir; küçük çıkarsa fark aynı karta iade edilir. Yeniden hesaplama, sipariş anındaki fiyat üzerinden yapılır; sonradan değişen tarifeler geriye yürümez. Fark ve tutarı, takip numarasıyla sorgulama sayfasında görünür.',
      },
      {
        heading: 'Cayma hakkı',
        body: '6502 sayılı Tüketicinin Korunması Hakkında Kanun’a dayanan Mesafeli Sözleşmeler Yönetmeliği’nin 9. maddesi uyarınca tüketici, hizmet ifasına ilişkin sözleşmelerde sözleşmenin kurulduğu günden itibaren 14 gün içinde hiçbir gerekçe göstermeden ve ceza ödemeden sözleşmeden cayma hakkına sahiptir. Bu hakkın ObiKargo gönderileri bakımından hangi koşullarda kullanılabileceği, bir sonraki başlıkta anlatılan istisnalara bağlıdır. Cayma ya da iptal bildirimi, süre dolmadan önce destek@obikargo.co adresine e-posta gönderilerek yapılabilir; bildirimin SATICI’ya ulaştığı tarih esas alınır.',
      },
      {
        heading: 'Cayma hakkının istisnaları',
        body: 'Aynı Yönetmeliğin 15. maddesi uyarınca taraflar aksini kararlaştırmadıkça, belirli bir tarihte yapılması gereken eşya taşıma sözleşmelerinde ve tüketicinin onayıyla ifasına başlanmış hizmetlerde cayma hakkı kullanılamaz. ObiKargo’da her gönderi belirli bir sefer tarihinde taşınır; bu nedenle bu istisna ObiKargo gönderileri için de geçerlidir. Taraflar aksini kararlaştırabildiği için ObiKargo, kanunun öngördüğü haktan daha geniş bir kolaylık tanır: kargo, kalkış istasyonunda taşıyıcı tarafından kabul edilene kadar sipariş iptal edilebilir. Bu kolaylığın koşulları bir sonraki başlıktadır.',
      },
      {
        heading: 'İptal ve iade',
        body: 'Kargo, kalkış istasyonunda taşıyıcı tarafından kabul edilmeden önce ALICI siparişi dilediği zaman ve gerekçe göstermeden iptal edebilir; bu durumda ödenen bedelin tamamı, iptal bildiriminin SATICI’ya ulaştığı tarihten itibaren en geç 14 gün içinde ve ödeme adımında kullanılan karta tek seferde iade edilir. Kargo kabul edildikten sonra ise hizmet, ALICI’nın onayıyla ifa edilmeye başlandığı için iptal yapılamaz. Seferin iptal edilmesi ya da gönderinin Taşıma Koşulları uyarınca kabul edilmemesi hâlinde ise alınan bedel her hâlükârda aynı şekilde iade edilir.',
      },
      {
        heading: 'Göndericinin yükümlülükleri',
        body: 'ALICI gönderiyi sağlam biçimde paketler; içeriğini, ağırlığını ve hacmini doğru beyan eder; Taşıma Koşulları’nda sayılan yasaklı içerikleri kargo olarak vermez. Yanlış ya da eksik beyandan doğan ek ücret ve sonuçlar ALICI’ya aittir. ALICI, alıcıya ait bilgileri paylaşmadan önce alıcıyı KVKK Aydınlatma Metni hakkında bilgilendirir ve takip numarasını alıcıya ulaştırır.',
      },
      {
        heading: 'Kişisel veriler',
        body: 'ALICI’nın ve alıcının kişisel verileri, KVKK Aydınlatma Metni’nde açıklanan kapsamda ve amaçlarla işlenir. Teslimatın yapılabilmesi için gereken bilgiler, taşıyıcı firmayla paylaşılır.',
      },
      {
        heading: 'Uyuşmazlıklar ve yürürlük',
        body: 'İşbu sözleşmede hüküm bulunmayan hâllerde 6502 sayılı Kanun, Mesafeli Sözleşmeler Yönetmeliği ve ilgili diğer mevzuat ile genel hükümler uygulanır. ALICI, uyuşmazlıklarında tüketici hakem heyetine başvurabilir; tüketici mahkemesinde dava açmadan önce arabulucuya başvurulması zorunludur. Sözleşme, siparişin kabul edildiği anda kurulur ve yürürlüğe girer.',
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
