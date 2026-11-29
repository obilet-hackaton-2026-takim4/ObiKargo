# Eksik raporu — 28–29 Kasım 2026

Bu belge, 28–29 Kasım gecesi canlı ortam ve kod üzerinde yapılan denetimlerde bulunan her eksiği tek yerde toplar: ne bulundu, ne yapıldı, nasıl kanıtlandı, ne kaldı. Tarihli bir dönüm noktasıdır. Güncel açık liste `acik-eksikler.md`'dir; oradan bir madde kapanınca silinir.

Başlangıç durumu: `main @ 09c4d3c`. 29 Kasım düzeltme dalgası `main @ 3a0024e` ile canlıya alındı. Canlı site https://obikargo.co, panel https://admin.obikargo.co. Ayrıntılı işletme kılavuzu: `docs/deploy/canli-ortam.md`.
Güncelleme: akşam düzeltme dalgası `main @ 21c37fd` (uygulama: `f490909`; migration/sözleşme/karar: `21c37fd`) ile canlıya alındı.

## Özet

- Denetimlerde toplam **41 eksik** bulundu: ilk listede 17, inceleme sırasında 20, düzeltme dalgasında 2 ve canlı doğrulamada 2 daha.
- **41'inin tamamı kapandı**: 40'ı düzeltmeyle, 1'i bilinçli kararla (runner `sudo` / dal koruması demodan sonraya bırakıldı; gerekçe `kararlar.md`'de). Her satırın kanıt sütunu doğrulama biçimini gösterir.
- Gece zinciri ilk kez otomatik çalıştı: 01:30 UTC'de yedek alındı, 02:41 UTC'de site dışı kopyaya çıktı. `NIGHTLY=1` damgası cron'a kuruldu.
- Demoyu doğrudan etkileyen açık eksik yok.
- 29 Kasım düzeltme dalgası: Production Swagger kapatıldı, ödeme seçimi URL'den geri yükleniyor, onay e-postasına düz metin eklendi. Canlı doğrulamada saptanan Cloudflare Analytics ve data-font CSP engelleri de giderildi; açık liste yeniden eşitlendi.
- 29 Kasım akşam dalgası (`f490909`, `f59db59`): gişeye getirilmeyen `Paid` siparişler artık kalkıştan 60 dakika sonra otomatik iptal ediliyor (iade kaydıyla), alıcının e-postası siparişte saklanıyor, onay e-postasının sonucu siparişte ve panelde görünüyor, site dışı yedeğin geri yükleme tatbikatı yapıldı, imaj etiketleri sabitlendi.

## Kapatılan eksikler

Kanıt sütunundaki testler `dotnet test api/ObiKargo.slnx` içinde koşar (279 test geçer, 4'ü yalnız SQL Server'da koşar ve CI'da çalışır).

### E-posta

| # | Bulunduğu hâl | Yapılan | Kanıt | Commit |
| --- | --- | --- | --- | --- |
| E1 | Onay e-postası müşteriye gitmiyordu: Cloudflare işçisi yalnız hesapta doğrulanmış adreslere gönderiyordu | Brevo üzerinden SMTP. `obikargo.co` Brevo'da kimliklendirildi; Cloudflare DNS'e üç kayıt yazıldı | Brevo günlüğünde gerçek sipariş `OBK2611291535` → `gentetere@gmail.com`: **Delivered** | `30c68fa` (belge; yapılandırma sunucuda) |
| E2 | Alıcıya onay e-postası gitmiyordu; sözleşmede alan yoktu | İsteğe bağlı `receiver.email`; doluysa alıcıya da gönderim | Testler; canlıda alıcı kopyası gitti (`OBK2611283830`) | `1c4657d` |
| E3 | Alıcının kopyası gönderene yazılmıştı; iki adres aynıysa iki kopya gidiyordu | Alıcıya özel selamlama, konu ve not; aynı adrese tek kopya | Testler | `686696d`, `4bbb7e2` |
| E4 | Posta şablonu düz bir tabloydu | Markalı HTML belge: marka bandı, takip numarası ve düğme, güzergâh kartı, sigorta ücreti, okuyucuya özel not | 9 test; 320, 375 ve 900 pikselde tarayıcı ölçümleri; canlıda gönderildi | `8c2622f` |
| E5 | Onay postaları yalnız HTML gövdesi içeriyordu | SMTP `multipart/alternative`; Worker Cloudflare e-posta bağlamasına düz metin gövdesi de iletir | .NET ve Worker testleri; Worker `0220bba5-df5a-4446-9c64-6f6da9a81b81` sürümü yayımlandı | `882fce4` |

### Sözleşme ve ödeme sayfası

| # | Bulunduğu hâl | Yapılan | Kanıt | Commit |
| --- | --- | --- | --- | --- |
| S1 | Ölçüm farkı için dördüncü onay kutusu yoktu | `acceptances.measurementDifference` zorunlu; ödeme sayfasında kutu ve alıcı e-posta alanı | Testler; canlı paket | `1c4657d` |

### API

| # | Bulunduğu hâl | Yapılan | Kanıt | Commit |
| --- | --- | --- | --- | --- |
| A1 | Tarihsiz sefer araması 500 veriyordu | 400, hata `Date` alanında | Test | `cfd6277` |
| A2 | Pasif firmanın ya da otobüsün seferine sipariş verilebiliyordu | 409, "bu sefer artık satışta değil" | Test | `cfd6277` |
| A3 | Simülasyon koltuk satınca o seferin arama önbelleği kalıyordu | Önbellek düşürülüyor | Test | `cfd6277` |
| A4 | Roller yalnız kullanıcı oluşturulurken veriliyordu; rol değişince eski token sekiz saat geçerli kalıyordu | `PUT /api/admin/users/{id}/roles`; token'daki izinler veritabanıyla karşılaştırılıyor | Testler | `cfd6277` |
| A5 | Parola sıfırlama ucu yoktu | `PUT /api/admin/users/{id}/password` | 9 test | `d54ad61` |
| A6 | Talep detayı ucu yoktu | `GET /api/admin/tickets/{id}` | 6 test | `431c73a` |
| A7 | İki sipariş aynı takip numarasını seçince 500 geliyordu | Yakalanıyor, yeni numarayla yeniden deneniyor | SQLite ve SQL Server testleri | `622d208` |
| A8 | "Son yeri iki sipariş alamaz" yolu gerçek veritabanında hiç sınanmamıştı | Gerçek SQL Server'da yarış testi; CI'da her push'ta koşar | CI işi `api-sqlserver` yeşil | `4774808`, `a53f154` |
| A9 | Yakalanan çakışmalar hata düzeyinde loglanıyordu (Sentry'de görünüyordu) | `Microsoft.EntityFrameworkCore.Update` kategorisi için Critical eşiği | 3 test | `24849b2` |
| A10 | Gişeye getirilmeyen siparişler tek tıkla bulunamıyordu | `notDroppedOff=true` filtresi (API ve panel) | 6 test; canlı sözleşme ve panel paketi | `2f47da2` |
| A11 | Dış yapay zekâ asistanları için uç yoktu (C14) | `POST /api/public/mcp`: `search_trips`, `track_shipment` | 10 test; canlıda resmî inceleyici araçla | `dd9d190`, `d015502` |
| A12 | Ölçüm ve manuel durum geçişleri durumu hareketin dışında, `Order`'da eşzamanlılık belirteci olmadan değiştiriyordu; iki eşzamanlı çağrı çift fark ödemesi ve çift olay üretebiliyordu | Transaction'ın ilk adımı olarak koşullu `ExecuteUpdate` ile atomik durum claim'i; kaybeden 409 alır. Şema değişmedi | 272 test; ikinci ölçüm ve ikinci durum değişikliği 409 döner ve hiçbir şey yazmaz | `94001b6` |
| A13 | Gişeye getirilmeyen `Paid` siparişler sonsuza dek açık kalıyordu | `OrderAutoCancelService`: biniş durağı kalkışından 60 dk sonra otomatik iptal; ortak servis kapasiteyi serbest bırakır, iade kaydı ve olay yazar | Canlıda ilk tur 2 eski siparişi iptal etti (`3418`, `1123`) ve iade kayıtları yazıldı; 279 geçti, 4 SQL Server testi CI'da | `f490909` |
| A14 | Alıcının e-postası siparişte saklanmıyor, panelde görünmüyordu | `Order.ReceiverEmail` (nullable, 254 karakter); panel detayında alıcı e-postası | Migration; canlı `OBK2611299497` admin detayında alıcı adresi göründü | `f490909` |
| A15 | E-posta gönderim sonucu siparişte izlenmiyordu | `Order.ConfirmationEmailStatus`; `OrderConfirmation.emailStatus`, `ShipmentDetail.emailStatus`; başarısız gönderimde onay sayfası bildirimi | Testler; canlı sipariş yanıtı ve panel detayı `sent` gösterdi; web/admin lint+build | `f490909` |

### Panel

| # | Bulunduğu hâl | Yapılan | Kanıt | Commit |
| --- | --- | --- | --- | --- |
| P1 | Kullanıcının rolünü değiştirme ve parolasını sıfırlama ekranı yoktu | Kullanıcılar tablosuna iki işlem | Lint ve derleme; canlı paket | `fe7c27e` |
| P2 | TypeScript `strict` kapalıydı | Açıldı; iki `!` iddiası gerçek bir denetime çevrildi | 0 type hatası | `326269d`, `fa32cb3` |

### Web

| # | Bulunduğu hâl | Yapılan | Kanıt | Commit |
| --- | --- | --- | --- | --- |
| W1 | SEO dosyaları `obikargo.example` gösteriyordu (28 eşleşme) | Gerçek alan adı | 0 eşleşme | `dc06e40`, `19b5903`, `11bbdd0` |
| W2 | Yasal metinler örnekti | Dört tam metin (500–750 sözcük) | Lint ve derleme | `7468c5e`, `0a084a7`, `ef4d8ae`, `dfc161d`, `298985c` |
| W3 | TypeScript `strict` kapalıydı | Açıldı | 0 type hatası | `31c4725` |
| W4 | Sayfa bazında canonical adres yoktu | `useDocumentMeta` canonical ve `og:url` yazıyor | Canlı paket | `ffa34d0` |
| W5 | Ödeme seçimi yalnız `location.state`'teydi; durum yokken/URL doğrudan açılınca sefer kayboluyordu | Sefer, duraklar ve kg/desi URL sorgu parametrelerine taşındı; state varsa hızlı yol olarak korunuyor | URL'den seçim oluşturuluyor; web lint/build | `—` |

### Altyapı ve işletme

| # | Bulunduğu hâl | Yapılan | Kanıt | Commit |
| --- | --- | --- | --- | --- |
| D1 | Dağıtım yalnız `/health`'e bakıyordu; CI Docker imajını derlemiyordu | Dört adresli duman testi; CI'da `docker` işi | Her dağıtımda yeşil | `30b37ab`, `1bf87f1` |
| D2 | HSTS başlığı yoktu | API'de ve iki nginx yapılandırmasında | Canlı üç adreste başlık var | `15574e4` |
| D3 | Site kesilirse kimse anlamıyordu | Sunucu cron'u 15 dakikada bir dört adresi deniyor; iki ardışık hatada e-posta, düzelince haber | İlk cron koşuları `pass`; uyarı ve kurtarma postaları denendi | `3190c85`, `8d61c59` |
| D4 | Yedek yalnız sunucunun kendi diskindeydi | Gecelik arşiv Workers KV'ye (son 14 kopya) | Yüklenen ve geri indirilen kopyanın sağlaması aynı; 29 Kasım gecesi otomatik koştu | `beffeaf`, `3619736`, `8946789`, `18afb8a` |
| D5 | Gecelik yedeğin alınmadığı kimseye bildirilmiyordu | Arşiv yoksa ya da 24 saatten eskiyse uyarı postası | 18 test vakası; sunucuda bir uyarı postası gönderildi | `69efffa`, `b802973`, `2fc0f71` |
| D6 | CI push başına 10 dakika tutuyordu; yalnız belge içeren push'lar da canlıyı yeniden başlatıyordu | Beş iş; belge push'ları CI'ı tetiklemiyor | Push başına 8–9 dakika; belge push'unda koşu yok | `8cffd8f`, `208d98b` |
| D7 | Denetim, dağıtım sırasında yanlış alarm veriyordu | Dağıtım sürerken kendini atlıyor | Elle koşuda atladı | `44b3e72` |
| D8 | Tarayıcı oturumlarının anlık görüntüleri `git add -A` ile commit'lenebiliyordu | `.gitignore` | — | `cdd2a1d` |
| D9 | Düz http adresleri 200 dönüyordu; Cloudflare "Always Use HTTPS" kapalı ve panele erişim yok | nginx'te `CF-Visitor` başlığına göre 301 https | Canlıda `http://obikargo.co`, `http://admin.obikargo.co` ve `http://obikargo.co/api/*` → 301 https; https uçları 200 | `d96084a` |
| D10 | Sentry kodu bağlıydı ama DSN boştu; canlıda hata izleme kapalıydı | DSN sunucudaki `.env`'e yazıldı (compose `Sentry__Dsn`'e eşliyor) | Canlı konteynerde `Sentry__Dsn` dolu; Sentry panelden ayrıca doğrulanmadı | — (yapılandırma sunucuda) |
| D11 | Swagger UI ve OpenAPI Production'da herkese açıktı | Production'da middleware kaydedilmiyor; OpenAPI yalnız dışa aktarım sürecinde `OpenApi__Enabled=true` ile açılıyor | CI ve canlıda `/swagger`, `/openapi/v1.json` 404; `/health` 200 | `882fce4` |
| D12 | CSP, Cloudflare Analytics beacon'ını ve uygulamanın data URI fontlarını engelliyordu | `static.cloudflareinsights.com` yalnız `script-src`'e, `data:` yalnız `font-src`'e eklendi | Canlı web ve admin konsolunda 0 hata/uyarı; CSP başlıkları mevcut | `3a0024e` |
| D13 | Site dışı yedeğin geri yüklenebilirliği denenmemişti | KV'den indirilen arşiv ayrı hacimde açılıp geçici SQL Edge ile çalıştırıldı | SHA-256 disk arşiviyle aynı; 81 il, 44 durak ve `OBK2611286472` (Id 2128, tutar ve zaman) canlıyla aynı; kaynaklar temizlendi | `f59db59` |
| D14 | `cloudflared:latest` ve `nginx:alpine` etiketleri sürümü sabitlemiyordu | `cloudflare/cloudflared:2026.9.3`, `nginx:1.31-alpine` | Sunucudaki çalışan sürümlerle doğrulandı; compose/Docker build gates | `f490909` |

## Otomatik koşuların ilk gece doğrulaması (29 Kasım)

| İş | Zaman (UTC) | Sonuç |
| --- | --- | --- |
| Gecelik yedek | 01:30 | `obikargo-db-20261129T013002Z.tar.gz`, 9 MB, 43 saniye duraklama |
| Site dışı kopya | 02:41 | Workers KV'de duruyor, 10.182.190 bayt |
| Çalışma denetimi | 15 dakikada bir | 41 koşu, gerçek kesinti yok |
| GitHub `schedule` (`Uptime`) | 01:25 | Bir kez kendiliğinden koştu ve yeşil; önceki dört saatlik yuva koşmadı |

## Açık kalan eksikler

Kod düzeltmesi veya karar gerektiren açık madde kalmadı. Eski 1, 3 ve 4 numaralı maddeler A13–A15 olarak kapatıldı; runner/dal kararı `kararlar.md`'ye yazıldı.

### Bilinçli kabul edilen riskler

- Runner parolasız `sudo` kullanıyor ve `main` teknik olarak korunmuyor. Demoya kadar değiştirmeme kararı verildi; gerekçe ve demo sonrası hedef `kararlar.md` ile `docs/deploy/canli-ortam.md`'de.
- Admin belirteci `localStorage`'da. CSP/HSTS mevcut; HttpOnly çerez dönüşümü demo sonrası.
- Canlı Azure SQL Edge 1.0.7 EOL; ARM uyumlu desteklenen veritabanına geçiş demo sonrası tasarlanacak.
- CI'da tarayıcı E2E yok. Lint/build ve dağıtım duman testi var; tarayıcı E2E demo sonrası.

### Küçük işletim sınırları

- GitHub `schedule` düzensiz; sunucu cron'u birincil, GitHub iş akışları yedek.
- Çalışma denetimi ve yedek uyarıları tek adrese gider; Cloudflare ücretsiz planı rastgele alıcıya e-posta göndermiyor.
- Sunucunun tamamı giderse onun cron'u da uyaramaz; bağımsız dış denetçi yok.
- MCP `McpServer` kategorisi `Critical`: bozuk argüman gürültüsüyle gerçek araç yığın izleri de Sentry'ye gitmez; çağıran yine hata sonucu alır.
- Hata izleme yalnız API'yi kapsar: web/admin'e Sentry tarayıcı SDK'sı bağlı değildir, önyüz hataları yalnız konsolda görünür (önyüz konsolu denetimlerde temiz). Hız sınırı bölümleri bellekte tutulur; yeniden başlatmada sıfırlanır, demo ölçeğinde sorun değil.

### Tasarım gereği sınırlar (eksik değil, bilinmeli)

- Sunucunun tamamı giderse onun cron'u da uyaramaz; dışarıdan bakan bir denetçi yok.
- Brevo ücretsiz planı günde 300 posta gönderir; sipariş başına en çok iki kopya gider.
- Gerçek ödeme entegrasyonu, bilet satışı ve müşteri üyeliği bilinçli olarak yok (`docs/plan/00-ortak.md`).

## Nelere dikkat edilmeli

- **Cloudflare DNS'teki üç Brevo kaydı silinmemeli:** kökte `brevo-code` TXT kaydı, `brevo1._domainkey` ve `brevo2._domainkey` CNAME kayıtları. `obikargo.co` için DMARC ilkesi `p=reject`; kayıtlar gidince Brevo'dan giden postalar düşer.
- Gizli bilgiler yalnız sunucudaki `~/ObiKargo/.env` dosyasındadır (izin 600). Git'e girmez.
- Brevo SMTP anahtarı sohbete yazıldığı için gerekirse yeniden üretilmeli; `.env` dosyası buna göre güncellenir.
- `~/Desktop/ObiKargo` ana checkout'unda başka bir oturumun kaydedilmemiş işi var ve `main`'in gerisinde; ona dokunmadan önce o işin sahibiyle konuşulmalı.

## Nasıl doğrulanır

```bash
curl -s https://obikargo.co/health                                  # {"status":"ok"}
curl -s -o /dev/null -w '%{http_code}\n' https://obikargo.co/api/public/cities   # 200
dig +tcp +short TXT obikargo.co                                    # brevo-code:… kaydı
dig +tcp +short CNAME brevo1._domainkey.obikargo.co                # b1.obikargo-co.dkim.brevo.com.
dotnet test api/ObiKargo.slnx                                      # 273 geçer, 2 atlanır
cd ops/email-worker && npm test                                    # 29 geçer
```

Sunucuda (`docs/deploy/canli-ortam.md`'deki erişimle):

```bash
crontab -l | grep -E 'obikargo|backup-db'      # üç satır: yedek 01:30, site dışı kopya 02:41, denetim her 15 dakika
tail -n 5 ~/obikargo-uptime/check.log          # son denetimler
tail -n 5 ~/obikargo-backups/offsite.log       # son site dışı kopyalar
```

Bir postanın akışını görmek: Brevo → Transactional → Email → Real time.
