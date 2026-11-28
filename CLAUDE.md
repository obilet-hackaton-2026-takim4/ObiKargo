# ObiKargo

Otobüs firmalarının seferlerindeki boş bagaj kapasitesiyle duraklar arasında kargo taşıdığı bir hackathon projesi.
Üç kişi, her biri kendi AI asistanıyla, paralel çalışıyor. Bu dosya her oturumda yüklenir: kısa tutun.

## Önce bunları oku

1. `docs/plan/00-ortak.md`: kapsam, alan modeli, sözleşme kuralları. Herkes için.
2. Kendi kol dosyan. Yalnızca kendi kolundaki işleri yap:
   - A, çekirdek (Tufan): `docs/plan/A-cekirdek.md`
   - B, web ve mobil (Hakan): `docs/plan/B-web.md`
   - C, sunucu, admin ve DevOps (Taylan): `docs/plan/C-sunucu-admin.md`
3. `docs/plan/kararlar.md`: sonradan alınan kararlar. Çelişki varsa en yeni satır geçerlidir.

## Repo haritası ve sahiplik

| Yol | İçerik | Sahip |
| --- | --- | --- |
| `api/src/ObiKargo.Api/Domain`, `Data` | Entity'ler, DbContext, migration'lar, seed | A |
| `api/.../Features/Lookups`, `Search`, `Orders`, `Tracking`, `Simulation` | Müşteri akışının iş mantığı | A |
| `api/.../Features/Auth`, `Support`, `Admin/*`, `Infrastructure` | Giriş, yetki, canlı destek, admin uçları, e-posta, LLM, Sentry | C |
| `web/` | Müşteri sitesi (React) | B |
| `admin/` | Yönetim paneli (React) | C |
| `mobile/` | Android ve iOS uygulaması (Capacitor, `web` derlemesini sarar). Bkz. `mobile/README.md` | B |
| `docker-compose.yml`, `.github/`, `*/Dockerfile` | Çalıştırma ve CI | C |
| `docs/api/openapi.json`, `*/src/api/schema.d.ts` | Üretilen sözleşme. Elle düzenlenmez | betik |

Başka bir kolun klasöründe değişiklik gerekiyorsa küçük tut, commit mesajında belirt ve sahibine haber ver.

## Komutlar

```bash
docker compose up -d --build            # SQL Server + API (http://localhost:8080/swagger)
cd web && npm ci && npm run dev         # müşteri sitesi: http://localhost:5173
cd admin && npm ci && npm run dev       # yönetim paneli: http://localhost:5174

dotnet test api/ObiKargo.slnx           # veritabanı gerektirmez (bellek içi SQLite)
SQLSERVER_TEST_CONNECTION="<bağlantı dizesi>" dotnet test api/ObiKargo.slnx --filter Category=SqlServer
                                         # eşzamanlılık testleri gerçek SQL Server'da (CI'da otomatik)
cd web && npm run lint && npm run build # admin için de aynısı
./scripts/export-openapi.sh             # sözleşmeyi ve iki uygulamanın TS tiplerini yeniden üretir

# yalnızca A kolu:
cd api && dotnet ef migrations add <Ad> --project src/ObiKargo.Api --output-dir Data/Migrations
```

Demo admin kullanıcıları `docs/plan/00-ortak.md` içinde.

## Değişmez kurallar

1. **Arayüz Türkçe, kod İngilizce.** Kullanıcıya görünen her metin Türkçe. Tanımlayıcılar, yorumlar ve commit mesajları İngilizce.
2. **Gerçek veri yok.** Firma, sefer, plaka ve kişi adları kurgusaldır. İl, ilçe ve otobüs marka/modelleri gerçektir.
3. **Şemanın tek sahibi A koludur.** Entity ve migration'ı yalnızca A değiştirir. Başka kol alan isterse A'dan ister. İki kişinin ürettiği migration'lar birleşmez.
4. **Sözleşme tek doğruluk kaynağıdır.** Controller veya DTO değişince `./scripts/export-openapi.sh` çalıştır ve çıktıyı aynı commit'e koy. Var olan bir alanı kaldırıyor ya da yeniden adlandırıyorsan `docs/plan/kararlar.md` dosyasına bir satır yaz. İstemcilerde tel tipleri elle yazılmaz, `src/api/types.ts` içinden takma adla alınır.
5. **Kapasite ve fiyat tek yerden hesaplanır:** `Domain/Capacity/CapacityCalculator` ve `Domain/Pricing/PriceCalculator`. Aynı formülü başka yerde yeniden yazma.
6. **Firma kullanıcısı yalnızca kendi firmasını görür.** Firmaya ait veri okuyan her admin sorgusu `ICurrentUser.ScopeCompanyId(...)` üzerinden geçer. Başka firmanın kaydı için yanıt 404'tür.
7. **Zaman UTC saklanır ve UTC taşınır.** "Gün" kavramı (arama tarihi, günlük rapor) Türkiye günüdür: `Common/IstanbulTime`. Arayüz saatleri Türkiye saatiyle gösterir.
8. **Gizli bilgi commit edilmez.** Anahtarlar `.env` ve GitHub secret'larından gelir. `.env.example` yalnızca yer tutucu içerir.
9. **Örnek veri yok.** Hiçbir uç sabit örnek yanıt dönmez (eski `SampleData` silindi). Yeni bir uç gerçek veriyle ya da açık bir hatayla gelir.
10. **Küçük commit, yeşil CI.** PR açılmaz, doğrudan `main`'e push edilir. Push'tan önce yerelde `dotnet test api/ObiKargo.slnx` ve `npm run lint && npm run build` (web, admin) çalıştır. `main`'e her push canlıya dağıtılır; kırık bir `main` üç kişiyi ve canlı ortamı birden durdurur. Canlı ortam: `docs/deploy/canli-ortam.md`.
11. **Kesme sırasına uy.** Omurga bitmeden tamamlayıcıya, tamamlayıcı bitmeden cilaya geçme. "Zaman kalırsa" işlerine (mobil, ek satış, MCP) ancak 2. kontrol noktasından sonra başlanır.

## Hata yanıtları

API hataları RFC 7807 `application/problem+json` döner. `title` ve `detail` Türkçedir ve kullanıcıya gösterilebilir. Doğrulama hataları `errors` alanında alan adına göre gelir.
