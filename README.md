# ObiKargo

**Kargonuz otobüsle yola çıksın.** ObiKargo, şehirler arası otobüs firmalarının seferlerindeki boş bagaj kapasitesini kargo gönderimine açar. Gönderici uygun seferi bulur, öder, kargoyu kalkış istasyonuna bırakır ve takip numarasıyla izler. Alıcı kargoyu varış istasyonundan alır.

oBilet Hackathon 2026, Takım 4: Tufan Özdemir, Hakan Yücelşen, Taylan Ekin Kara.

> Hackathon projesidir. Firma, sefer, plaka ve kişi verileri kurgusaldır; ödeme ekranı gerçek tahsilat yapmaz. İl, ilçe ve otobüs marka/modelleri gerçektir.

## Jüri için rota

Bu sırayla okumanızı ve denemenizi öneririz:

| # | Ne | Nerede |
| --- | --- | --- |
| 1 | Uygulamayı deneyin (kurulum gerekmez) | Müşteri sitesi https://obikargo.co · Yönetim paneli https://admin.obikargo.co |
| 2 | Problem, hedef kullanıcı ve MVP | [Problem ve hedef kullanıcı](#problem-ve-hedef-kullanıcı) |
| 3 | Denenecek iki senaryo | [Ana akış](#ana-akış-kargo-gönder-ve-takip-et) ve [alternatif durum](#alternatif-durum-gişede-ölçüm-farkı) |
| 4 | Sunum destesi | [docs/teslim/ObiKargo-sunum.pdf](docs/teslim/ObiKargo-sunum.pdf) |
| 5 | AI araçları ve 4 AI etkileşimi | [AI kullanımı](#ai-kullanımı) ve [docs/teslim/ai-etkilesimleri.md](docs/teslim/ai-etkilesimleri.md) |
| 6 | Neler yaptık (Sentry, e-posta, hukuk, SEO ve GEO, DevOps) | [Yapılanlar](#yapılanlar) |
| 7 | Bilinen eksikler | [Bilinen eksikler ve sınırlamalar](#bilinen-eksikler-ve-sınırlamalar) |
| 8 | Yerelde çalıştırma | [Kurulum ve başlatma](#kurulum-ve-başlatma) |

## Teslim sürümü

Teslim edilen sürüm, `teslim-2026-11-29` git etiketinin gösterdiği commit'tir: [etiketteki kod](https://github.com/obilet-hackaton-2026-takim4/ObiKargo/tree/teslim-2026-11-29). Commit SHA'sı etiketin sayfasında ve `git rev-parse teslim-2026-11-29^{commit}` komutunun çıktısında görünür. Bu README o commit'in içinde olduğu için SHA'yı kendi içine yazamaz; etiket bu yüzden kullanıldı ve teslimden sonra değişmez.

Canlı site `main` dalını izler: `main`'e her push otomatik olarak canlıya dağıtılır. Teslimden sonra `main`'e bir şey girerse canlı site etiketin önüne geçebilir.

## Uygulama bağlantıları

| Uygulama | Adres | Hesap |
| --- | --- | --- |
| Müşteri sitesi (web, mobil uyumlu) | https://obikargo.co | Gerekmez: misafir sipariş |
| Yönetim paneli | https://admin.obikargo.co | Canlı hesaplar aşağıda, [Demo hesapları](#demo-hesapları) |
| Mobil uygulama (Android, iOS) | Kaynak: [`mobile/`](mobile/README.md) | Mağazada yok, yerelde derlenir |
| MCP ucu (dış AI asistanları için) | `https://obikargo.co/api/public/mcp` | Gerekmez: salt okunur. Bkz. [docs/api/mcp.md](docs/api/mcp.md) |
| Sağlık kontrolü | https://obikargo.co/health | |

### Demo hesapları

Müşteri sitesinde üyelik yoktur; arama, sipariş, takip ve canlı destek hesapsız çalışır.

**Canlı panel** (https://admin.obikargo.co). Canlı ortam kurulurken güçlü parolalar üretildi; aşağıdaki yerel parolalar canlıda geçmez. Bu hesaplar jüri değerlendirmesi için paylaşılmıştır ve teslimden sonra değiştirilecektir.

| E-posta | Parola | Rol | Ne görür |
| --- | --- | --- | --- |
| `admin@obikargo.test` | `Obk7!NgoXtfSf3hCZaqwZjm` | Site yöneticisi | Her şeyi: bütün firmalar, kullanıcılar, raporlar, destek talepleri |
| `firma@obikargo.test` | `Obk5!zz2x4Jx2BtGPPHs3Q0` | 1. firmanın yöneticisi | Yalnız kendi firmasının seferleri, otobüsleri, tarifeleri, gönderileri |
| `personel@obikargo.test` | `Obk5!zz2x4Jx2BtGPPHs3Q0` | 1. firmanın gişe personeli | Gönderiler ve gişede ölçüm |
| `firma2@obikargo.test` | `Obk5!zz2x4Jx2BtGPPHs3Q0` | 2. firmanın yöneticisi | Firma yalıtımını denemek için |

Site yöneticisi ve 1. firma yöneticisi hesapları canlıda girişle doğrulandı. Personel ve 2. firma hesapları aynı seed parolasını paylaşır, canlıda ayrıca denenmedi.

**Önerilen panel turu.**

1. Site yöneticisiyle girin; firmalar arası görünümü (firmalar, bütün gönderiler, rapor) inceleyin.
2. 1. firma yöneticisiyle girin; kargo listesini ve bir gönderinin **Kargo detayı** sayfasındaki ölçüm formunu açın (bkz. [alternatif durum](#alternatif-durum-gişede-ölçüm-farkı)).
3. 2. firma yöneticisiyle girin ve 1. firmanın bir kargosunun detay adresini açmayı deneyin: 404 görürsünüz, firma yalıtımı çalışıyor.

**Yerel kurulum.** Seed şu hesapları oluşturur:

| E-posta | Parola (yalnız yerel) | Rol | Ne görür |
| --- | --- | --- | --- |
| `admin@obikargo.test` | `Admin123!` | Site yöneticisi | Bütün firmalar, kullanıcılar, raporlar, destek talepleri |
| `firma@obikargo.test` | `Firma123!` | 1. firmanın yöneticisi | Yalnız kendi firmasının seferleri, otobüsleri, tarifeleri, gönderileri |
| `personel@obikargo.test` | `Firma123!` | 1. firmanın gişe personeli | Gönderiler ve gişede ölçüm |
| `firma2@obikargo.test` | `Firma123!` | 2. firmanın yöneticisi | Firma yalıtımını denemek için: 1. firmanın kayıtları 404 döner |

## Problem ve hedef kullanıcı

**Kimin için.** Üç kullanıcı var:

- **Gönderici:** şehirler arası küçük bir paketi (evrak, hediye, yedek parça, ev yemeği) aynı gün ya da ertesi sabah ulaştırmak isteyen kişi ya da küçük işletme.
- **Otobüs firması:** her gece bagajının bir kısmı boş giden seferlerinden ek gelir elde etmek isteyen firma.
- **Gişe personeli:** kargoyu istasyonda teslim alan, tartan ve otobüse yükleyen çalışan.

**Bugün iş nasıl yapılıyor.** Gönderici ya kargo firmasına verir (çoğu zaman bir iki gün, hızlısı pahalı) ya da otogara gidip firmanın yazıhanesine "bu akşamki otobüsle şunu gönderebilir miyim" diye sorar. İkinci yolda hangi seferde yer olduğu, fiyatın ne olacağı ve paketin nerede olduğu önceden bilinmez; iş telefonla, yazıhanede ve elden yürür. Firma açısından boş bagaj, satılamayan bir kapasitedir.

**MVP hangi adımı iyileştiriyor.** "Hangi otobüste yer var ve kaça" sorusunu yazıhaneye gitmeden yanıtlar ve sonrasını kayıt altına alır:

1. Göndericinin girdiği kg ve desiye göre bagajında yer olan seferleri fiyatıyla listeler (kapasite durak durak, segment bazında hesaplanır).
2. Yeri ödemeyle ayırır, takip numarası ve onay e-postası verir.
3. Gişede gerçek ölçümü alır; fark varsa ek ücret ya da iade otomatik hesaplanır.
4. Her hareketi takip sayfasına ve canlı destek asistanına yansıtır.

## Ana akış: kargo gönder ve takip et

**Başlangıç koşulu.** https://obikargo.co açık. Hesap gerekmez. Seed ve simülasyon önümüzdeki günler için seferleri hazır tutar.

**Adımlar.**

1. Ana sayfada Nereden **İstanbul**, Nereye **Ankara**, tarih olarak bugün ya da yarın, ağırlık **5 kg**, desi **10** girin ve arayın.
2. Seferler sayfasında firma, duraklar, tahmini varış, kalan kapasite ve fiyatı görün. Bir sefer seçin.
3. Ödeme sayfasında gönderici ve alıcı bilgilerini girin. E-posta olarak kendi adresinizi yazarsanız onay e-postası size gelir. İsterseniz sigorta ekleyin (iptal güvencesi 14,90 TL, hasar güvencesi 29,90 TL).
4. Kart alanına 12–19 haneli herhangi bir numara yazın (örnek: `4111 1111 1111 1111`); ödeme sahtedir, yalnız son dört hane saklanır.
5. Dört onayı işaretleyin (KVKK, Mesafeli Satış, Taşıma Koşulları, ölçüm farkı). Her metin açılır pencerede okunabilir. Ödemeyi tamamlayın.
6. Onay sayfasındaki `OBK…` takip numarasını kopyalayın, **Gönderi sorgula** sayfasında aratın.
7. Sağ alttaki canlı destek penceresine "Kargom nerede? OBK…" yazın.

**Beklenen sonuç.**

- Sipariş "Teslim bekleniyor" durumunda oluşur ve seçilen seferin ilgili segmentlerindeki kapasite düşer. Aynı aramayı yinelediğinizde o seferin kalan kapasitesi azalmış görünür.
- Onay sayfası takip numarasını, güzergâhı ve ödenen tutarı gösterir. Gönderene (ve alıcının e-postası girildiyse alıcıya) markalı onay e-postası gider; gönderim sonucu siparişe yazılır.
- Takip sayfası olay geçmişini gösterir. Canlı destek asistanı takip aracını çağırıp gönderinin durumunu sohbette yanıtlar; çözemezse destek talebi açar.
- Kargo gişeye getirilmezse sipariş, biniş durağının kalkışından 60 dakika sonra otomatik iptal edilir ve iade kaydı yazılır.

## Alternatif durum: gişede ölçüm farkı

**Başlangıç koşulu.** Ana akıştaki gibi verilmiş, "Teslim bekleniyor" durumunda bir sipariş var. Panelde siparişin firmasına ait bir personel ya da firma yöneticisi hesabıyla giriş yapılmış. (Siparişi başka firmanın kullanıcısı göremez; dener ise 404 alır.)

**Adımlar.**

1. Panelde **Gönderiler** listesinde takip numarasıyla siparişi bulun ve **Kargo detayı** sayfasını açın.
2. **Ölçüm gir** formuna beyandan farklı bir değer yazın: örneğin 5 kg yerine **8 kg** (ek ücret) ya da **2 kg** (iade).
3. Kaydetmeden önce formun altında hesaplanan farkı görün, sonra kaydedin.
4. Müşteri sitesinde aynı takip numarasını yeniden sorgulayın.

**Beklenen sonuç.**

- Yeni fiyat, siparişle birlikte dondurulmuş tarifeyle `PriceCalculator` üzerinden yeniden hesaplanır. Gerçek ölçüm yüksekse ek ücret (`ExtraCharge`), düşükse karta sahte iade (`Refund`) ödeme kaydı oluşur ve **Ödemeler** bölümünde görünür.
- Sipariş "Teslim alındı" durumuna geçer; olay hem panelin **Hareketler** bölümüne hem müşterinin takip sayfasına düşer. Sonraki durumları (yolda, teslime hazır) simülasyon ilerletir.
- Aynı siparişi ikinci kez ölçmek 409 döner ve hiçbir şey yazmaz; iki personel aynı anda ölçse de çift fark ödemesi oluşmaz.

Başka alternatif durumlar: kapasitesi yetmeyen sefer aramada listelenmez, son yeri aynı anda iki sipariş isterse yalnız biri alır (gerçek SQL Server'da test edilir); pasif firmanın seferine sipariş 409 "Bu sefer artık satışta değil" döner.

## Örnek veri ve mock servisler

**Örnek verinin kaynağı.** Uygulama ilk açılışta boş veritabanını doldurur (`api/src/ObiKargo.Api/Data/Seed/`):

- 81 il ve 973 ilçe: gerçek, MIT lisanslı `turkey-neighbourhoods` paketinden (`Data/Seed/tr-geography.json`).
- 3 gerçek markadan 5 otobüs modeli; 10 kurgusal firma, her birinde 4 otobüs ve bir tarife; 44 istasyon, 13 güzergâh (`Data/Seed/SeedCatalog.cs`).
- Önümüzdeki 14 günün her biri için 40 sefer ve dört demo panel kullanıcısı.

**Mock servisler ve temsil ettikleri.**

| Mock | Neyi temsil ediyor | Hangi senaryoyu destekliyor |
| --- | --- | --- |
| Sahte ödeme (kart formu) | Ödeme sağlayıcısı. Hiçbir şey dışarı gönderilmez, kartın yalnız son dört hanesi saklanır; ölçüm farkında ek ücret ve iade de kayıt olarak yazılır | Sipariş, ölçüm farkı, otomatik iptal iadesi |
| Simülasyon arka plan işi (`Features/Simulation`) | Sitenin dışında olan dünya: diğer müşterilerin siparişleri, firmaların koltuk satışı (bagaj payını düşürür), otobüsün yol alması ve istasyona varması. Ayrıca 5 dakikada bir her güzergâha iki yönde yeni sefer ekler | Dolan kapasite, takip sayfasında ilerleyen durumlar, dolu bir panel |
| Kurgusal firmalar ve seferler | Gerçek firma ve sefer verisi (hackathon kuralı gereği kullanılamaz) | Arama ve panel |

Gerçek olan dış servisler: e-posta (Brevo SMTP), canlı destek modeli (z.ai GLM), hata izleme (Sentry), Cloudflare (DNS, tünel, e-posta Worker'ı ve yedek deposu).

## Yapılanlar

| Alan | Ne yapıldı | Kaynak |
| --- | --- | --- |
| Müşteri sitesi | Arama, sefer listesi, ödeme ve sigorta, onay, takip, Hakkımızda, İletişim, hukuk sayfaları; mobil uyumlu; Türkçe hata iletileri alanların altında | [`web/`](web/) |
| Yönetim paneli | Yetkiye göre menü; sefer, otobüs, tarife, firma, kullanıcı (rol değiştirme, parola sıfırlama), gönderiler ve gişede ölçüm, "gişeye getirilmeyenler" filtresi, günlük rapor, destek talepleri. Firma kullanıcısı yalnız kendi firmasını görür | [`admin/`](admin/) |
| Çekirdek | Segment bazlı kapasite (`Domain/Capacity/CapacityCalculator`), tarifeyle fiyat (`Domain/Pricing/PriceCalculator`), son yer için yarış güvenliği, ölçüm farkı, otomatik iptal, simülasyon | [`api/`](api/), [`docs/plan/00-ortak.md`](docs/plan/00-ortak.md) |
| Canlı destek AI ajanı | z.ai GLM-5.3-Flash; API içinden araç çağırarak takip numarası sorgular, çözemezse talep açar, model yanıt vermezse kural tabanlı yedek; destek uçlarında hız sınırı | `api/src/ObiKargo.Api/Features/Support/` |
| MCP ucu | Dış AI asistanlarına (Claude, Cursor vb.) iki salt okunur araç: `search_trips`, `track_shipment` | [docs/api/mcp.md](docs/api/mcp.md) |
| Mobil | Capacitor 8 ile web derlemesini saran Android ve iOS uygulaması; canlı API'ye bağlanır, Android geri tuşu ve çentikli ekran desteği | [mobile/README.md](mobile/README.md) |
| E-posta | Gönderene ve alıcıya ayrı yazılmış, markalı HTML ve düz metin onay e-postası. Brevo SMTP ile her adrese gider; `obikargo.co` alan adı Brevo'da kimliklendirildi (DKIM, DMARC `p=reject`). Gönderim sonucu siparişte ve panelde görünür. Yedek yol Cloudflare e-posta Worker'ı | [docs/deploy/canli-ortam.md#e-posta](docs/deploy/canli-ortam.md#e-posta), [`ops/email-worker/`](ops/email-worker/) |
| Sentry | API'de `Sentry.AspNetCore`; hatalar, izler ve metrikler. Kişisel veri (e-posta, telefon, kart) gönderilmez (`SendDefaultPii=false`). Beklenen ve yakalanan çakışmalar gürültü olmasın diye hata günlüğünden çıkarıldı. DSN canlıda sunucunun `.env` dosyasından gelir, boşsa Sentry tamamen kapalıdır | `api/src/ObiKargo.Api/Program.cs`, commit `24849b2` |
| Hukuk | Dört tam metin: KVKK Aydınlatma Metni, Mesafeli Satış Sözleşmesi, Taşıma Koşulları, Çerez Politikası. Ödemede dört zorunlu onay (ölçüm farkı onayı dahil), metinler ödeme adımında açılır pencerede okunur. API dördü olmadan siparişi reddeder | `web/src/content/legal.ts`, https://obikargo.co/kvkk |
| SEO | `lang="tr"`, sayfa başına başlık, açıklama, canonical ve Open Graph etiketleri, sayfa başına tek `h1`, `robots.txt`, `sitemap.xml` (9 adres), Organization JSON-LD | [`web/index.html`](web/index.html), [`web/public/`](web/public/) |
| GEO (üretken arama motorları) | `llms.txt` ile yapay zekâ asistanlarına sitenin ne olduğu, nasıl çalıştığı ve hangi sayfaların olduğu düz metinle anlatılır; `robots.txt` yapay zekâ tarayıcılarını engellemez; MCP ucu asistanların sefer arayıp gönderi sorgulamasını sağlar | [`web/public/llms.txt`](web/public/llms.txt) |
| Güvenlik | JWT ile panel girişi, izin anahtarlı uçlar, firma yalıtımı (başka firmanın kaydı 404), hız sınırı (dakikada 300 istek, girişte 10), HSTS, CSP, `X-Frame-Options`, Production'da Swagger kapalı | [docs/deploy/canli-ortam.md#sınırlar](docs/deploy/canli-ortam.md#sınırlar) |
| DevOps | GitHub Actions CI (API testleri, gerçek SQL Server testleri, web ve admin lint ve derleme, Docker imaj derlemesi); CI yeşilse sunucudaki self-hosted runner ile otomatik dağıtım ve canlı duman testi; Cloudflare Tunnel (sunucuda açık port yok); 15 dakikada bir çalışma denetimi ve e-posta uyarısı; gecelik veritabanı yedeği, site dışı kopya ve yapılmış bir geri yükleme tatbikatı | [`.github/workflows/`](.github/workflows/), [docs/deploy/canli-ortam.md](docs/deploy/canli-ortam.md) |
| Denetim | 28–29 Kasım gecesi AI destekli denetimlerde 41 eksik bulundu, her biri kanıtıyla kapatıldı | [docs/plan/eksik-raporu-2026-11-29.md](docs/plan/eksik-raporu-2026-11-29.md) |

## Kurulum ve başlatma

**Çalışma ortamı.**

| Parça | Teknoloji |
| --- | --- |
| `api/` | .NET 10 Web API, EF Core 10, SQL Server (canlıda ARM sunucu nedeniyle Azure SQL Edge), bellek önbelleği, API içinde arka plan işleri |
| `web/`, `admin/` | React 19, Vite 8, TypeScript (strict), Tailwind CSS 4, TanStack Query, React Router |
| `mobile/` | Capacitor 8 (Android, iOS) |
| Çalıştırma | Docker Compose; canlıda Oracle Cloud ARM sunucu, Cloudflare Tunnel |

Gerekenler: Docker, Node 22+ ve testler için .NET 10 SDK.

```bash
cp .env.example .env                    # yer tutucular; boş bırakılan dış servisler kapalı sayılır
docker compose up -d --build            # SQL Server + API: http://localhost:8080/swagger
cd web && npm ci && npm run dev         # müşteri sitesi: http://localhost:5173
cd admin && npm ci && npm run dev       # yönetim paneli: http://localhost:5174
```

Her şeyi konteynerde çalıştırmak için: `docker compose --profile full up -d --build` (web 8081, admin 8082).

**Örnek veri hazırlığı.** Elle bir şey yapmak gerekmez: API ilk açılışta migration'ları uygular ve seed verisini yükler (`Database:AutoMigrate`, `Database:Seed`), simülasyon da sefer ve sipariş üretmeye başlar. Sıfırdan başlamak için `docker compose down -v && docker compose up -d --build`.

**Dış servisler (isteğe bağlı).** `.env` içinde boş bırakılırsa uygulama yine açılır, ilgili özellik kapalı kalır:

| Değişken | Servis | Boşsa |
| --- | --- | --- |
| `ZAI_API_KEY` (`Llm:ApiKey`) | z.ai GLM, canlı destek | Destek kural tabanlı yedekle yanıt verir |
| `SMTP_*` ya da `CF_EMAIL_*` | Brevo SMTP ya da Cloudflare e-posta Worker'ı | E-posta yalnız günlüğe yazılır |
| `SENTRY_DSN` (`Sentry:Dsn`) | Sentry | Hata izleme kapalı |

**Testler.**

```bash
dotnet test api/ObiKargo.slnx                    # bellek içi SQLite, veritabanı gerektirmez
cd web && npm run lint && npm run build
cd admin && npm run lint && npm run build
```

Eşzamanlılık testleri gerçek SQL Server'da koşar (CI'da otomatik): `SQLSERVER_TEST_CONNECTION="<bağlantı dizesi>" dotnet test api/ObiKargo.slnx --filter Category=SqlServer`.

**Başlıca hazır kütüphane ve bileşenler.** ASP.NET Core ve EF Core, `Sentry.AspNetCore`, `MailKit` (SMTP), `ModelContextProtocol.AspNetCore` (resmî MCP C# SDK), JWT Bearer, Swashbuckle Swagger UI (yalnız yerelde), xUnit; React, Vite, Tailwind CSS, TanStack Query, React Router, `lucide-react` simgeleri, `openapi-typescript` (sözleşmeden TS tipleri), oxlint; Capacitor; Cloudflare Workers.

**Sözleşme.** API sözleşmesinin tek kaynağı [`docs/api/openapi.json`](docs/api/openapi.json); istemci tipleri `./scripts/export-openapi.sh` ile üretilir.

## Bilinen eksikler ve sınırlamalar

Bilerek kapsam dışı:

- Gerçek ödeme entegrasyonu, bilet satışı ve müşteri üyeliği yok; gerçek firma ve sefer verisi yok.
- Hukuk metinleri hackathon için yazıldı, avukat incelemesinden geçmedi.
- Sigortanın tazminat talebi akışı ve poliçe belgesi yok.
- Mobil uygulama mağazalarda değil; derleme yerelde yapılır, GitHub Actions'ta mobil işi yok.

Bilinen eksikler ve kabul edilen riskler:

- Sentry yalnız API'de var; web ve panele tarayıcı SDK'sı bağlı değil, önyüz hataları yalnız tarayıcı konsolunda görünür. Canlıdaki DSN'in olay aldığı Sentry panelinden ayrıca doğrulanmadı.
- E-posta: Brevo ücretsiz planı günde 300 posta gönderir (sipariş başına en çok iki). Cloudflare Worker yedek yolu ücretsiz planda yalnız doğrulanmış adreslere gönderebilir; Brevo'ya bu yüzden geçildi ve gerçek bir siparişin e-postası Brevo günlüğünde "Delivered" görüldü. Çalışma denetimi ve yedek uyarıları tek bir ekip adresine gider.
- SEO: `og:image` ve SSS için FAQPage JSON-LD yok; sunucu tarafı render ya da ön render yok (JavaScript çalıştırmayan botlar her sayfada ana sayfanın meta etiketlerini görür); bilinmeyen adres 200 döner.
- CI'da tarayıcı uçtan uca (E2E) testi yok; kritik yol dağıtım duman testiyle ve elle doğrulandı.
- Panel oturum belirteci `localStorage`'da (CSP ve HSTS ile daraltıldı); HttpOnly çerez demo sonrası.
- Canlı veritabanı Azure SQL Edge 1.0.7, Microsoft desteği sona erdi; ARM sunucuda SQL Server çalışmadığı için demo boyunca kaldı.
- Dağıtım runner'ı parolasız `sudo` ile çalışıyor, `main` dalı teknik olarak korunmuyor (doğrudan push ediliyor).
- Simülasyon 5 dakikada bir her güzergâha sefer ekler ve bu bilerek sınırsızdır; günler geçtikçe aramada sefer sayısı artar.
- Hız sınırı sayaçları bellekte tutulur, yeniden başlatmada sıfırlanır. Sunucunun tamamı giderse kendi denetimi de uyarı veremez; bağımsız bir dış denetçi yok.

Güncel açık liste: [docs/plan/acik-eksikler.md](docs/plan/acik-eksikler.md). Kararların gerekçeleri: [docs/plan/kararlar.md](docs/plan/kararlar.md).

## AI kullanımı

**Araçlar ve aşamalar.**

| Araç | Aşama | Ne için |
| --- | --- | --- |
| Claude Code | Planlama, geliştirme, test, iyileştirme | Kapsam ve kesme sırası, çekirdek API, panel ve web geliştirme, testler, bug taraması, eksik denetimi, bu README |
| Codex | Test ve iyileştirme | Kod inceleme ve denetim |
| OpenCode | Sunum | Sunum planı ve video kurgusu |
| z.ai GLM (GLM-5.3-Flash) | Ürünün içinde | Canlı destek asistanı; takip numarasını araçla sorgular |
| Gemini 4 Neon | Sunum | 10 saniyelik tanıtım videosu |

Çalışma biçimi: üç kişi, her biri kendi AI asistanıyla paralel çalıştı. Asistanlara bağlam repodaki [`CLAUDE.md`](CLAUDE.md) ve [`docs/plan/`](docs/plan/) dosyalarıyla verildi: kapsam, alan modeli, dosya sahipliği ve değişmez kurallar. Doğrulama ekipte kaldı: API sözleşmesi ve istemci tipleri betikle üretilir, her push'ta test, lint ve derleme koşar, yarış durumları gerçek SQL Server'da sınanır, kritik akışlar canlıda uçtan uca denendi.

**AI etkileşimleri.** Dört etkileşimin her biri görev, AI çıktısı, ekibin kararı ve doğrulama başlıklarıyla [docs/teslim/ai-etkilesimleri.md](docs/teslim/ai-etkilesimleri.md) içinde:

| # | Aşama | Konu | Kanıt |
| --- | --- | --- | --- |
| 1 | Geliştirme | Son boş yeri iki sipariş alamasın: SQLite testleri yeterli sayılmadı, gerçek SQL Server'da yarış testi CI'a eklendi | Commit `4774808`, `622d208`; CI işi `api-sqlserver` |
| 2 | Test | Site, panel, API ve mobilde bug taraması: 10 hata düzeltildi, 2 öneri gerekçesiyle reddedildi | Commit `329a113` |
| 3 | Geliştirme | Araç çağıran yapay zekâlı canlı destek ve salt okunur MCP ucu | Commit `c5740a6`, `f93eb0f`, `dd9d190`; MCP için 10 test |
| 4 | İyileştirme | Onay e-postası müşteriye gitmiyordu: testlerin yeşil olması yeterli sayılmadı, Brevo'ya geçildi | Commit `30c68fa`, `f490909`; Brevo günlüğünde "Delivered" |

## Repo haritası

| Yol | İçerik |
| --- | --- |
| `api/` | .NET 10 Web API ve testleri |
| `web/` | Müşteri sitesi |
| `admin/` | Yönetim paneli |
| `mobile/` | Android ve iOS uygulaması |
| `ops/email-worker/` | Cloudflare e-posta ve yedek Worker'ı |
| `scripts/` | Sözleşme dışa aktarımı, yedek, çalışma denetimi betikleri |
| `docs/teslim/` | Teslim belgeleri: sunum PDF'i, AI etkileşimleri |
| `docs/plan/` | Kapsam, alan modeli, üç kolun iş listeleri, kararlar, eksik raporları |
| `docs/deploy/canli-ortam.md` | Canlı ortamın işletme kılavuzu |
| `docs/api/` | OpenAPI sözleşmesi ve MCP ucu belgesi |
| `docs/sunum/` | İlk sunum destesinin ve açılış videosunun üretim betikleri |

## Katkı

Önce [`CLAUDE.md`](CLAUDE.md), sonra [`docs/plan/00-ortak.md`](docs/plan/00-ortak.md) ve kendi kol dosyanı oku. `main`'e doğrudan push edilir: önce testleri çalıştır. Her push canlıya dağıtılır ([`docs/deploy/canli-ortam.md`](docs/deploy/canli-ortam.md)).
