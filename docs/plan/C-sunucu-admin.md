# C kolu: sunucu, admin ve DevOps (Taylan)

Önce `00-ortak.md` dosyasını oku. Bu kol yönetim panelinin, admin uçlarının, canlı desteğin, dış servislerin ve çalıştırma ortamının sahibidir.

## Senin alanın

- `admin/` klasörünün tamamı.
- `api/src/ObiKargo.Api/Features/Auth`, `Support`, `Admin/*`, `Infrastructure`.
- `docker-compose.yml`, `.github/`, `*/Dockerfile`, `*/nginx.conf`, `.env.example`.

Entity ve migration'a dokunmazsın. Alan gerekiyorsa Tufan'dan iste.

## Durum (2026-11-28 akşamı)

Canlı ortam ayakta ve her push'ta dağıtılıyor; ayrıntı ve müdahale: `docs/deploy/canli-ortam.md`.

- C1–C13 tamam: canlı ortam, kargo hareketleri, ölçüm (kaydetmeden fark önizleme ucu dahil), durum güncelleme, sefer/otobüs/tarife, canlı destek (z.ai, araçlar, yedek yol), destek talepleri (detay ucu dahil), Sentry, e-posta (Brevo SMTP ile müşteriye ve alıcıya gönderim), rapor, firma/kullanıcı (rol değiştirme ve parola sıfırlama uçları dahil), otomatik dağıtım (dağıtım sonrası duman testi ve CI'da imaj derlemesi dahil), hız sınırı, güvenlik başlıkları (HSTS/CSP dahil, Swagger Production'da kapalı), günlük yedek ve 15 dakikalık çalışma denetimi.
- C14 (MCP) tamam: `POST /api/public/mcp` iki salt okunır araçla (`search_trips`, `track_shipment`) API içinde; kimliksiz, genel hız sınırında, canlı destek bu ucu kullanmaz. Ayrıntı: `docs/api/mcp.md`. Açık olan her şey `acik-eksikler.md` içinde.

Planla değişen üç varsayım (geçerli olan kararlar):

- Ters vekil (Caddy ya da nginx) yerine Cloudflare Tunnel: sunucuda gelen port açılmaz.
- SSH ile deploy ve deploy key yerine sunucuda self-hosted GitHub Actions runner: organizasyon deploy key'leri kapatmış. Deploy yalnız CI başarılıysa çalışır.
- Sunucu ARM olduğu için canlıda veritabanı SQL Server değil Azure SQL Edge (aynı motor ailesi): SQL Server emülasyonda açılmıyor. Yerelde SQL Server 2022 kalır.

## İşler

### Omurga

**C1. Yerelde ve sunucuda ilk ayağa kaldırma.**
- Yerelde tam yığını çalıştır, yukarıdaki üç doğrulamayı yap, çıkan hatayı düzelt.
- Demo sunucusuna Docker ile kur. Alan adı ve TLS (ters vekil olarak Caddy ya da nginx).
- Sunucudaki `.env`: güçlü `MSSQL_SA_PASSWORD`, en az 32 baytlık rastgele `JWT_SIGNING_KEY`, değiştirilmiş `SEED_SITE_ADMIN_PASSWORD` ve `SEED_COMPANY_USER_PASSWORD`, `ASPNETCORE_ENVIRONMENT=Production`. Arayüzler `/api` yolunu kendi nginx'lerinden API'ye iletir, yani tarayıcı tek origin görür ve CORS ayarı gerekmez.
- SQL Server portu dışarı açılmaz (compose yalnızca `127.0.0.1` üzerinde yayınlar).
- Kabul: 2. kontrol noktasından önce canlı adreste `/health` 200 döner ve iki arayüz açılır.

**C2. Kargo hareketleri** (`GET /api/admin/shipments`, `/{id}`)
- Sayfalı liste. Filtreler: durum, gün, takip numarası, firma (yalnızca site yöneticisi).
- Her sorgu `ScopeCompanyId` üzerinden geçer. Başka firmanın kaydı 404.
- Panelde liste, filtreler ve detay ekranı (olaylar, ödemeler, beyan ve gerçek ölçüm).

**C3. Kargo kabul ve gerçek ölçüm** (`POST /api/admin/shipments/{id}/measure`)
- Gerçek kg ve desi girilir. `PriceCalculator.Settle` siparişe kopyalanmış tarifeyle farkı hesaplar.
- Fark artıysa `Payment` (`ExtraCharge`), eksiyse `Payment` (`Refund`) yazılır. İkisi de dummy, durum `Succeeded`.
- `Cargo.ActualKg`, `ActualDesi`, `PriceDifference`, `MeasuredAt` ve `MeasuredByAdminUserId` doldurulur. `Order.TotalPrice` gerçek fiyata çekilir (`DeclaredPrice` değişmez). Durum `Accepted` olur, `AcceptedAtStation` olayı yazılır.
- Segment yükünü Tufan'ın rezervasyon düzeltme servisi (A5) günceller. Segmentlere kendin yazma.
- İkinci kez ölçüm 409 döner. Yalnızca `Paid` durumundaki sipariş ölçülür.
- Panelde ölçüm formu: beyan değerleri yanında, kaydetmeden önce hesaplanan farkı göster.
- Kabul: beyan 5 kg, gerçek 8 kg girilince ek ücret ödemesi oluşur ve takip sayfasında görünür. Gerçek 3 kg girilince iade oluşur.

**C4. Durum güncelleme** (`POST /api/admin/shipments/{id}/status`). Gişe personeli "otobüse yüklendi" ve "teslim edildi" işaretler. İzin verilen geçişler dışındaki istek 409. Her geçiş bir `ShipmentEvent` yazar.

### Tamamlayıcı

**C5. Seferler, otobüsler, tarifeler.** Firma kendi seferlerini listeler, oluşturur, iptal eder. Sefer detayında durak ve segment bazında doluluk. Otobüs ekleme ve pasife alma. Tarife oluşturma: yeni tarife aktif olunca eskisi pasife düşer. Sefer oluştururken durak, segment ve mesafeleri `Data/Seed/TripFactory` ile üret, kendin hesaplama.

**C6. Canlı destek** (`POST /api/public/support/chat`)
- `ILlmClient` arayüzü ve z.ai uygulaması. OpenAI uyumlu uç: `Llm:BaseUrl` (`https://api.z.ai/api/coding/paas/v4`), `Llm:Model`, `Llm:ApiKey`. Anahtar yalnızca `.env` ve GitHub secret'ında durur.
- İlk iş: model adını ve araç çağırma (tool calling) desteğini gerçek bir istekle doğrula. Hedef GLM-5.3-Flash. Çalışmazsa `kararlar.md` dosyasına yaz ve bir üst modele geç.
- İki araç: gönderi sorgula (Tufan'ın takip servisini çağırır, A3) ve destek talebi aç.
- Kullanıcı "takip numaram OBK..., gönderim nerede" dediğinde yanıt hem metni (`reply`) hem yapılandırılmış gönderi kartını (`tracking`) taşır. Hakan kartı pencerede çizer. Talep açıldıysa `ticketNumber` dolar.
- Sistem istemi: site kullanımı, kargo kuralları, fiyat farkı kuralı. Yalnızca bu konularda yanıt verir.
- IP başına hız sınırı, mesaj uzunluğu ve geçmiş uzunluğu sınırı.
- Yedek yol: anahtar yoksa ya da z.ai hata verirse kural tabanlı yanıt. Mesajda takip numarası varsa doğrudan sorgulanır, yoksa talep açma önerilir. Demo kota yüzünden durmamalı.

**C7. Destek talepleri.** `POST /api/public/support/tickets` talebi yazar ve `DT-` numarası döner. Takip numarası verilmişse talep o firmaya bağlanır. Panelde liste, detay, durum değiştirme, yanıt notu. Firmaya bağlı olmayan talepleri yalnızca site yöneticisi görür.

**C8. Sentry.** `Sentry:Dsn` doluysa hata, izleme (trace) ve metrik gönderimi açılır, boşsa kapalıdır. İki arayüz için de tarayıcı SDK'sı. Kişisel veri (e-posta, telefon, kart) gönderilmez.

**C9. E-posta.** `IEmailSender` için SMTP uygulaması. `Smtp:Host` boşsa log yazan uygulama kalır. Sipariş e-postasının HTML şablonu. Çağrıyı Tufan yapar (A6).

**C10. Raporlar** (`GET /api/admin/reports/daily`). Türkiye gününe göre (`IstanbulTime`) sipariş sayısı, ciro, taşınan kg ve desi, ek ücret ve iade toplamı. Firma kullanıcısı kendi firmasını, site yöneticisi hepsini ya da seçtiği firmayı görür. Panelde tablo ve basit grafik.

**C11. Firmalar ve kullanıcılar.** Site yöneticisi firma ekler ve pasife alır. Kullanıcı ekleme, rol atama. Firma yöneticisi yalnızca kendi firmasına kullanıcı ekler ve `SiteAdmin` rolünü veremez. Parolalar `PasswordHasher` ile saklanır.

### Cila

**C12. Otomatik dağıtım.** `deploy.yml`: `main`'e push'tan sonra başarılı CI koşumunu sunucudaki self-hosted runner izler ve `docker compose --profile full up -d --build` çalıştırır. Hosted runner SSH ile sunucuya bağlanmaz. iOS için Actions işi eklenmez.

**C13. Sağlamlaştırma — tamamlandı.** Genel hız sınırı, HSTS/CSP güvenlik başlıkları, Production'da Swagger/OpenAPI'nin kapatılması, gecelik yedek ve 15 dakikalık çalışma denetimi.

### Zaman kalırsa

**C14. MCP ucu.** Dış AI asistanları için API içinde bir MCP ucu (ayrı konteyner değil): gönderi sorgula ve sefer ara araçları. Canlı destek buna bağlı değildir.

## Dikkat

- Firma yalıtımı en kolay kaçan hatadır. Her admin ucu için `firma2@obikargo.test` ile 1. firmanın kaydına erişmeyi deneyen bir test yaz.
- İzin anahtarı eklersen üç yeri birlikte güncelle: `Domain/Identity.cs` (Tufan'la), seed ve `admin/src/auth/permissions.ts`.
- Uç gerçek veriye bağlanınca `SampleData` içindeki karşılığını ve `TODO(C)` yorumunu sil.
- PR atmadan önce: `dotnet test api/ObiKargo.slnx` ve `cd admin && npm run lint && npm run build`.
