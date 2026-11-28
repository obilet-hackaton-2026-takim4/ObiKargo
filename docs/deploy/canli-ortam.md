# Canlı ortam

ObiKargo tek bir sunucuda çalışır: `obikargo.co` (müşteri sitesi) ve `admin.obikargo.co` (yönetim paneli). `main` dalına her birleşme otomatik olarak buraya dağıtılır.

## Genel bakış

| Ne | Nerede |
| --- | --- |
| Sunucu | makina2: Oracle Cloud, ARM (aarch64), Ubuntu 22.04, kullanıcı `ubuntu`. Taylan'ın `~/.ssh/config` dosyasında `taylanmakine` olarak kayıtlı. Başkası erişmek istiyorsa Taylan'dan anahtar ekletir |
| Adresler | `https://obikargo.co`, `https://admin.obikargo.co`. Sağlık: `https://obikargo.co/health` |
| Giriş yolu | Cloudflare Tunnel (tünel adı `obikargo-production`). Sunucuda gelen port açık değil; `api`, `web` ve `admin` yalnız `127.0.0.1` üzerinde dinler |
| Dağıtım | `.github/workflows/deploy.yml`. Sunucudaki self-hosted runner `obikargo-makina2`, etiket `obikargo-prod` |
| Uygulama | `~/ObiKargo`: Docker Compose projesi `obikargo`, profil `full` |
| Veritabanı | SQL Server 2022 kapsayıcısı. ARM imajı olmadığı için amd64 emülasyonunda çalışır (`qemu-user-static`). Veri, `obikargo_mssql-data` adlı hacimde. Bağlantı yalnız `127.0.0.1:1433` |

## İstek nasıl geliyor

```
Tarayıcı → Cloudflare → tünel → cloudflared (kapsayıcı) ┬─ /health            → api:8080
                                                          ├─ obikargo.co       → web:80    (nginx, /api/ → api:8080)
                                                          └─ admin.obikargo.co → admin:80  (nginx, /api/ → api:8080)
```

Yönlendirme kuralları Cloudflare'da durur (tünel yapılandırması). `/api` dışındaki her şey arayüzün nginx'ine gider; bu yüzden `/swagger` ve `/openapi/v1.json` canlı adresten erişilemez.

`docker-compose.yml` yerel geliştirme içindir. Sunucuda ayrıca `docker-compose.server.yml` yüklenir; sunucudaki `.env` bunu `COMPOSE_FILE` ile söyler. Bu dosya portları `127.0.0.1`'e bağlar, `cloudflared` servisini ekler, gizli bilgileri zorunlu kılar ve API'yi `Production` olarak çalıştırır. İki dosyanın birlikte geçerli olduğunu `scripts/check-compose.sh` her PR'da denetler.

## Dağıtım

**Otomatik.** `main`'e her birleşmede "Deploy" iş akışı çalışır: kaynağı `~/ObiKargo`'ya kopyalar (`rsync`, `.env` hariç), imajları sunucuda derler, yığını kaldırır ve iki sağlık kontrolü yapar (sunucu içinde `/health`, ardından `https://obikargo.co/health`).

**Elle ya da geri alma.** Actions → Deploy → Run workflow. `ref` alanına eski bir commit, dal ya da etiket yaz; o sürüm dağıtılır. Veritabanı geri alınmaz: migration'lar yalnız ileri gider.

**Kuyruk.** `concurrency: deploy` aynı anda tek dağıtım çalıştırır; süren dağıtım yarıda kesilmez.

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
| SQL Server `sa` parolası | Hacim ilk oluşturulurken uygulanır. Sonradan `.env`'i değiştirmek veritabanı parolasını değiştirmez |
| Tünel token (`TUNNEL_TOKEN`) | Cloudflare'dan yeniden alınır, `.env`'e yazılır, `docker compose up -d cloudflared` |
| z.ai anahtarı, SMTP, Sentry | `.env`'te ilgili satır doldurulur, `docker compose up -d api` |

## Sınırlar

- SQL Server emülasyonda çalışır: sorgular yavaştır ve yaklaşık 2 GB bellek ayrılmıştır (`MSSQL_MEMORY_LIMIT_MB`).
- Sunucu başka projelerla paylaşılıyor. Kapsayıcı logları sınırlandırılmıştır (`max-size 10m`, 3 dosya). Her dağıtımdan sonra etiketsiz imajlar temizlenir.
- Runner `ubuntu` kullanıcısıyla ve parolasız `sudo` ile çalışır. Repoya yazma erişimi olan herkes sunucuda komut çalıştırabilir.
- `main` dalı GitHub'da teknik olarak korunmuyor (özel repo, ücretsiz plan). "Dal aç, PR at" kuralı sözleşmeye dayanır.
- Veritabanının düzenli yedeği yok.

## Kurulumda yapılanlar

Sunucu sıfırlanırsa ya da ikinci bir ortam kurulursa sıa:

1. `qemu-user-static` paketi: `sudo NEEDRESTART_MODE=l apt-get install -y qemu-user-static`.
2. Runner: `~/actions-runner` içine `actions-runner-linux-arm64` paketi açılır, `./config.sh --url <repo> --token <kayıt token'ı> --name <ad> --labels <etiket> --unattended --replace`, ardından `sudo ./svc.sh install ubuntu`. Kayıt token'ı: `gh api -X POST repos/<org>/<repo>/actions/runners/registration-token`. Organizasyon deploy key'leri kapattığı için sunucu repoyu kendi anahtarıyla çekemez.
3. `~/ObiKargo/.env` yazılır (gizli bilgiler sunucuda üretilir) ve `COMPOSE_FILE` ile `COMPOSE_PROFILES=full` ayarlanır.
4. Cloudflare: tünel açılır (`POST /accounts/{hesap}/cfd_tunnel`), yönlendirme yazılır (`PUT .../configurations`), DNS kayıtları `<tünel-no>.cfargotunnel.com` adresine `CNAME` olur. Tünel token'ı `.env`'e yazılır.
5. İlk dağıtım "Deploy" iş akışının elle çalıştırılmasıyla yapılır.
