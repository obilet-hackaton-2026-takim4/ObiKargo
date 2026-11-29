# B kolu: web ve mobil (Hakan)

> Durum (2026-11-29 sabahı, denetim): B1–B10 büyük ölçüde tamam ve canlıda. C kolunda kapatılanlar: SEO dosyalarında gerçek alan adı, dört yasal metin, ödeme sayfasında dördüncü onay kutusu ve alıcı e-posta alanı, TypeScript `strict`, sayfa başına canonical etiketi. Ödeme seçimi artık URL parametreleriyle de korunur; düzeltme dalgasının dağıtımı bekleniyor. Aşağıdaki metin başlangıçtaki plandır.

Önce `00-ortak.md` dosyasını oku. Bu kol müşterinin gördüğü her şeyin sahibidir: tasarım, akış, metinler, responsive davranış.

## Senin alanın

- `web/` klasörünün tamamı.
- Zaman kalırsa `mobile/` (Capacitor).

API'ye, şemaya ve `admin/` klasörüne dokunmazsın. Bir alan ya da uç eksikse sahibinden iste (müşteri akışı Tufan, canlı destek Taylan).

## Hazır olanlar

- Vite + React + TypeScript + Tailwind + React Router + TanStack Query iskeleti. `npm run dev` ile 5173 portunda açılır, `/api` isteklerini 8080'deki API'ye iletir.
- Müşteri akışının rotaları ve ekranları tamamlandı: ana sayfa, sefer arama/listeleme, ödeme, sipariş sonucu, gönderi sorgulama, kurumsal ve yasal sayfalar. Ödeme seçimi URL parametreleriyle korunur.
- `src/api/schema.d.ts` sözleşmeden üretilir. `src/api/types.ts` oradan takma ad verir. Tel tiplerini elle yazma.
- Canlı destek penceresi (`SupportWidget`) API üzerinden mesaj gönderir ve destek talebi açar.
- `robots.txt`, `sitemap.xml`, `llms.txt` ve JSON-LD canlı alan adı ve tamamlanmış sayfalarla yapılandırıldı.

API arama, sipariş ve takip uçlarında gerçek veritabanı kullanır; `OBK2611280001` yalnız seed/test verisidir, çalışma zamanı örnek yanıtı değildir.

## İşler

### Omurga

**B1. Tasarım dili.** Renk, tipografi, aralık ve temel bileşenler (buton, girdi, kart, rozet, boş durum, yükleniyor, hata). Mobil öncelikli. Sonraki her ekran bunları kullanır.

**B2. Ana sayfa ve arama formu.** Nereden, nereye (il seçimi, yazarak arama), gün, kg, desi. Desi nedir sorusuna kısa bir yardım metni ve en x boy x yükseklik / 3000 hesaplayıcısı. Geçmiş gün seçilemez. Form geçerliyse `/seferler` sayfasına sorgu parametreleriyle gider.

**B3. Sefer listesi** (`/seferler`). Her kartta firma, otobüs marka ve modeli, kalkış ve varış saati, süre, fiyat, kalan kapasite. Duraklar ve tahmini varış saatleri açılır bölümde. Boş sonuç, yükleniyor ve hata durumları. Sayfa yenilenince arama kaybolmaz (durum adres çubuğundadır).

**B4. Ödeme** (`/odeme`). Gönderen ve alıcı bilgileri, kargo içeriği, dummy kart formu. Zorunlu onay kutuları: KVKK aydınlatma metni, mesafeli satış sözleşmesi, taşıma koşulları ve "beyan ettiğim kg/desi gerçek ölçümden farklı çıkarsa ek ücret alınacağını ya da iade yapılacağını kabul ediyorum". Metinler modal ya da yeni sekmede okunabilir. API'nin `errors` alanındaki doğrulama hataları ilgili alanın altında gösterilir. 409 gelirse "Bu seferde yer kalmadı" mesajıyla listeye dönülür. Çift tıklama iki sipariş oluşturmaz.

Bilinen eksik: seçilen sefer şu an yönlendirme durumuyla taşınıyor, sayfa yenilenince kayboluyor. Seferi ve arama parametrelerini adres çubuğuna taşı.

**B5. Sipariş onayı** (`/siparis/:trackingNumber`). Takip numarası büyük ve kopyalanabilir, sonraki adımlar (kargoyu hangi istasyona, ne zamana kadar götüreceği), takip sayfasına bağlantı.

**B6. Gönderi sorgulama** (`/gonderi-sorgula`). Takip numarası girişi, durum özeti, zaman çizelgesi (olay, il, ilçe, istasyon, saat), beyan ve gerçek ölçüm, fiyat farkı varsa açıklaması. Bulunamayan numara için anlaşılır mesaj. Saatler Türkiye saatiyle.

### Tamamlayıcı

**B7. Canlı destek penceresi.** Sağ altta buton ve açılır pencere, mobilde tam ekran. Mesaj geçmişi, yazıyor göstergesi, hata durumunda yeniden dene. Yanıtta `tracking` alanı doluysa gönderi kartını sohbet içinde göster. "Talep aç" formu: ad, e-posta, konu, mesaj, isteğe bağlı takip numarası. Gönderilince talep numarasını göster. Uçlar: `POST /api/public/support/chat` ve `/support/tickets` (Taylan).

**B8. Responsive ve erişilebilirlik turu.** 360, 768 ve 1280 genişlikte her ekran. Klavye ile gezinme, odak halkaları, form etiketleri, kontrast.

### Cila

**B9. Yasal ve kurumsal sayfalar.** KVKK aydınlatma metni, mesafeli satış sözleşmesi, taşıma koşulları, çerez politikası, Hakkımızda, İletişim. Footer'da hepsine bağlantı. Metinler kurgusal şirket bilgisiyle yazılır, gerçek firma adı geçmez.

**B10. SEO ve GEO.** Sayfa başına başlık ve açıklama, Open Graph görseli, `sitemap.xml`, `robots.txt`, `llms.txt`, Organization ve FAQ için JSON-LD, anlamlı başlık hiyerarşisi. Canlı alan adı belli olunca mutlak adresleri güncelle.

### Zaman kalırsa

**B11. Mobil uygulama.** Capacitor ile `web` derlemesini sarmala. iOS derlemesini Tufan kendi Mac'inde yapar, GitHub Actions'a iOS işi eklenmez.

**B12. Ek satış arayüzü.** Ödeme adımında sigorta gibi kalemler. Tufan'ın A9 işine bağlıdır.

## Dikkat

- Kullanıcıya görünen her metin Türkçe. Para `Intl.NumberFormat('tr-TR', { style: 'currency', currency: 'TRY' })` ile yazılır.
- API saatleri UTC verir. Ekranda her zaman `Europe/Istanbul` ile göster, tarayıcının saat dilimine güvenme.
- Durum adlarını ve olay başlıklarını API Türkçe olarak gönderir (`statusText`, `title`). Arayüzde yeniden çevirme.
- Sözleşme değişirse `npm run gen:api` çalıştır. `schema.d.ts` dosyasını elle düzenleme.
- PR atmadan önce: `npm run lint && npm run build`.
