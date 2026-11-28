# Açık eksikler

Son denetim: 29 Kasım sabahı, `main @ 2fc0f71` ve canlı ortam üzerinden. Bir madde kapatılınca buradan silinmeli. Sahip sütunu planlardaki kolları gösterir.

28–29 Kasım'da kapatılanlar (ayrıntı commit geçmişinde): herkese onay e-postası (Brevo SMTP; `obikargo.co` alan adı Brevo'da kimliklendirildi, DNS'e iki DKIM CNAME ve bir doğrulama TXT kaydı yazıldı), SEO dosyaları ve yasal metinler, alıcı e-postası ve dördüncü onay, parola sıfırlama ve talep detay uçları, gerçek SQL Server'da eşzamanlılık testi, takip numarası çakışması, dağıtım duman testi, CI'da imaj derlemesi, HSTS, iki uygulamada TypeScript `strict`, çalışma denetimi, MCP ucu (`/api/public/mcp`, C14), yedeğin site dışı kopyası, panelde rol değiştirme ve parola sıfırlama, gönderi listesinde "Gişeye getirilmeyenler" filtresi, alıcıya yazılmış onay maili, çakışma loglarının düzeyi, CI maliyeti (beş iş; belge push'ları atlanır), denetimin dağıtım sırasında kendini atlaması, sayfa bazlı canonical, izleme ve site dışı kopyanın sunucu cron'una alınması (`scripts/uptime-check.sh` 15 dakikada bir koşuyor, kesintide Brevo üzerinden uyarı postası atıyor — canlıda sınandı; `scripts/backup-offsite.sh` gecelik arşivi Worker'ın KV deposuna kopyalıyor — canlıda sınandı; GitHub `schedule` olayı ücretsiz planda hiç tetiklenmediği için cron asıl yol), düz http'nin nginx'de 301 ile https'ye yönlendirilmesi (`CF-Visitor`), ölçüm ve manuel durum geçişlerinde transaction içi atomik durum claim'i (eşzamanlı çift ölçüm artık çift ödeme/olay üretemez).

## Dış bilgi ya da karar gerektirenler

| # | Eksik | Kanıt | Ne gerekiyor | Sahip |
| --- | --- | --- | --- | --- |
| 1 | Gişeye getirilmeyen gerçek sipariş `Paid` kalır. Panelde artık "Gişeye getirilmeyenler" filtresiyle bulunur; iptal elle yapılır | `GET /api/admin/shipments?notDroppedOff=true`; `Paid` alan modelinde "kargo henüz istasyona getirilmedi" demek | Karar: sefer kalktıktan sonra otomatik iptal mi, olduğu gibi mi | A |
| 2 | Sunucudaki runner parolasız `sudo` ile çalışıyor; `main` GitHub'da teknik olarak korunmuyor | `docs/deploy/canli-ortam.md` | Karar. Öneri: demodan önce dokunma | Taylan |
| 3 | Alıcının e-postası siparişte saklanmıyor; panelde görünmüyor | `receiver.email` yalnız onay mailinde kullanılıyor | Şemada alan; şemanın sahibi A | A |
| 4 | **E-posta gönderilemeyince sipariş üzerinde izi yok.** SMTP'ye verilemeyen posta log'a düşer; Brevo'nun sonradan düşürdüğü bir posta (geçersiz adres gibi) ise yalnız Brevo panelinde görünür. Müşteriye, sipariş yanıtına ya da panele "iletilemedi" bilgisi düşmez | `OrderBookingService` yalnız loglar; `OrderConfirmation` yanıtı e-posta taşımaz | Sözleşmeye bir alan (örneğin `confirmationEmail`), onay sayfasına tek cümle; isteğe bağlı Brevo webhook'u | A + B |

## Küçük artıklar

- Hata ekranı (`RouteErrorFallback`) canonical etiketi yazmıyor; JavaScript çalıştırmayan tarayıcılar hiçbir sayfada görmüyor.
- MCP'ye bozuk argüman gelince SDK bunu Error düzeyinde logluyor; Sentry'de görünür.
- Takip numarası çakışmasında `Microsoft.EntityFrameworkCore.Database.Command` altında bir Error satırı kalıyor (nadir).
- El ile alınan bir yedek, gece yedeğinin alınmadığını 24 saate kadar gizler.
- GitHub'ın `schedule` tetikleyicisi bu depoda hiç çalışmadı (28 Kasım 20:27–21:32 UTC arasında dört kontrol). `Uptime` ve `Off-site backup` iş akışları yalnız elle çalışır; gecelik işler sunucunun kendi cron'undadır.
- Gece zinciri (01:30 UTC yedek → 02:41 UTC site dışı kopya) ilk kez 29 Kasım gecesi otomatik çalışacak; henüz gözlenmedi. Sunucunun tamamı giderse onun cron'u da uyaramaz; dışarıdan bakan bir denetçi yok.
- Çalışma denetimi ve yedek uyarıları yalnız `taylanekin01@gmail.com` adresine gider (Cloudflare işçisi yalnız hesapta doğrulanmış adreslere ulaştırır).
- Cloudflare DNS'teki üç Brevo kaydı (kökte `brevo-code` TXT, `brevo1._domainkey` ve `brevo2._domainkey` CNAME) silinmemeli: `obikargo.co` için DMARC `p=reject`, alan adı Brevo'da bu kayıtlarla kimlikleniyor.
- `scripts/uptime-check.sh` bash 5.2 ve sonrasında HTML kaçışını yanlış üretir (`&lt;` yerine `<lt;`); sunucu 5.1.16'dadır. `shopt -u patsub_replacement` ile düzeltilir.
