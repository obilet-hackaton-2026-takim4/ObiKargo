# Açık eksikler

Son denetim: 2026-11-28 akşamı, `main @ cfd6277` ve canlı ortam üzerinden. Bir madde kapatılınca buradan silinmeli. Sahip sütunu planlardaki kolları gösterir; "dış bilgi" olanlar elle bir girdi gerektirir.

## Demoyu doğrudan etkileyen

| # | Eksik | Kanıt | Ne gerekiyor | Sahip |
| --- | --- | --- | --- | --- |
| 1 | **Onay e-postası müşteriye gitmiyor.** Cloudflare'deki e-posta işçisi `E_RECIPIENT_PLAN_RESTRICTED` (502) dönüyor; E-posta Yönlendirme yalnız doğrulanmış hedef adreslere gönderir. Sipariş geri alınmıyor, müşteri onay alamaz | Canlıda gerçek siparişle denendi; sunucu `.env` içinde `SMTP_HOST` boş | Dış bilgi: bir e-posta sağlayıcısının SMTP bilgisi. Sunucudaki `.env` dosyasına `SMTP_HOST`, `SMTP_PORT`, `SMTP_USER`, `SMTP_PASSWORD`, `SMTP_FROM` yazılır, `docker compose up -d api`; kod otomatik olarak `SmtpEmailSender`'a geçer | C |
| 2 | **SEO dosyaları yer tutucu alan adını gösteriyor**: `robots.txt`, `sitemap.xml`, `llms.txt`, `index.html` içinde `obikargo.example` | `web/` altında 28 eşleşme, canlıda da aynı | `obikargo.co` ile değiştirilmeli | B |
| 3 | **Yasal metinler örnek metin** (KVKK, mesafeli satış, taşıma koşulları, çerez politikası) | `web/src/content/legal.ts`: 99 satır, 5 "örnek metin" uyarısı | Gerçek metinler | B |

## İşlevsel açık

| # | Eksik | Kanıt | Ne gerekiyor | Sahip |
| --- | --- | --- | --- | --- |
| 4 | **Alıcıya e-posta yok.** Plan A6 alıcı ve gönderen diyor | `ReceiverInput` içinde e-posta alanı yok | Sözleşmeye alan (`receiver.email`), göndericiye ikinci alıcı, arayüze alan | A + B |
| 5 | **Ölçüm farkı için dördüncü onay kutusu yok** | `AcceptancesInput` üç alanlı | Sözleşmeye alan ve arayüze kutu; ikisi aynı anda | A + B |
| 6 | **Parola değiştirme ya da sıfırlama ucu yok.** Unutulan parola = kullanıcıyı yeniden oluşturma | Sözleşmede kullanıcı uçları: liste, oluştur, aktiflik, roller | `PUT /api/admin/users/{id}/password` benzeri bir uç | C |
| 7 | C14 MCP ucu başlanmadı ("zaman kalırsa") | Kodda MCP geçmiyor | Plan kararı | C |
| 8 | Talep detay ucu yok (liste ve güncelleme var) | Sözleşmede `tickets` ve `tickets/{id}` (yalnız `PUT`) | Küçük | C |
| 9 | Gişeye hiç getirilmeyen gerçek sipariş `Paid` kalır ve kapasiteyi tutar; yalnız panelde iptal bırakır | Simülasyon yalnız kendi ürettiği siparişleri ilerletiyor | Tasarım kararı: otomatik iptal ya da olduğu gibi | A |

## Sağlamlık ve sınama

| # | Eksik | Kanıt | Ne gerekiyor | Sahip |
| --- | --- | --- | --- | --- |
| 10 | **"Son yeri iki sipariş alamaz" yolu gerçek veritabanında hiç sınamanmadı.** Testler rowversion'ı kapatıyor | `TestSupport.cs`: `IsConcurrencyToken(false)` | CI'da gerçek SQL Server konteyneriyle (GitHub runner'ları amd64) koşan bir bütünleme testi | C (CI) + A (test) |
| 11 | Takip numarası çakışması yakalanmıyor; aynı anda aynı numara seçilirse 500 | `OrderBookingService`'te `DbUpdateException` yakalama yok | Benzeri eşzamanlılık yakalama; nadir | A |
| 12 | Deploy yalnız `/health`'e bakıyor; CI Docker imajı derlemiyor | `deploy.yml`, `ci.yml` | Dağıtımdan sonra birkaç uç için duman testi; CI'da imaj derlemesi | C |
| 13 | TypeScript `strict` iki uygulamada da kapalı | `web/tsconfig.app.json`, `admin/tsconfig.app.json` | Açınca çıkan type hatalarını düzeltmek | B / C |
| 14 | HSTS başlığı yok | API ve nginx yapılandırmalarında `Strict-Transport-Security` geçmiyor | Cloudflare kenarında ya da nginx'te başlık | C |

## İşletme

| # | Eksik | Kanıt | Ne gerekiyor | Sahip |
| --- | --- | --- | --- | --- |
| 15 | **Yedekler yalnız sunucunun kendi diskinde**; ilk zamanlanmış çalışma henüz olmadı (gece 04:30) | `~/obikargo-backups`: 2 elle alınmış arşiv; crontab'da 1 satır | Dış kopya (başka makine ya da nesne deposu); ilk otomatik çalışmayı doğrulamak | C |
| 16 | Sunucudaki runner parolasız `sudo` ile çalışıyor; `main` GitHub'da teknik olarak korunmuyor | `docs/deploy/canli-ortam.md` | Karar | Taylan |
| 17 | Site kesilirse kimseye haber vermiyor | Uptime izleme yok | İzleme ve uyarı | C |
