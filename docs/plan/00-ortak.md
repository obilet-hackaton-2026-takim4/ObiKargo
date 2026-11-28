# Ortak bağlam

Bu dosya üç kolun da bilmesi gerekenleri tutar. Kendi işlerin için kol dosyana bak.
Planın tamamı: https://claude.ai/artifact/NcN8CsXEJqmoraUMasW3oq

## Ürün

Müşteri nereden nereye, hangi gün ve kaç kg/desi göndereceğini seçer. Sistem o gün iki şehirden doğru sırayla geçen ve bagajında yer olan seferleri listeler. Müşteri bir sefer seçer, dummy ödeme ekranında sözleşmeleri onaylayıp öder ve bir takip numarası alır. Kargoyu kalkış istasyonuna götürür. Firma kargoyu tartıp ölçer, gerçek değeri panele girer, fark varsa ek ücret ya da iade oluşur. Müşteri gönderisini takip numarasıyla ya da canlı destek penceresinden sorgular.

Yönetim panelini iki kitle kullanır: tüm firmaları gören site yöneticileri ve yalnızca kendi firmasını gören firma kullanıcıları.

## Kesme sırası

Süre daralırsa alttan yukarı kesilir. Omurga kesilmez.

| Katman | İçerik |
| --- | --- |
| 1. Omurga | Arama, sefer listesi, dummy ödeme ve yasal onaylar, takip numarası, gönderi sorgulama. Segment bazlı kapasite, tarife ile fiyat, simülasyon job'u. Admin girişi ve yetki, kargo kabul, gerçek ölçüm ve fiyat farkı. |
| 2. Tamamlayıcı | Firma: sefer, otobüs, tarife yönetimi. Site yöneticisi: firmalar, kullanıcılar, günlük rapor. Canlı destek, talep açma. Satın alım e-postası, Sentry, cache. |
| 3. Cila | KVKK ve sözleşme sayfaları, Hakkımızda, İletişim, footer, temel SEO ve GEO. GitHub Actions ile otomatik dağıtım. |
| 4. Zaman kalırsa | Mobil uygulama (Capacitor). Sigorta gibi ek satışlar. Dış AI asistanları için MCP ucu. |

Bilinçli olarak yok: gerçek ödeme entegrasyonu, bilet satışı, müşteri üyeliği, gerçek firma ya da sefer verisi.

## Kontrol noktaları

1. Arama, ödeme ve takip gerçek API ile uçtan uca çalışır.
2. Demo sunucusuna ilk dağıtım yapılmıştır, üç kol bir arada çalışır.
3. Özellik dondurma: bundan sonra yalnızca hata düzeltilir.

Her kontrol noktasında herkes `main`'i çeker ve aynı şeyi çalıştırır.

## Alan modeli

### Sefer, durak, segment

Bir sefer (`Trip`) sıralı duraklardan (`TripStop`, `Sequence` 0'dan başlar) oluşur. Ardışık iki durak arası bir segmenttir (`TripSegment`, `Sequence` başladığı durağın sırasıdır). İstanbul, Bolu, Ankara seferinde İstanbul'dan Bolu'ya giden kargo yalnızca 0. segmenti doldurur.

### Kapasite

```
boş(segment) = otobüsün bagaj kapasitesi - satılan koltuk x yolcu bagaj payı - o segmentteki kargo
```

- Kg ve desi ayrı ayrı hesaplanır, ikisi de sığmalıdır.
- Bir yolculuğun boş kapasitesi, bindiği duraktan indiği durağa kadarki segmentlerin en küçüğüdür.
- Yolcu bagaj payı ayardan gelir: `Capacity:PassengerLuggageKg` (25) ve `Capacity:PassengerLuggageDesi` (30).
- Bilet satmıyoruz. Koltuk doluluğunu (`TripSegment.SoldSeats`) simülasyon job'u oynatır.
- Kod: `Domain/Capacity/CapacityCalculator`. Başka yerde yeniden yazılmaz.

### Fiyat

```
ücrete esas birim = max(kg, desi)
fiyat = BaseFee + birim x PricePerUnit + birim x mesafeKm x PricePerUnitKm
```

- Tarifeyi (`Tariff`) firma girer. Firma başına bir aktif tarife vardır.
- Sipariş anındaki oranlar siparişe kopyalanır (`Order.TariffBaseFee` vb.). Ölçüm sonrası yeniden hesap bu kopyayla yapılır, güncel tarifeyle değil.
- Fark = gerçek fiyat - beyan fiyatı. Artıysa `ExtraCharge`, eksiyse `Refund` (karta dummy iade), sıfırsa hiçbir şey.
- Kod: `Domain/Pricing/PriceCalculator`.

### Sipariş durumları (`OrderStatus`)

| Değer | Arayüzde | Ne zaman |
| --- | --- | --- |
| `Paid` | Teslim bekleniyor | Ödeme alındı, kargo henüz istasyona getirilmedi |
| `Accepted` | Teslim alındı | Firma kargoyu aldı ve gerçek ölçümü girdi |
| `InTransit` | Yolda | Sefer kalktı |
| `ReadyForPickup` | Teslime hazır | Varış istasyonuna ulaştı |
| `Delivered` | Teslim edildi | Alıcı teslim aldı |
| `Cancelled` | İptal edildi | |

Takip sayfasındaki olaylar `ShipmentEvent` satırlarıdır. Her olayın istasyonu vardır, il ve ilçe oradan gelir. Olay saatleri seferin durak saatleriyle tutarlı olmalıdır.

### Kimlikler

- Takip numarası: `OBK` + 10 rakam, örnek `OBK2611280001`. Büyük küçük harf duyarsız aranır.
- Destek talebi numarası: `DT-` + 6 rakam.
- Para birimi her yerde `TRY`.

### Tablolar

| Grup | Tablolar |
| --- | --- |
| Coğrafya | `Cities` (81), `Districts` (973), `Stations` |
| Filo | `Companies`, `BusModels`, `Buses`, `Tariffs` |
| Sefer | `Trips`, `TripStops`, `TripSegments` |
| Satış | `Customers`, `Orders`, `Cargos`, `Payments` |
| Takip ve destek | `ShipmentEvents`, `SupportTickets` |
| Yetki | `AdminUsers`, `Roles`, `Permissions`, `RolePermissions`, `AdminUserRoles` |

`Trip.IsSimulated` ve `Order.IsSimulated`, job'un ya da seed'in ürettiği kayıtları işaretler.

## Yetki

- Giriş: `POST /api/admin/auth/login`. Yanıttaki `accessToken` sonraki isteklerde `Authorization: Bearer ...` olarak gönderilir.
- `AdminUser.CompanyId` boşsa kullanıcı site yöneticisidir.
- Uçlar izin anahtarıyla korunur: `[HasPermission(Permissions.TripsManage)]`. Yalnızca site yöneticisine açık uçlarda ayrıca `[SiteAdminOnly]` vardır.
- Panel menüsünü `GET /api/admin/auth/me` yanıtındaki `permissions` listesinden çizer. İzni olmayan menüyü ve ekranı hiç görmez.

| Rol | İzinler |
| --- | --- |
| `SiteAdmin` | Hepsi |
| `CompanyAdmin` | `trips.view`, `trips.manage`, `buses.manage`, `tariffs.manage`, `shipments.view`, `shipments.measure`, `reports.view`, `users.manage`, `tickets.view`, `tickets.manage` |
| `CompanyStaff` | `trips.view`, `shipments.view`, `shipments.measure` |

Demo kullanıcıları (seed). Parolalar yalnızca geliştirme içindir, sunucuda `.env` ile değiştirilir:

| E-posta | Parola | Rol |
| --- | --- | --- |
| `admin@obikargo.test` | `Admin123!` | Site yöneticisi |
| `firma@obikargo.test` | `Firma123!` | 1. firmanın yöneticisi |
| `personel@obikargo.test` | `Firma123!` | 1. firmanın gişe personeli |
| `firma2@obikargo.test` | `Firma123!` | 2. firmanın yöneticisi (firma yalıtımını denemek için) |

## Sözleşme

Tek kaynak `docs/api/openapi.json`. Çalışan API'de Swagger: yerelde `http://localhost:8080/swagger`, canlıda `https://obikargo.co/swagger`.

| Uç | Sahip | Şu an |
| --- | --- | --- |
| `GET /api/public/cities`, `/cities/{id}/districts`, `/stations` | A | Gerçek |
| `GET /api/public/trips/search` | A | Örnek veri |
| `POST /api/public/orders` | A | Örnek veri (doğrulama gerçek) |
| `GET /api/public/tracking/{trackingNumber}` | A | Örnek veri, yalnızca `OBK2611280001` |
| `POST /api/public/support/chat`, `/support/tickets` | C | Örnek veri |
| `POST /api/admin/auth/login`, `GET /api/admin/auth/me` | C | Gerçek |
| `/api/admin/trips`, `buses`, `bus-models`, `tariffs` | C | Örnek veri (yetki gerçek) |
| `/api/admin/shipments`, `/shipments/{id}/measure`, `/shipments/{id}/status` | C | Örnek veri (yetki gerçek) |
| `/api/admin/reports/daily`, `companies`, `users`, `roles`, `tickets` | C | Örnek veri (yetki gerçek) |

"Örnek veri" dönen uçlar `Features/Shared/SampleData.cs` dosyasını kullanır ve kodda `TODO(A)` ya da `TODO(C)` ile işaretlidir. Şekil sözleşmedir: örnek veriyi gerçeğiyle değiştirirken yanıtın şeklini değiştirme.

Sözleşmeyi değiştirmen gerekirse: DTO'yu değiştir, `./scripts/export-openapi.sh` çalıştır, `web` ve `admin` derleniyor mu bak, hepsini aynı PR'a koy.

## Kollar arası temas noktaları

| Konu | Kim yazar | Kim kullanır |
| --- | --- | --- |
| Fiyat hesabı (`PriceCalculator`) | A (hazır) | C, ölçüm ucunda |
| Rezervasyonu ölçüme göre düzeltme (segmentlerdeki kg/desi) | A, `Features/Orders` içinde bir servis | C, ölçüm ucunda |
| Gönderi sorgulama servisi | A, `Features/Tracking` içinde bir servis | C, canlı destek aracında |
| Arama önbelleğini düşürme (`ISearchCache.InvalidateTrip`) | A, sipariş ve ölçümde çağırır | C, admin bir seferin durumunu, saatini ya da otobüsünü değiştirince |
| E-posta gönderimi (`IEmailSender`) | C (SMTP uygulaması) | A, sipariş sonrası |
| Canlı destek penceresi | B (arayüz) | C'nin `/support/chat` ucunu çağırır |
| Menü ve izin anahtarları | C | `Domain/Identity.cs` ile `admin/src/auth/permissions.ts` aynı kalmalı |

## Ortam

| Ne | Değer |
| --- | --- |
| API | `http://localhost:8080`, Swagger `/swagger`, sağlık `/health` |
| Web (Vite) | `http://localhost:5173`, `/api` isteklerini API'ye iletir |
| Admin (Vite) | `http://localhost:5174`, `/api` isteklerini API'ye iletir |
| SQL Server | `localhost,1433`, kullanıcı `sa`, veritabanı `ObiKargo` |
| Tam yığın | `docker compose --profile full up -d --build`: web 8081, admin 8082 |
| Canlı ortam | `https://obikargo.co` (müşteri sitesi), `https://admin.obikargo.co` (panel), `https://obikargo.co/health`, API dokümantasyonu `https://obikargo.co/swagger`. `main`'e her push'ta otomatik dağıtılır. Bkz. `docs/deploy/canli-ortam.md` |

Ayar anahtarları (ortam değişkeninde `:` yerine `__`): `ConnectionStrings:Default`, `Database:AutoMigrate`, `Database:Seed`, `Jwt:SigningKey`, `Capacity:*`, `Search:CacheSeconds` (30, 0 kapatır), `Simulation:Enabled`, `Simulation:IntervalSeconds`, `Simulation:OrdersPerTick`, `Simulation:RandomTripSeconds` (300, 0 kapatır), `Seed:SiteAdminPassword`, `Seed:CompanyUserPassword`, `Llm:BaseUrl`, `Llm:ApiKey`, `Llm:Model`, `Smtp:*`, `Sentry:Dsn`, `Cors:AllowedOrigins`, `RateLimit:Enabled`, `RateLimit:GeneralPerMinute`, `RateLimit:LoginPerMinute`, `RateLimit:SupportPerMinute`.

`Llm:ApiKey`, `Smtp:Host` ve `Sentry:Dsn` boşken ilgili özellik kapalı sayılır. Uygulama bu yüzden açılışta çökmemelidir.

## Seed verisi

Uygulama `Database:Seed=true` ile açıldığında boş veritabanını doldurur ve her açılışta eksikleri tamamlar:

- 81 il ve 973 ilçe (`Data/Seed/tr-geography.json`, kaynak: MIT lisanslı `turkey-neighbourhoods` paketi).
- 44 istasyon, 13 güzergâh (`Data/Seed/SeedCatalog.cs`).
- 10 kurgusal firma, her birinde 4 otobüs ve bir aktif tarife. 3 markadan 5 otobüs modeli.
- Önümüzdeki 14 günün her biri için 40 sefer: her firma iki güzergâhı iki yönde günde bir kez çalıştırır.
- Roller, izinler ve yukarıdaki dört demo kullanıcı.

Sıfırdan başlamak için: `docker compose down -v && docker compose up -d --build`.
