# Açık eksikler

Son denetim: 2026-11-28 gece, `main @ 31c4725` ve canlı ortam üzerinden. Bir madde kapatılınca buradan silinmeli. Sahip sütunu planlardaki kolları gösterir.

28 Kasım'da kapatılanlar (ayrıntı commit geçmişinde): SEO dosyaları ve yasal metinler, alıcı e-postası ve dördüncü onay, parola sıfırlama ve talep detay uçları, gerçek SQL Server'da eşzamanlılık testi, takip numarası çakışması, dağıtım duman testi, CI'da imaj derlemesi, HSTS, iki uygulamada TypeScript `strict`, çalışma denetimi (`uptime.yml`).

## Dış bilgi ya da karar gerektirenler

| # | Eksik | Kanıt | Ne gerekiyor | Sahip |
| --- | --- | --- | --- | --- |
| 1 | **Onay e-postası müşteriye gitmiyor.** Cloudflare'deki e-posta işçisi `E_RECIPIENT_PLAN_RESTRICTED` (502) dönüyor; E-posta Yönlendirme yalnız doğrulanmış hedef adreslere gönderir. Sipariş geri alınmıyor, müşteri onay alamaz | Canlıda gerçek siparişle denendi; sunucu `.env` içinde `SMTP_HOST` boş | Dış bilgi: bir e-posta sağlayıcısının SMTP bilgisi. Sunucudaki `.env` dosyasına `SMTP_HOST`, `SMTP_PORT`, `SMTP_USER`, `SMTP_PASSWORD`, `SMTP_FROM` yazılır ve `api` yeniden başlatılır (`docker compose up -d api`); kod otomatik olarak `SmtpEmailSender`'a geçer. Gönderici 587 numaralı bağlantı noktasında (STARTTLS) çalışır; sağlayıcı yalnız 465 veriyorsa göndericiye küçük bir ek gerekir | C |
| 2 | **Çalışma denetiminin uyarısı tek kişiye gidiyor.** Başarısız zamanlanmış koşumun bildirimini GitHub yalnız iş akışını oluşturan hesaba yollar | `uptime.yml` başındaki açıklama; hesap `ekintkara` | O hesapta Actions bildirimlerinin açık olduğunu doğrulamak (GitHub → Settings → Notifications → Actions). Ekibin geri kalanına da haber vermek için ayrı bir kanal (webhook) gerekir | Taylan |
| 3 | **Zamanlanmış uptime koşusu henüz hiç olmadı.** İş akışı elle çalışınca yeşil, ama `schedule` tetikleyicisiyle tek koşu yok | Elle çalıştırma başarılı (koşu 46178102466); 19:00 ve 19:15 yuvalarında koşu oluşmadı. Saatlik sürüm (`23 * * * *`) ilk kez 20:23 UTC'de çalışmalı | Actions → Uptime altında `schedule` olaylı bir koşu görmek. Hiç gelmezse denetim sunucudaki crontab'a alınır; 7'deki öneri de buna bağlıdır | C |
| 4 | Gişeye hiç getirilmeyen gerçek sipariş `Paid` kalır ve kapasiteyi tutar; yalnız panelde iptal bırakır | Simülasyon yalnız kendi ürettiği siparişleri ilerletiyor; `Paid` alan modelinde "kargo henüz istasyona getirilmedi" demek | Karar: sefer kalktıktan sonra otomatik iptal mi, olduğu gibi mi | A |
| 5 | Sunucudaki runner parolasız `sudo` ile çalışıyor; `main` GitHub'da teknik olarak korunmuyor | `docs/deploy/canli-ortam.md` | Karar. Öneri: demodan önce dokunma | Taylan |

## Kod ya da yapılandırmayla kapatılabilir

| # | Eksik | Kanıt | Ne gerekiyor | Sahip |
| --- | --- | --- | --- | --- |
| 6 | **C14 MCP ucu başlanmadı** | Kodda MCP geçmiyor. Kural 11'in aradığı 2. kontrol noktası geçti (canlıya ilk dağıtım yapıldı, üç kol birlikte çalışıyor), yani başlanabilir | API içinde `/api/public/mcp` (ayrı konteyner değil): gönderi sorgula ve sefer ara araçları | C |
| 7 | **Yedekler yalnız sunucunun kendi diskinde**; ilk otomatik yedek (her gece 01:30 UTC) henüz olmadı | `~/obikargo-backups`: 2 elle alınmış arşiv, her biri yaklaşık 8,6 MB; crontab'da 1 satır | Yeni hesap gerektirmeyen yol: sunucudaki runner'da günlük bir iş akışı en yeni arşivi GitHub Actions artefaktına yükler (14 gün yaklaşık 120 MB; depolama kotası 500 MB). Yedek yoksa iş kırmızı olur, bu aynı zamanda yedeğin denetimidir. İlk otomatik yedeğin oluştuğunu doğrula | C |
| 8 | Panelde kullanıcının rolü değiştirilemiyor ve parolası sıfırlanamıyor | Uçlar var (`PUT /api/admin/users/{id}/roles`, `PUT /api/admin/users/{id}/password`); `admin/src/pages/UsersPage.tsx` ikisini de çağırmıyor | Kullanıcılar sayfasına iki küçük işlem | C |
| 9 | Alıcının e-postası siparişte saklanmıyor; panelde görünmüyor | `receiver.email` yalnız onay mailinde kullanılıyor | Şemada alan; şemanın sahibi A | A |
| 10 | Alıcıya giden onay maili gönderene yazılmış metinle gidiyor ("Merhaba <gönderen>"); iki adres aynıysa iki kopya gidiyor | `OrderConfirmationEmail.Build` aynı gövdeyi iki kez kuruyor | Alıcıya özel bir cümle ve aynı adresteyse tek kopya | A + C |
| 11 | **Yakalanan çakışmalar hata düzeyinde loglanıyor.** Servisin yakalayıp yeniden denediği rowversion ve takip numarası çakışmaları Sentry'de hata olarak görünebilir | EF bunları `fail: Microsoft.EntityFrameworkCore.Update[10000]` diye yazıyor; Sentry canlıda açık | `Microsoft.EntityFrameworkCore.Update` kategorisi için Critical eşiği. Ele alınmayan hatalar zaten 500 olarak raporlanır; testle göster | C |
| 12 | **CI pahalı:** bir push 10 dakika tutuyor ve yalnız belge içeren push'lar da CI'ı çalıştırıp canlı yığını yeniden başlatıyor | Yedi işin her biri en az bir dakika sayılır; 28 Kasım'da tahminen 259 dakika harcandı. Aylık kota 2.000, saatlik denetim ayda yaklaşık 720 alıyor. Kota dolarsa CI ve dağıtım durur | `ci.yml`'e `paths-ignore` (`docs/**`, `**/*.md`); web ile admin, compose ile actionlint işlerini birleştirmek (10 → 8 dakika) | C |
| 13 | Dağıtım sırasında denetim yanlış alarm verebilir | Dağıtım yığını birkaç saniye için yeniden başlatıyor | Kırmızı bir koşu dağıtımla çakıştıysa olay değil. İstenirse koşumu dağıtım sırasında atla | C |
| 14 | Sayfa başına canonical etiketi yok | Tek sayfalık uygulamada `index.html`'e sabit canonical konamaz; her sayfa kendi adresini bildirmeli | `useDocumentMeta.ts` içine sayfa bazlı canonical | B |
