# Açık eksikler

Son denetim: 2026-11-28 gece, `main @ cdd2a1d` ve canlı ortam üzerinden. Bir madde kapatılınca buradan silinmeli. Sahip sütunu planlardaki kolları gösterir.

28 Kasım'da kapatılanlar (ayrıntı commit geçmişinde): SEO dosyaları ve yasal metinler, alıcı e-postası ve dördüncü onay, parola sıfırlama ve talep detay uçları, gerçek SQL Server'da eşzamanlılık testi, takip numarası çakışması, dağıtım duman testi, CI'da imaj derlemesi, HSTS, iki uygulamada TypeScript `strict`, çalışma denetimi, MCP ucu (`/api/public/mcp`, C14), yedeğin site dışı kopyası (`backup-offsite.yml`), panelde rol değiştirme ve parola sıfırlama, gönderi listesinde "Gişeye getirilmeyenler" filtresi, alıcıya yazılmış onay maili, çakışma loglarının düzeyi, CI maliyeti (beş iş; belge push'ları atlanır), denetimin dağıtım sırasında kendini atlaması, sayfa bazlı canonical.

## Dış bilgi ya da karar gerektirenler

| # | Eksik | Kanıt | Ne gerekiyor | Sahip |
| --- | --- | --- | --- | --- |
| 1 | **Onay e-postası yalnız doğrulanmış adreslere gidiyor.** Cloudflare'ın ücretsiz planı (Workers Free) gönderimi hesapta doğrulanmış hedef adreslerle sınırlar. Diğer adresler `E_RECIPIENT_PLAN_RESTRICTED` ile reddedilir; API bunu loglar ve sipariş yine oluşur. Herkese gönderim için kurulan Brevo yolu henüz kullanımda değil | Taylan'ın adresiyle 28 Kasım'da gerçek sipariş verildi ve onay gitti. Brevo hesabı açıldı; SMTP ile `no-reply@obikargo.co` adresinden gönderim denendi ve Brevo kabul etti, ama `obikargo.co` için DMARC `p=reject` olduğu ve alan adı Brevo'da doğrulanmadığı için alıcılar bu postayı reddeder (DKIM yok). Canlıda bu yüzden Cloudflare yolu bırakıldı; Brevo kimlik bilgileri sunucudaki `.env` dosyasında duruyor, `SMTP_HOST` boş | Brevo'da alan adı doğrulaması: Brevo → Senders → Domains → `obikargo.co`; verdiği iki DKIM kaydını ve SPF'i (`v=spf1 include:sendinblue.net ~all`) Cloudflare DNS'e yaz; ardından sunucuda `SMTP_HOST=smtp-relay.brevo.com` ve `docker compose up -d api`. DNS kayıtlarını yazmak için `Zone → DNS → Edit` izinli bir Cloudflare token'ı ya da kayıtların elle eklenmesi gerekir | C |
| 2 | **Denetim uyarıları tek kişiye gidiyor.** Başarısız zamanlanmış koşumun (`Uptime`, `Off-site backup`) bildirimini GitHub yalnız iş akışını oluşturan hesaba yollar | İş akışlarının başındaki açıklama; hesap `ekintkara` | O hesapta Actions bildirimlerinin açık olduğunu doğrulamak (GitHub → Settings → Notifications → Actions) | Taylan |
| 3 | **Zamanlanmış koşular henüz hiç olmadı.** `Uptime` (saatte bir, :23) ve `Off-site backup` (her gece 02:41 UTC) iş akışları elle çalışınca yeşil, ama `schedule` olayıyla tek koşu yok. Bu olmadan ikisi de kendi kendine çalışmaz. Gecelik yedek (01:30 UTC) de henüz doğrulanmadı | Actions'ta `schedule` olaylı koşu yok; ilk yedek arşivi 29 Kasım 01:30 UTC'de oluşmalı | Actions'ta `schedule` olaylı koşu görmek ve arşivin oluştuğunu kontrol etmek. Hiç gelmezse denetim sunucudaki crontab'a alınır | C |
| 4 | Gişeye getirilmeyen gerçek sipariş `Paid` kalır. Panelde artık "Gişeye getirilmeyenler" filtresiyle bulunur; iptal elle yapılır | `GET /api/admin/shipments?notDroppedOff=true`; `Paid` alan modelinde "kargo henüz istasyona getirilmedi" demek | Karar: sefer kalktıktan sonra otomatik iptal mi, olduğu gibi mi | A |
| 5 | Sunucudaki runner parolasız `sudo` ile çalışıyor; `main` GitHub'da teknik olarak korunmuyor | `docs/deploy/canli-ortam.md` | Karar. Öneri: demodan önce dokunma | Taylan |
| 6 | Alıcının e-postası siparişte saklanmıyor; panelde görünmüyor | `receiver.email` yalnız onay mailinde kullanılıyor | Şemada alan; şemanın sahibi A | A |
| 7 | **E-posta gönderilemeyince kimse bilmiyor.** Doğrulanmamış bir adrese sipariş verilince onay maili sessizce gitmez; müşteriye, sipariş yanıtına ya da panele "iletilemedi" bilgisi düşmez | `OrderBookingService` yalnız loglar; `OrderConfirmation` yanıtı e-posta taşımaz | Sözleşmeye bir alan (örneğin `confirmationEmail`) ve onay sayfasına tek cümle | A + B |

## Küçük artıklar

- Hata ekranı (`RouteErrorFallback`) canonical etiketi yazmıyor; JavaScript çalıştırmayan tarayıcılar hiçbir sayfada görmüyor.
- MCP'ye bozuk argüman gelince SDK bunu Error düzeyinde logluyor; Sentry'de görünür.
- Takip numarası çakışmasında `Microsoft.EntityFrameworkCore.Database.Command` altında bir Error satırı kalıyor (nadir).
- El ile alınan bir yedek, gece yedeğinin alınmadığını 24 saate kadar gizler.
