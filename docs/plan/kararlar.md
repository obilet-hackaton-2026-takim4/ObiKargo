# Karar günlüğü

Sözleşmeyi, şemayı ya da iş bölümünü etkileyen her karar buraya tek satır olarak eklenir. En yeni satır en üsttedir ve çelişki halinde o geçerlidir.

| Tarih | Karar | Kim |
| --- | --- | --- |
| 2026-11-28 | Talep detayı: `GET /api/admin/tickets/{id}` listeyle aynı `TicketDto`'yu döner (`tickets.view` izni). Görünürlük listesiyle aynı: firmaya bağlı talepler o firmanın kullanıcılarına ve site yöneticisine, firmaya bağlı olmayan talepler yalnız site yöneticisine açıktır; görünmeyen talep 404 ("Talep bulunamadı"). | Taylan |
| 2026-11-28 | Panel kullanıcısının parolası sonradan değiştirilir: `PUT /api/admin/users/{id}/password`, gövde `newPassword` (zorunlu, en az 8, en fazla 200 karakter), başarılı yanıt 204. Eski parola istenmez; bu bir yönetici sıfırlamasıdır. Firma kullanıcısı yalnız kendi firmasının kullanıcısının parolasını değiştirir; başka firmanın kullanıcısına ya da site yöneticisine yaptığı istek 404. Parola token'ın parçası olmadığı için kullanıcının elindeki token'lar geçerli kalır. | Taylan |
| 2026-11-28 | Kullanıcının rolleri sonradan değiştirilebilir: `PUT /api/admin/users/{id}/roles` (oluşturmadaki sınırlar geçerli; başka firmanın kullanıcısı 404). Rol ya da aktiflik değişince kullanıcının eski token'ı bir sonraki istekte reddedilir (401, yeniden giriş gerekir). | Taylan |
| 2026-11-28 | Sefer aramasında `date` zorunlu: eksikse 400 (`Date`). Sipariş, pasif firmanın ya da pasif otobüsün seferini reddeder (409 "Bu sefer artık satışta değil"); arama gibi. Simülasyonun koltuk satışı o seferin arama önbelleğini düşürür. | Taylan (A'nın kodunda küçük düzeltme) |
| 2026-11-28 | Ölçüm öncesi fiyat farkı: `POST /api/admin/shipments/{orderId}/measure/preview` ölçümle aynı yanıtı (`MeasureResponse`) döner, hiçbir şey yazmaz. Aynı kurallar: firma dışı 404, yalnız `Paid` ( değilse 409), kg/desi 400. Panel formu farkı kaydetmeden buradan gösterebilir. | Taylan |
| 2026-11-28 | Admin paneli arayüzü (tüm ekranlar ve yeni tasarım) Tufan'ın thread'inde yapılıyor. C7 (admin tarafı), C10 ve C11 uçları gerçek: `GET /api/admin/dashboard` (izne göre bölümlenen özet), `GET /api/admin/trips/route-templates`, `PUT /api/admin/companies/{id}`, `PUT /api/admin/users/{id}/active`; talep listesine `search` ve `companyId` filtreleri eklendi. Var olan alan kaldırılmadı. | Tufan |
| 2026-11-28 | Canlıda API dokümantasyonu herkese açık: `https://obikargo.co/swagger` ve `https://obikargo.co/openapi/v1.json`. API, ters vekilin ilettiği `X-Forwarded-Proto` ve `X-Forwarded-Host` başlıklarını okur; belge kendini çağrılan origin olarak tanıtır. Sözleşme dosyası değişmedi. | Taylan |
| 2026-11-28 | Canlı ortam: `obikargo.co` (müşteri sitesi), `admin.obikargo.co` (panel), `https://obikargo.co/health`. Sunucuya giriş yalnız Cloudflare Tunnel ile, gelen port açılmaz. `main`'e her push otomatik dağıtılır (sunucudaki self-hosted runner; PR açılmaz). Canlıda veritabanı Azure SQL Edge (ARM'da yerel); SQL Server'ın ARM imajı yok. Bkz. `docs/deploy/canli-ortam.md`. | Taylan |
| 2026-11-28 | C4 manuel durum geçişleri sözleşmedeki setle sınırlı: `ReadyForPickup → Delivered`, `Paid`/`Accepted → Cancelled`. `InTransit` ve `ReadyForPickup` simülasyondan gelir; `LoadedOnBus` elle işaretlenmez. | Taylan |
| 2026-11-28 | MCP ucu "zaman kalırsa" katmanında. Destek botu MCP olmadan, backend içindeki doğrudan araç çağrısıyla çalışır. | Tufan |
| 2026-11-28 | Gerçek ölçüm beyandan düşükse karta dummy iade kaydı (`Payment.Type = Refund`), yüksekse ek ücret (`ExtraCharge`). | Tufan |
| 2026-11-28 | Mobil uygulama ve sigorta gibi ek satışlar "zaman kalırsa" katmanında. Web mobil öncelikli responsive olacak. | Tufan |
| 2026-11-28 | Müşteri üyeliği yok, misafir sipariş. Gönderi takip numarasıyla bulunur. | Tufan |
| 2026-11-28 | Tek .NET API, iki React uygulaması (web, admin). Admin için ayrı backend yok. | Tufan |
| 2026-11-28 | Kollar: A çekirdek (Tufan), B web ve mobil (Hakan), C sunucu, admin ve DevOps (Taylan). | Tufan |
| 2026-11-28 | Seed: 3 gerçek otobüs markasından 5 model, 10 kurgusal firma. | Tufan |
| 2026-11-28 | Demo, ekibin bulut sunucusunda Docker Compose ile çalışır. E-posta sağlayıcısını ekip ayarlar. | Tufan |
