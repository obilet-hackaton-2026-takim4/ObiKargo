# Canlı ortam

ObiKargo tek bir sunucuda çalışır: `obikargo.co` (müşteri sitesi) ve `admin.obikargo.co` (yönetim paneli). `main` dalına her push otomatik olarak buraya dağıtılır.

## Genel bakış

| Ne | Nerede |
| --- | --- |
| Sunucu | makina2: Oracle Cloud, ARM (aarch64), Ubuntu 22.04, kullanıcı `ubuntu`. Taylan'ın `~/.ssh/config` dosyasında `taylanmakine` olarak kayıtlı. Başkası erişmek istiyorsa Taylan'dan anahtar ekletir |
| Adresler | `https://obikargo.co`, `https://admin.obikargo.co`. Sağlık: `https://obikargo.co/health`. Swagger/OpenAPI yalnız yerel/test ortamlarında açıktır; Production'da kapalıdır |
| Giriş yolu | Cloudflare Tunnel: tünel `obikargo-production` (`8bc9f014-0d50-4e13-89e4-4cd65cf357d3`). DNS'te `obikargo.co` ve `admin.obikargo.co`, proxied `CNAME` ile `<tünel-no>.cfargotunnel.com` adresini gösterir. Sunucuda gelen port açık değil; `api`, `web` ve `admin` yalnız `127.0.0.1` üzerinde dinler |
| Dağıtım | `.github/workflows/deploy.yml`. Sunucudaki self-hosted runner `obikargo-makina2`, etiket `obikargo-prod` |
| Uygulama | `~/ObiKargo`: Docker Compose projesi `obikargo`, profil `full` |
| Veritabanı | Azure SQL Edge kapsayıcısı: SQL Server motor ailesi, ARM'da yerel çalışır. SQL Server'ın ARM imajı yok ve emülasyonda açılmıyor. Veri, `obikargo_mssql-data` adlı hacimde. Bağlantı yalnız `127.0.0.1:1433`. Yerel geliştirme `docker-compose.yml` ile SQL Server 2022 kullanır |
| Yedek | Her gece `~/obikargo-backups` içinde bir arşiv (`scripts/backup-db.sh`). Bir kopyası sunucudaki cron'la her gece 05:41'de (`scripts/backup-offsite.sh`, 02:41 UTC) `obikargo-email` Worker'ının `OBIKARGO_BACKUPS` Workers KV alanına çıkar; en yeni 14 arşiv orada durur. Bir hata olursa e-posta gider. `Off-site backup` iş akışı elle çalıştırılan ikinci yol. Bkz. "Yedek" |

## İstek nasıl geliyor

```
Tarayıcı → Cloudflare → tünel → cloudflared (kapsayıcı) ┬─ /health            → api:8080
                                                          ├─ /swagger, /openapi → api:8080  (Production 404)
                                                          ├─ obikargo.co       → web:80    (nginx, /api/ → api:8080)
                                                          └─ admin.obikargo.co → admin:80  (nginx, /api/ → api:8080)
```

Yönlendirme kuralları Cloudflare'da durur (tünel yapılandırması). `/api` dışındaki her şey arayüzün nginx'ine gider; `/health`, `/swagger` ve `/openapi/` doğrudan API'ye yönlendirilir. API, Production'da Swagger UI ve OpenAPI belgesini 404 ile kapatır; yerel/test ortamları açık kalır. Sözleşme dosyası `docs/api/openapi.json`, `scripts/export-openapi.sh` tarafından Production dışa aktarım sürecine özel `OpenApi__Enabled=true` ayarıyla üretilir.

API, tünelin ve nginx'in ilettiği `X-Forwarded-Proto` ve `X-Forwarded-Host` başlıklarını okur (`UseForwardedHeaders`); canlı API yanıtlarında doğru dış şema/host kullanılır.

`docker-compose.yml` yerel geliştirme içindir. Sunucuda ayrıca `docker-compose.server.yml` yüklenir; sunucudaki `.env` bunu `COMPOSE_FILE` ile söyler. Bu dosya portları `127.0.0.1`'e bağlar, `cloudflared` servisini ekler, gizli bilgileri zorunlu kılar ve API'yi `Production` olarak çalıştırır. İki dosyanın birlikte geçerli olduğunu `scripts/check-compose.sh` CI'da her push'ta denetler. CI'daki `docker` işi ayrıca her push'ta üç imajı da derler (`docker compose --profile full build`): imaj hiçbir yere itilmez, ama bozuk bir Dockerfile ya da derleme bağlamı sunucuda değil CI'da görünür. CI amd64 için derler; sunucu kendi imajını ARM için kendisi derler.

## Dağıtım

**Otomatik.** `main`'e her push'ta önce CI çalışır; "Deploy" iş akışı CI'ı başarıyla bitince kendiliğinden başlar (CI kırmızı ya da iptal olmuşsa dağıtım olmaz). Deploy önce sunucu yapılandırmasını doğrular (`docker compose config`): eksik gizli bilgi ya da etkide olmayan sunucu dosyası dağıtımı kapsayıcılara dokunmadan durdurur. Sonra kaynağı `~/ObiKargo`'ya kopyalar (`rsync`, `.env` hariç), imajları sunucuda derler, yığını kaldırır ve iki sağlık kontrolü yapar (sunucu içinde `/health`, ardından `https://obikargo.co/health`). En son duman testi canlı siteyi gerçekten kullanır: `https://obikargo.co/api/public/cities` (200 ve boş olmayan bir JSON dizisi), `https://obikargo.co/` ile `https://admin.obikargo.co/` (200) ve Swagger/OpenAPI için `https://obikargo.co/openapi/v1.json` ile `/swagger` (404; Production'da kapalı). Her biri altı kez dener; biri bile geçmezse Deploy kırmızı olur ve hata iletisi adresi yazar.

**Elle ya da geri alma.** Actions → Deploy → Run workflow. `ref` alanına eski bir commit, dal ya da etiket yaz; o sürüm dağıtılır. Veritabanı geri alınmaz: migration'lar yalnız ileri gider.

**Kuyruk.** `concurrency: deploy` aynı anda tek dağıtım çalıştırır; süren dağıtım yarıda kesilmez.

**İzleme.** Birincil denetim sunucunun kendi cron'udur: `~/ObiKargo/scripts/uptime-check.sh` 15 dakikada bir (UTC'nin :00, :15, :30 ve :45 dakikalarında) dört adresi dener: `https://obikargo.co/health` (gövdesi `{"status":"ok"}` olmalı), `https://obikargo.co/`, `https://admin.obikargo.co/` ve `https://obikargo.co/api/public/cities`. Adres başına iki deneme yapılır. Aynı adres iki koşu üst üste geçmezse bu bir kesintidir ve sunucu e-postayla uyarır: konu `[ObiKargo] Site yanıt vermiyor` ile başlar, iletiye hatalı her adres, HTTP durumu ya da curl hatası ve zaman yazılır. Tek koşuluk hata (dağıtım yığını birkaç saniye kapalı tutar) uyarı doğurmaz. Kesinti sürerken uyarı en fazla saatte bir yinelenir; her adres düzelince bir kez "Site yeniden yanıt veriyor" e-postası gelir.

- **Neden sunucuda:** GitHub'ın `schedule` tetikleyicisi bu depoda güvenilir değil: 28 Kasım 2026'da `Uptime` iş akışının saatlik zamanlaması dört dilim boyunca tek bir koşu üretmedi, yalnız elle başlatılanlar koştu; ilk kendiliğinden koşu 29 Kasım 01:25 UTC'de geldi. Sunucunun cron'u güvenilir; gece yedeğini de o çalıştırır.
- **Uyarı nasıl gider:** Betik, Cloudflare e-posta Worker'ına (`CF_EMAIL_ENDPOINT` ve `CF_EMAIL_SECRET`, sunucudaki `.env` içinde; bkz. "E-posta") doğrudan istek atar. Worker yalnız Cloudflare hesabında doğrulanmış hedef adreslere gönderir; uyarı `taylanekin01@gmail.com` adresine gider (betikte `OBIKARGO_UPTIME_TO` ile değiştirilir). Gönderim başarısız olursa denetim bozulmaz: durum günlüğe yazılır, uyarı sonraki koşuda yeniden denenir.
- **Kurulum:** Dağıtım betiği yürütme izniyle `~/ObiKargo/scripts/` içine kopyalar; crontab satırı dağıtımla gelmez, elle kurulur: `*/15 * * * * $HOME/ObiKargo/scripts/uptime-check.sh # obikargo-uptime`. Kurmak ya da yeniden kurmak için (betik değişince, sunucu sıfırlanınca) o anki crontab'tan `# obikargo-uptime` işaretli satır atılır, yeni satır eklenir ve sonuç geri yüklenir. Aynı crontab'ta başka projenin satırları da olduğu için asla önceden hazırlanmış bir dosyadan yüklenmez:

  ```bash
  ( crontab -l | grep -v '# obikargo-uptime' | sed -e '$a\' ; echo '*/15 * * * * $HOME/ObiKargo/scripts/uptime-check.sh # obikargo-uptime' ) | crontab -
  crontab -l | grep obikargo-uptime
  ```

- **Durum ve günlük:** `~/obikargo-uptime/` (dağıtım dizininin dışında, dağıtım dokunmaz): `failed` (önceki koşuda hatalı adresler), `last-alert` (son uyarının zamanı) ve `check.log` (koşu başına bir satır, 1 MB'ın altında tutulur). Betik hiçbir şey yazdırmaz; sonucu günlükten oku (`tail -n 5 ~/obikargo-uptime/check.log`). Elle denemek: `~/ObiKargo/scripts/uptime-check.sh` (her şey yolundaysa çıkış kodu 0, çıktı yok). `OBIKARGO_UPTIME_URLS="http://127.0.0.1:9/ https://obikargo.co/" ~/ObiKargo/scripts/uptime-check.sh` iki kez koşulup ardından normal koşu yapılırsa uyarı ve düzelme postaları gerçekten gönderilir.
- **Sınır:** Sunucunun tamamı giderse onun cron'u da uyarı veremez. Bunu yalnız dışarıdan bakan bir denetim fark eder; `Uptime` iş akışını elle koşutmak böyle bir dış bakıştır.
- **GitHub `Uptime` iş akışı (elle):** `.github/workflows/uptime.yml` yerinde durur: Actions → Uptime → Run workflow ile elle koşulur; GitHub `schedule`'ı bu depoda düzensiz: ilk kendiliğinden koşu 29 Kasım 01:25 UTC'de geldi; saatte bir (saat :23'te) koşması gerekirken buna güvenilmez. Dört adresi aynı kuralla dener; her adres en çok üç kez denenir, üçünde de geçmezse çalışma kırmızı olur. Uyarı, GitHub'ın başarısız iş akışı e-postasıdır ve depo yöneticilerinin hepsine değil tek bir kişiye gider: zamanlanmış bir çalışmada bunu iş akışını oluşturan kullanıcıya (cron satırını başka biri değiştirirse bundan sonra ona), elle başlatılan çalışmada başlatana. O kişinin GitHub bildirim ayarlarında Actions için e-posta açık olmalı. Dağıtım yığını birkaç saniye kapalı tuttuğu için iş, kontrollerden önce GitHub API'sine sorar: başlamak üzere bekleyen ya da süren bir `Deploy` çalışması varsa kontroller atlanır ve çalışma yeşil biter (notla; yeşil burada "ölçülmedi" demektir, "ayakta" değil). On dakikadır başlamayan ya da 45 dakikadır süren bir dağıtım sayılmaz: bu, runner'ın ya da sunucunun yanıt vermediğine işaret eder; uyarı olarak yazılır ve kontroller çalışır. Soruya yanıt alınamazsa kontroller yine çalışır. Bu sorudan sonra başlayan bir dağıtımla hâlâ çakışabilir; kırmızı bir çalışmayı kaza saymadan önce Deploy geçmişine bak.

## Sunucuda elle müdahale

```bash
ssh taylanmakine
cd ~/ObiKargo
docker compose ps
docker compose logs -f api
docker compose --profile full up -d --build
```

`docker compose` komutları `.env`'i bu klasörden okur, bu yüzden `-f` yazmaya gerek yok.

## Gizli bilgiler

Hepsinin tek kopyası `~/ObiKargo/.env` (izin 600). Git'e girmez, sohbete yazılmaz.

| Ne | Nasıl değiştirilir |
| --- | --- |
| Panel kullanıcılarının parolaları | Görmek için: `grep SEED_ ~/ObiKargo/.env`. Parolalar yalnız veritabanı ilk doldurulurken uygulanır; sonradan `.env`'i değiştirmek mevcut kullanıcıları etkilemez. Bir kullanıcının parolasını değiştirmek için panelde kullanıcı yönetimi gerekir (C11) |
| JWT imzalama anahtarı | `.env`'te `JWT_SIGNING_KEY`'i değiştir ve `docker compose up -d api`. Tüm panel oturumları düşer |
| Pasife alınan kullanıcı | Token'ın süresini beklemez: kullanıcı pasife alınmışsa ya da silinmişse token'ı taşıyan her istek 401 alır |
| SQL Server `sa` parolası | Hacim ilk oluşturulurken uygulanır. Sonradan `.env`'i değiştirmek veritabanı parolasını değiştirmez |
| Tünel token (`TUNNEL_TOKEN`) | Yenisi `GET /accounts/<hesap>/cfd_tunnel/<tünel-no>/token` ile alınır; bunu `wrangler` oturumu ya da Account → Cloudflare Tunnel → Edit izinli bir token yapar. `.env`'e yazılır, `docker compose up -d cloudflared` |
| z.ai anahtarı, SMTP, Sentry | `.env`'te ilgili satır doldurulur, `docker compose up -d api` |
| E-posta gizli anahtarı (`CF_EMAIL_SECRET`) | Rotasyon: `SECRET=$(openssl rand -hex 24)` ile bir kez üret; `cd ops/email-worker && printf '%s' "$SECRET" | wrangler secret put SECRET` ile Worker'a yükle ve aynı değeri sunucudaki `.env`'te `CF_EMAIL_SECRET` olarak ayarla, ardından `docker compose up -d api`. Değeri sohbete veya Git'e yazma. Bkz. "E-posta" bölümü |

## E-posta

Sipariş onayı (`no-reply@obikargo.co`) üç halkalı bir zincirle gider; SMTP sağlayıcısı açmaya gerek kalmadan:

```mermaid
flowchart LR
    API["API kapsayıcısı\nCloudflareEmailSender"] -->|"POST + x-api-key"| W["Cloudflare Worker\nobikargo-email"]
    W -->|"send_email binding"| CF["Cloudflare Email Sending\nobikargo.co"]
    CF --> M["Alıcının e-postası"]
```

- **Sunucuda yalnızca iki satır:** `.env`'te `CF_EMAIL_ENDPOINT=https://obikargo-email.taylanekin01.workers.dev/send` ve `CF_EMAIL_SECRET=<gizli anahtar>`, ardından `docker compose up -d api`. Anahtar hem sunucuda hem Worker'da durur; Cloudflare kimliği sunucuya girmez.
- **Worker kodu** repoda: `ops/email-worker/`. Yeniden yayınlamak: `cd ops/email-worker && wrangler deploy` (Cloudflare hesabına bağlı bir `wrangler` oturumuyla; Taylan'ın makinesinde hazır). Worker `from` adresini kendisi sabitler (`no-reply@obikargo.co`), girdiyi doğrular ve yalnızca doğru `x-api-key` ile yanıt verir.
- **Alan adı tarafı:** Cloudflare Email Sending `obikargo.co` için etkin (açık beta). `cf-bounce` MX/SPF ve DKIM ile `_dmarc` kayıtları Cloudflare tarafından eklenmiş; DNS sorgularında hepsi görünüyor. `wrangler email sending dns get obikargo.co` gereksinimleri gösterir. Gelen e-posta yönlendirmesi (Cloudflare Email Routing) ayrı bir özellik ve sipariş onayı göndermek için gerekmez.
- **Kime gider:** Cloudflare'ın ücretsiz planı (Workers Free) gönderimi hesapta **doğrulanmış hedef adreslerle** sınırlar. Diğer adresler işçiden `E_RECIPIENT_PLAN_RESTRICTED` (502) olarak döner; API bunu loglar ve siparişi geri almaz. Hesapta üç Gmail adresi doğrulanmış ve 28 Kasım'da gerçek siparişle denendi: bunlarla sipariş verince onay gerçekten gider. Yeni adres eklemek: Cloudflare panelinde Email Routing altındaki "Destination addresses" (adrese gelen bağlantıya bir kez tıklanır). Herkese gönderim için iki yol var: Workers Paid planı (işçi ve API değişmez) ya da `.env` dosyasındaki `SMTP_*` satırları. Ayrıntı: `docs/plan/acik-eksikler.md`.
- **Brevo (aktif):** hesap açık ve `obikargo.co` alan adı Brevo'da kimliklendirilmiş (Brevo → Senders → Domains). Cloudflare DNS'te bunun için `brevo1._domainkey` ve `brevo2._domainkey` CNAME kayıtları ile kökte `brevo-code` TXT kaydı duruyor; `obikargo.co` için DMARC `p=reject` olduğu için bu kayıtlar silinmemeli, yoksa alan adı adına giden posta düşer. Sunucudaki `.env` dosyasında `SMTP_HOST=smtp-relay.brevo.com`, `SMTP_PORT=587`, `SMTP_USER`, `SMTP_PASSWORD` ve `SMTP_FROM=no-reply@obikargo.co` dolu; API bu yüzden `SmtpEmailSender`'ı kullanır ve her adrese gönderir (ücretsiz plan günde 300 posta; sipariş başına en çok iki kopya). Bir postanın akışını görmek: Brevo → Transactional → Email → Real time. Cloudflare işçisi yedek yol olarak durur: `SMTP_HOST` boşalınca devreye girer.
- **Öncelik:** `SMTP_HOST` doluysa SMTP gönderici kullanılır; değilse hem `CF_EMAIL_ENDPOINT` hem `CF_EMAIL_SECRET` doluysa Cloudflare Worker kullanılır; aksi durumda e-posta yalnızca log'a yazılır. Gönderim hatası siparişi geri almaz (A6 çağrı yerinde yakalanıp loglanır).

## Yedek

Veritabanının tek kopyası sunucudaki `obikargo_mssql-data` hacminde. `scripts/backup-db.sh` bu hacmi arşivler:

- **Ne zaman:** her gün 04:30'da (Türkiye saati), `ubuntu` kullanıcısının crontab'ından (`crontab -l` ile görünür); canlı satır `NIGHTLY=1 ~/ObiKargo/scripts/backup-db.sh` biçiminde kurulu. `NIGHTLY=1` betiğe crontab'tan çalıştığını söyler: yalnız o koşu, arşiv doğrulanıp yığın geri başlatıldıktan sonra `~/obikargo-backups/nightly.stamp` damgasını yazar. Elle alınan yedek damga yazmaz; `backup-offsite.sh` gecelik yedeğin yapıldığını bu damgadan anlar (aşağıda, "Nasıl").
- **Nereye:** `~/obikargo-backups/obikargo-db-<UTC-tarih-saat>.tar.gz`, 14 gün saklanır. Günlük: `~/obikargo-backups/backup.log`.
- **Nasıl:** soğuk yedek. Veritabanı imajında `sqlcmd` yoktu ve çalışan veritabanı dosyalarını kopyalamak tutarlı olmaz; bu yüzden `api` ve `db` durdurulur, hacim arşivlenir, yığın geri başlatılır. Veritabanı kapsayıcısı kapatma sinyaline bir dakika içinde yanıt vermiyor; bu yüzden 20 saniye sonra Docker onu sonlandırır ve veritabanı bir sonraki açılışta işlem kaydından kurtarır (elektrik kesintisi gibi; ölçüldü: 12 saniyede sağlıklı, kayıt sayıları aynı). Toplam kesinti yaklaşık 35 saniye. Arşiv boyutu ve içeriği denetlenir; kullanılamıyorsa silinir. Arada bir hata olsa bile yığın geri başlatılır. Daha uzun beklemek için `STOP_TIMEOUT=60`.
- **Elle:** `~/ObiKargo/scripts/backup-db.sh`. Saklama süresi: `KEEP_DAYS=7 ~/ObiKargo/scripts/backup-db.sh`.

Yedekler sunucunun kendi diskinde: sunucu kaybolursa yedekler de gider. Bu yüzden her gece en yeni arşivin bir kopyası sunucu dışına çıkar. Geceleri çalışan yol Cloudflare'dir (aşağıda); `Off-site backup` iş akışı (`.github/workflows/backup-offsite.yml`) olduğu gibi durur ve elle çalıştırıldığında işe yarar.

- **Dış kopya nerede:** `obikargo-email` Worker'ının (bkz. "E-posta") Workers KV alanı `OBIKARGO_BACKUPS`; Worker'a `BACKUPS` bağı olarak bağlı (`ops/email-worker/wrangler.toml`). Worker en yeni 14 arşivi tutar: günde yaklaşık 9 MB, 14 × 9 MB ≈ 130 MB. Ücretsiz planın sınırları: alan başına 1 GB depolama, tek değer en çok 25 MiB (Worker 20 MiB'yi aşanı reddeder), günde 1.000 yazma (bir gece bir yazma, alan dolunca iki). On dört, Worker kodundaki bir sabittir; bu hesabı yapmadan artırma.
- **Ne zaman:** her gece 05:41'de (02:41 UTC), `ubuntu` kullanıcısının crontab'ındaki `scripts/backup-offsite.sh` satırı (`# obikargo-backup-offsite` ile işaretli). Günlük: `~/obikargo-backups/offsite.log`; başarılı her gecede bir `offsite ok:`, başarısızlıkta bir `offsite FAILED:` satırı.
- **Neden GitHub değil:** `Off-site backup` iş akışı GitHub'ın `schedule` tetikleyicisiyle başlar ve bu depoda düzensiz (ilk kendiliğinden koşu 29 Kasım 01:25 UTC'de); sunucudan da GitHub'a anahtar (token) olmadan istek gönderilemez. Worker'a sunucu zaten erişiyor: sipariş e-postalarında kullandığı `CF_EMAIL_SECRET` anahtarı yüklemeye de yeter.
- **Nasıl:** betik en yeni arşivi olduğu gibi yükler (`PUT <worker>/backups/<ad>`), sonra aynı anahtarla listeyi okur ve arşivin aynı boyutla listelendiğine bakar. Şu durumlarda hata verir (çıkış kodu 1): arşiv yoksa; `~/obikargo-backups/nightly.stamp` damgası 25 saatten eskiyse ya da okunamıyorsa (damgayı yalnız crontab'ın `NIGHTLY=1` ile çalıştırdığı gece yedeği yazar; elle alınan yedek yeni arşiv üretir ama damgayı tazelemez, bu yüzden taze bir arşiv kaçan bir geceyi gizlemez); damga dosyası hiç yoksa (bu değişiklikten önceki kurulumlarda) eski kural geçerlidir: en yeni arşiv 24 saatten eskiyse (gecelik yedek o gece yapılmamış demektir: o saatte en yeni arşiv 25 saat 11 dakika olmuştur; sınır `MAX_AGE_HOURS` ile değişir); yükleme 200 ile yanıtlanmazsa ya da liste arşivi altı denemeden sonra da göstermezse.
- **Hata olursa:** başarısız her koşu günlüğe `offsite FAILED:` satırı yazar (hangi adım, hangi arşiv ve yaş) ve `taylanekin01@gmail.com` adresine `[ObiKargo] Gece yedeği site dışına alınamadı` konulu bir e-posta gönderir; koşu başına en çok bir e-posta, yani günde en çok bir. E-posta aynı Worker'dan gider (`.env`'teki `CF_EMAIL_ENDPOINT`, sipariş e-postalarının yolu), bu yüzden yalnız Cloudflare hesabında doğrulanmış adrese gider; adres `ALERT_TO` ile değiştirilir. E-posta da gönderilemezse (anahtar yok, Worker'a ulaşılamıyor) nedeni aynı günlük satırına yazılır. Betiği beklenmedik bir hatayla durduran şeyler de aynı yolu izler: günlük satırı ve e-posta, adımının adıyla. Sunucunun tamamı giderse onun cron'u da e-posta gönderemez; bunu yalnız dışarıdan bakan bir denetim fark eder.

**Kopyayı listelemek ve indirmek** (sunucuda; anahtar `.env` dosyasından okunur, ekrana yazılmaz):

```bash
ssh taylanmakine
secret="$(grep -E '^CF_EMAIL_SECRET=' ~/ObiKargo/.env | cut -d= -f2-)"
base="$(grep -E '^CF_EMAIL_ENDPOINT=' ~/ObiKargo/.env | cut -d= -f2-)"; base="${base%/send}"
curl -sS -H "x-api-key: $secret" "$base/backups"
curl -sS -H "x-api-key: $secret" "$base/backups/obikargo-db-<UTC-tarih-saat>.tar.gz" -o obikargo-db-<UTC-tarih-saat>.tar.gz
```

İlk komut en yeniden eskiye her arşivin adını, boyutunu ve yüklenme zamanını verir; ikincisi arşivi geçerli klasöre indirir. İnen dosya sunucudaki arşivle aynıdır (`sha256sum` ile karşılaştırılabilir) ve veritabanının kendisidir: kopyayı kimseyle paylaşma, işin bitince sil.

- **GitHub Actions artefaktı (elle):** `Off-site backup` iş akışı en yeni arşivi olduğu gibi bir artefakt olarak yükler. Elle başlatmak için Actions → **Off-site backup** → Run workflow. Zamanlaması bu depoda güvenilmez (ilk kendiliğinden koşu 29 Kasım 01:25 UTC'de); geceleri ona güvenme.
- **Artefaktlar nerede:** Actions → **Off-site backup** → bir çalışma → **Artifacts**. Arşiv `obikargo-db-<UTC-tarih-saat>` adıyla 14 gün saklanır, sonra GitHub siler. Depolama kotası 500 MB (özel depo, ücretsiz plan; organizasyondaki tüm artefaktlar için ortak): günde yaklaşık 9 MB, 14 gün yaklaşık 130 MB. Saklama süresini bu hesabı yapmadan artırma.
- **Artefaktı indirmek:** `gh run download <çalışma no> -n obikargo-db-<UTC-tarih-saat> -D <klasör>`. Çalışma numarası Actions'taki listede. Arşiv veritabanının kendisidir ve repoyu okuyabilen herkes indirebilir: kopyayı kimseyle paylaşma, işin bitince sil. Sunucudan toplu kopya: `scp -r taylanmakine:~/obikargo-backups .`
- **Geri yükleme:** sunucudaki bir arşivle aynı işlem; kopyanın KV'den mi yoksa artefakttan mı indiği fark etmez. İndirilen dosyayı sunucuda `~/obikargo-backups/` içine koy ve aşağıdaki adımları izle.
- **Denetim:** `backup-offsite.sh` gecelik yedeğin denetimidir: arşiv yoksa, `nightly.stamp` damgası 25 saatten eskiyse ya da okunamıyorsa (damga yoksa en yeni arşivin 24 saatten eski olması) hata verir, günlüğe yazar ve e-posta gönderir. İş akışı elle çalıştırıldığında daha katı bakar: arşiv açılıp içindeki veritabanı dosyaları listelenemiyorsa kırmızı olur ve GitHub başarısız çalışmanın e-postasını onu başlatana gönderir.

**Geri yükleme** (mevcut veritabanının yerine geçer, önce durdurur):

```bash
ssh taylanmakine
cd ~/ObiKargo
docker compose stop api db
docker run --rm -v obikargo_mssql-data:/data -v ~/obikargo-backups:/backup:ro alpine:3.20 \
  sh -c 'find /data -mindepth 1 -delete && tar -C /data -xzf /backup/obikargo-db-<UTC-tarih-saat>.tar.gz && chown -R 10001:10001 /data'
docker compose --profile full up -d
```

`chown` gerekli: veritabanı imajı root olarak değil `mssql` kullanıcısıyla (10001) çalışır; arşiv root olarak açıldığı için dosya sahipliği açıkça düzeltilir.

**Geri yükleme tatbikatı (29 Kasım 2026).** Tatbikat canlı veriye dokunmadan yapıldı:

1. Site dışı kopya Cloudflare KV'den (`/backups` ucu) indirildi; `sha256` diskteki arşivle aynı çıktı (`2f1067…ca79`).
2. Arşiv ayrı bir Docker hacmine (`obikargo_restore_drill`) açıldı: `alpine:3.20` ile `tar -xzf`, ardından `chown -R 10001:10001 /data`.
3. Hacim, 127.0.0.1:1444'te geçici bir `azure-sql-edge:1.0.7` kapsayıcısına bağlanıp açıldı; canlı `obikargo_mssql-data` hacmine ve canlı kapsayıcılara hiç dokunulmadı.
4. Doğrulama: 81 il, 44 durak; örnek sipariş `OBK2611286472` (Id 2128, 491,67 ₺, 2026-11-28T16:52:51) tatbikatta canlıyla birebir aynı. Sayım imajda `sqlcmd` olmadığı için makinedeki `sqlcmd` ile SSH tüneli üzerinden yapıldı.
5. Kapsayıcı, hacim, indirilen dosya ve tünel iş bitiminde silindi.

Bu tatbikat, gecelik yedek zincirinin KV'den indirilerek gerçekten açılabildiğini kanıtlar. Tatbikat sırasında yukarıdaki komuta `chown` eklendi; onsuz kapsayıcı açılışta dosyalara yazamaz.

## Sınırlar

- Canlıda veritabanı Azure SQL Edge'tir (Microsoft'un desteği sona ermiş; ARM'da yerel, boşta yaklaşık 0,5 GB, en fazla 2 GB). Yerelde SQL Server 2022 vardır. İkisi aynı motor ailesi ama aynı sürüm değil; migration'ları olan A kolusu bilsin.
- Sunucu başka projelerla paylaşılıyor. Kapsayıcı logları sınırlandırılmıştır (`max-size 10m`, 3 dosya). Her dağıtımdan sonra etiketsiz imajlar temizlenir.
- Runner `ubuntu` kullanıcısıyla ve parolasız `sudo` ile çalışır. Repoya yazma erişimi olan herkes sunucuda komut çalıştırabilir.
- `main` dalı GitHub'da teknik olarak korunmuyor (özel repo, ücretsiz plan) ve PR açılmıyor: doğrudan push ediliyor. Dağıtım CI'ın başarısını bekler, ama CI'ı geçen bir commit yine canlıda bozuk olabilir. Deploy işi kırmızıya dönerse son iyi commit'i elle dağıt.
- GitHub Actions kotası: depo özel ve organizasyon ücretsiz planda. Aylık 2.000 hosted-runner dakikası CI ile `Uptime` arasında paylaşılır ve her iş en az bir dakika sayılır (GitHub yukarı yuvarlar). CI bir push'ta yaklaşık 8 dakika (beş iş, her biri en az bir dakika; 28 Kasım'da tahminen 259 dakika harcandı), `Uptime` ve `Off-site backup` iş akışları yalnız elle çalıştığı için (GitHub'ın `schedule` tetikleyicisi bu depoda düzensiz) dakika tüketmezler; gecelik denetim ve yedek sunucunun kendi cron'undadır ve dakika maliyeti yoktur. Yalnız belge içeren push'lar (`docs/**`, `**/*.md`, `LICENSE`) CI'ı hiç çalıştırmaz ve bu yüzden dağıtılmaz; web ile admin, compose ile actionlint işleri tek işte birleştirildiği için bir CI çalışması 10 dakikadan yaklaşık 8 dakikaya indi. Kota dolarsa ve ödeme yöntemi yoksa hosted işler durur: CI durur, Deploy CI'ı beklediği için o da durur. Sıklığı bu hesabı yapmadan artırma.
- Hız sınırı (C13): API genelinde istemci başına dakikada 300 istek, giriş ucu 10, genel destek uçları 30. Aşan isteğe 429, Türkçe `problem+json` ve `Retry-After` dönüyor. Ayar `RateLimit:*` (`RateLimit__Enabled=false` ile kapanır). İstemci IP'si Cloudflare'in `CF-Connecting-IP` başlığından okunur.
- Güvenlik başlıkları var: API'de `nosniff`, `X-Frame-Options: DENY` ve `Referrer-Policy`; nginx'te ek olarak `Permissions-Policy`. Her yanıtta ayrıca `Strict-Transport-Security: max-age=31536000; includeSubDomains` var (HSTS): tarayıcı bir yıl boyunca `obikargo.co`'yu ve alt alan adlarını yalnız HTTPS üzerinden açar. `obikargo.co` altına düz HTTP ile yayımlanan bir adres bu yüzden tarayıcılarda açılmaz.

## Kurulumda yapılanlar

Sunucu sıfırlanırsa ya da ikinci bir ortam kurulursa sıra:

1. Sunucu ARM ise veritabanı Azure SQL Edge olur (sunucu dosyası bunu yapar). SQL Server 2022'yi QEMU ile çalıştırmak denendi: `qemu-user-static` kuruldu, sonuç `Invalid mapping of address` sonra segfault; paket kaldırıldı.
2. Runner: `~/actions-runner` içine `actions-runner-linux-arm64` paketi açılır, `./config.sh --url <repo> --token <kayıt token'ı> --name <ad> --labels <etiket> --unattended --replace`, ardından `sudo ./svc.sh install ubuntu`. Kayıt token'ı: `gh api -X POST repos/<org>/<repo>/actions/runners/registration-token`. Organizasyon deploy key'leri kapattığı için sunucu repoyu kendi anahtarıyla çekemez.
3. `~/ObiKargo/.env` yazılır (gizli bilgiler sunucuda üretilir) ve `COMPOSE_FILE` ile `COMPOSE_PROFILES=full` ayarlanır.
4. Cloudflare: tünel açılır (`POST /accounts/{hesap}/cfd_tunnel`), yönlendirme yazılır (`PUT .../configurations`), DNS kayıtları `<tünel-no>.cfargotunnel.com` adresine `CNAME` olur. Tünel için Account → Cloudflare Tunnel → Edit izni (ya da `wrangler` oturumu), DNS için Zone → DNS → Edit izni gerekir. Tünel token'ı `.env`'e yazılır. Apex'te kurulumdan önce iki A kaydı vardı (`54.149.79.189`, `34.216.117.25`); kaldırıldı.
5. İlk dağıtım "Deploy" iş akışının elle çalıştırılmasıyla yapılır.
