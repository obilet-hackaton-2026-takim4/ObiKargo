# Açık eksikler

Son denetim: 29 Kasım sabahı, `main @ 09c4d3c` ve canlı ortam üzerinden. Bir madde kapatılınca buradan silinmeli. Sahip sütunu planlardaki kolları gösterir. Tarihli tam rapor (kapatılanlar, kanıtlar, doğrulama komutları): `eksik-raporu-2026-11-29.md`.

28–29 Kasım'da kapatılanlar (ayrıntı commit geçmişinde): herkese onay e-postası (Brevo SMTP; `obikargo.co` alan adı Brevo'da kimliklendirildi, DNS'e iki DKIM CNAME ve bir doğrulama TXT kaydı yazıldı), SEO dosyaları ve yasal metinler, alıcı e-postası ve dördüncü onay, parola sıfırlama ve talep detay uçları, gerçek SQL Server'da eşzamanlılık testi, takip numarası çakışması, dağıtım duman testi, CI'da imaj derlemesi, HSTS, iki uygulamada TypeScript `strict`, çalışma denetimi, MCP ucu (`/api/public/mcp`, C14), yedeğin site dışı kopyası, panelde rol değiştirme ve parola sıfırlama, gönderi listesinde "Gişeye getirilmeyenler" filtresi, alıcıya yazılmış onay maili, çakışma loglarının düzeyi, CI maliyeti (beş iş; belge push'ları atlanır), denetimin dağıtım sırasında kendini atlaması, sayfa bazlı canonical, izleme ve site dışı kopyanın sunucu cron'una alınması (`scripts/uptime-check.sh` 15 dakikada bir koşuyor, kesintide Brevo üzerinden uyarı postası atıyor — canlıda sınandı; `scripts/backup-offsite.sh` gecelik arşivi Worker'ın KV deposuna kopyalıyor — canlıda sınandı; GitHub `schedule` olayı bu depoda düzensiz tetiklendiği için cron asıl yol), düz http'nin nginx'de 301 ile https'ye yönlendirilmesi (`CF-Visitor`), ölçüm ve manuel durum geçişlerinde transaction içi atomik durum claim'i (eşzamanlı çift ölçüm artık çift ödeme/olay üretemez), Sentry DSN'in doldurulması (sunucudaki `.env`; compose `Sentry__Dsn`'e eşliyor — konteynerde dolu).

## Dış bilgi ya da karar gerektirenler

| # | Eksik | Kanıt | Ne gerekiyor | Sahip |
| --- | --- | --- | --- | --- |
| 1 | Gişeye getirilmeyen gerçek sipariş `Paid` kalır. Panelde artık "Gişeye getirilmeyenler" filtresiyle bulunur; iptal elle yapılır | `GET /api/admin/shipments?notDroppedOff=true`; `Paid` alan modelinde "kargo henüz istasyona getirilmedi" demek | Karar: sefer kalktıktan sonra otomatik iptal mi, olduğu gibi mi | A |
| 2 | Sunucudaki runner parolasız `sudo` ile çalışıyor; `main` GitHub'da teknik olarak korunmuyor | `docs/deploy/canli-ortam.md` | Karar. Öneri: demodan önce dokunma | Taylan |
| 3 | Swagger arayüzü ve OpenAPI belgesi canlıda herkese açık | `https://obikargo.co/swagger/index.html` 200 dönüyor; C13 "canlıda kapalı ya da korumalı" derdi | Karar: kapatılsın mı, koruma altına alınsın mı, açık mı kalsın | C |
| 4 | Ödeme sayfası yenilenince seçilen sefer kayboluyor | `PaymentPage.tsx` seçimi `location.state` ile alıyor; B planındaki "Bilinen eksik" satırı hâlâ geçerli | Seferi ve arama parametrelerini adres çubuğuna taşıma | B |
| 5 | Alıcının e-postası siparişte saklanmıyor; panelde görünmüyor | `receiver.email` yalnız onay mailinde kullanılıyor | Şemada alan; şemanın sahibi A | A |
| 6 | **E-posta gönderilemeyince sipariş üzerinde izi yok.** SMTP'ye verilemeyen posta log'a düşer; Brevo'nun sonradan düşürdüğü bir posta (geçersiz adres gibi) ise yalnız Brevo panelinde görünür. Müşteriye, sipariş yanıtına ya da panele "iletilemedi" bilgisi düşmez | `OrderBookingService` yalnız loglar; `OrderConfirmation` yanıtı e-posta taşımaz | Sözleşmeye bir alan (örneğin `confirmationEmail`), onay sayfasına tek cümle; isteğe bağlı Brevo webhook'u | A + B |

## Küçük artıklar

- Hata ekranı (`RouteErrorFallback`) canonical etiketi yazmıyor; JavaScript çalıştırmayan tarayıcılar hiçbir sayfada görmüyor.
- MCP'ye bozuk argüman gelince SDK bunu Error düzeyinde logluyor; Sentry'de görünür.
- Takip numarası çakışmasında `Microsoft.EntityFrameworkCore.Database.Command` altında bir Error satırı kalıyor (nadir).
- El ile alınan bir yedek, gece yedeğinin alınmadığını 24 saate kadar gizler.
- GitHub'ın `schedule` tetikleyicisi bu depoda düzensiz çalışıyor (ilk kendiliğinden koşu 29 Kasım 01:25 UTC; önceki dört saatlik yuva hiç koşmadı). Birincil denetim ve yedek sunucunun kendi cron'unda; `Uptime` ve `Off-site backup` iş akışları yedek yol.
- Gece zinciri 29 Kasım gecesi otomatik olarak çalıştı (01:30 UTC yedek, 02:41 UTC site dışı kopya). Sunucunun tamamı giderse onun cron'u da uyaramaz; dışarıdan bakan bir denetçi yok.
- Çalışma denetimi ve yedek uyarıları yalnız `taylanekin01@gmail.com` adresine gider (Cloudflare işçisi yalnız hesapta doğrulanmış adreslere ulaştırır).
- Cloudflare DNS'teki üç Brevo kaydı (kökte `brevo-code` TXT, `brevo1._domainkey` ve `brevo2._domainkey` CNAME) silinmemeli: `obikargo.co` için DMARC `p=reject`, alan adı Brevo'da bu kayıtlarla kimlikleniyor.
- `scripts/uptime-check.sh` bash 5.2 ve sonrasında HTML kaçışını yanlış üretir (`&lt;` yerine `<lt;`); sunucu 5.1.16'dadır. `shopt -u patsub_replacement` ile düzeltilir.
- Onay postasının düz metin sürümü yok; yalnız HTML gönderiliyor.
- `web/README.md`'nin ilk paragrafı projeyi hâlâ "iskelet" diye tanıtıyor.
- Panel oturum belirteci `localStorage`'da tutuluyor (`admin/src/auth/session.ts`); hiçbir adreste `Content-Security-Policy` başlığı yok.
- Canlı sunucuda ve CI'da SQL Server imajı `mcr.microsoft.com/mssql/server:2022-latest` kayan etiketiyle çekiliyor; sürüm sabit değil.
- `docs/plan/00-ortak.md` sözleşme tablosunda 8 uç hâlâ "Örnek veri" diyor; uçlar gerçekte gerçek veriye bağlı. Plan dosyalarındaki "Hazır olanlar" bölümleri de bayatladı.
- CI'da gerçek tarayıcı E2E testi yok; kullanıcı arayüzü akışları yalnızca dağıtım sonrası duman testiyle örtülüyor.
