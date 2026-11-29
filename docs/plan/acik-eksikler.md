# Açık eksikler

Son denetim: 29 Kasım 2026, düzeltme dalgası `main`'e gönderilip canlıda doğrulandı. Bir madde kapatılınca buradan silinmeli. Sahip sütunu planlardaki kolları gösterir. Tarihli tam rapor (kapatılanlar, kanıtlar, doğrulama komutları): `eksik-raporu-2026-11-29.md`.

28–29 Kasım'da ve 29 Kasım düzeltme dalgasında kapatılanlar: onay e-postaları, SEO/yasal metinler, müşteri ve admin akışları, eşzamanlılık/takip numarası hataları, CI/deploy/yedek/izleme, HSTS/CSP ve Cloudflare Analytics izinleri, Production Swagger kapısı, HTTP→HTTPS, ödeme URL durumu, Sentry DSN, düz metin posta, cron yedek damgası, imaj etiketleri ve plan dokümanı durumu. Ayrıntı ve kanıt: `eksik-raporu-2026-11-29.md` ve commit geçmişi.

## Dış bilgi ya da karar gerektirenler

| # | Eksik | Kanıt | Ne gerekiyor | Sahip |
| --- | --- | --- | --- | --- |
| 1 | Gişeye getirilmeyen gerçek sipariş `Paid` kalır. Panelde artık "Gişeye getirilmeyenler" filtresiyle bulunur; iptal elle yapılır | `GET /api/admin/shipments?notDroppedOff=true`; `Paid` alan modelinde "kargo henüz istasyona getirilmedi" demek | Karar: sefer kalktıktan sonra otomatik iptal mi, olduğu gibi mi | A |
| 2 | Sunucudaki runner parolasız `sudo` ile çalışıyor; `main` GitHub'da teknik olarak korunmuyor | `docs/deploy/canli-ortam.md` | Karar. Öneri: demodan önce dokunma | Taylan |
| 3 | Alıcının e-postası siparişte saklanmıyor; panelde görünmüyor | `receiver.email` yalnız gönderim anında kullanılıyor | Şemada alan; şemanın sahibi A | A |
| 4 | **E-posta gönderilemeyince sipariş üzerinde izi yok.** SMTP'ye verilemeyen posta log'a düşer; Brevo'nun sonradan düşürdüğü bir posta ise yalnız Brevo panelinde görünür. Müşteriye, sipariş yanıtına ya da panele "iletilemedi" bilgisi düşmez | `OrderBookingService` yalnız loglar; `OrderConfirmation` yanıtı e-posta taşımaz | Sözleşmeye bir alan ve onay sayfasına kısa bildirim; isteğe bağlı Brevo webhook'u | A + B |

## Küçük artıklar

- GitHub `schedule` tetikleyicisi düzensiz çalışıyor; denetim ve site dışı kopya için sunucu cron'u birincil, GitHub iş akışları yedek yol.
- Çalışma denetimi ve yedek uyarıları tek adrese gider; Cloudflare ücretsiz planında rastgele alıcıya e-posta gönderilemiyor.
- Sunucunun tamamı giderse onun cron'u da uyaramaz; dışarıdan bakan bağımsız bir denetçi yok.
- Admin belirteci hâlâ `localStorage`'da saklanıyor (`admin/src/auth/session.ts`); CSP başlıkları eklendi ancak XSS'e karşı `HttpOnly` çerez kadar koruma sağlamaz.
- Canlı sunucu Azure SQL Edge 1.0.7 kullanıyor; bu son sürüm sabitlenmiş olsa da ürün EOL. ARM uyumlu desteklenen veritabanına geçiş ayrıca tasarlanmalı.
- CI'da gerçek tarayıcı E2E testi yok; kullanıcı akışları derleme/lint ve dağıtım duman testleriyle sınırlı.
- Site dışı yedek kopyası boyut/sağlama toplamıyla doğrulandı; yalıtılmış bir ortamda tam veritabanı geri yükleme tatbikatı henüz yapılmadı.
- MCP `McpServer` kategorisi `Critical` düzeyinde: bozuk argüman gürültüsüyle aynı kategorideki gerçek araç yığın izleri de Sentry'ye gitmez; çağıran yine hata sonucu alır.
