# ObiKargo Web

ObiKargo, otobüs firmalarının seferlerindeki boş bagaj kapasitesiyle duraklar arasında kargo taşıdığı bir platformdur. Bu klasör, platformun müşteri tarafındaki Türkçe web uygulamasıdır (canlı adres: https://obikargo.co): sefer arama, otobüs seçimi, (demo) ödeme, takip numarası ve gönderi sorgulama.

**Teknolojiler:** React 19 · Vite · TypeScript · React Router · TanStack Query · Tailwind CSS v4

## Komutlar

Node 22+ gerekir.

```bash
npm install        # bağımlılıkları kur
npm run dev        # geliştirme sunucusu: http://localhost:5173
npm run build      # tip kontrolü (tsc -b) + üretim derlemesi (dist/)
npm run lint       # oxlint
npm run preview    # dist/ çıktısını yerelde sun
npm run gen:api    # OpenAPI'den API tiplerini üret (aşağıya bakın)
```

## Klasör yapısı

```
web/
├─ index.html              # lang="tr", varsayılan title/description, Open Graph, JSON-LD
├─ public/                 # robots.txt, sitemap.xml, llms.txt, favicon.svg
└─ src/
   ├─ main.tsx             # giriş noktası: QueryClientProvider + RouterProvider
   ├─ router.tsx           # rota tablosu (Türkçe slug'lar)
   ├─ index.css            # Tailwind + tema renkleri (brand-*) + ortak sınıflar (.btn, .field-input, .card ...)
   ├─ api/
   │  ├─ client.ts         # apiGet / apiPost, ApiError
   │  ├─ types.ts          # schema.d.ts üzerinden takma adlar
   │  ├─ queries.ts        # TanStack Query hook'ları (useCities, useTripSearch, useTracking, useCreateOrder ...)
   │  └─ queryClient.ts    # QueryClient ayarları
   ├─ components/          # Layout, Header, Footer, SearchForm, TripCard, SupportWidget ...
   ├─ pages/               # her rota için bir sayfa; lazyPages.ts hepsini lazy yükler
   ├─ content/legal.ts     # hukuki sayfaların metinleri
   ├─ hooks/               # useDocumentMeta
   └─ lib/                 # paths, format, tripSearch, checkout, errors
```

### Sayfalar

| Yol | Sayfa |
| --- | --- |
| `/` | Ana sayfa + sefer arama formu |
| `/seferler?fromCityId&toCityId&date&kg&desi` | Sefer sonuçları |
| `/odeme` | Demo ödeme + sözleşme onayları (seçilen sefer router `state` ile gelir) |
| `/siparis/:trackingNumber` | Sipariş onayı |
| `/gonderi-sorgula`, `/gonderi-sorgula/:trackingNumber` | Gönderi sorgulama |
| `/hakkimizda`, `/iletisim` | Kurumsal sayfalar |
| `/kvkk`, `/mesafeli-satis-sozlesmesi`, `/tasima-kosullari`, `/cerez-politikasi` | Hukuki sayfalar (`LegalPage` + `content/legal.ts`) |

Yeni sayfa eklerken: `src/pages/` altına bileşeni yazın, `pages/lazyPages.ts` ve `router.tsx` dosyalarına ekleyin, `lib/paths.ts` ile `public/sitemap.xml` dosyalarını güncelleyin.

## API ve proxy

- İstekler `src/api/client.ts` üzerinden, göreli yollarla gider (`/api/public/...`).
- Geliştirmede Vite, `/api` ile başlayan istekleri `http://localhost:8080` adresine yönlendirir (`vite.config.ts` → `server.proxy`). Tarayıcı yalnızca `localhost:5173` ile konuştuğu için CORS ayarı gerekmez. Backend'in 8080 portunda çalışıyor olması yeterlidir.
- API başka bir adresteyse `.env.example` dosyasını `.env.local` olarak kopyalayıp `VITE_API_BASE_URL` değerini verin (örn. `https://api.ornek-adres.example`). Boş bırakılırsa aynı origin kullanılır. Bu durumda API tarafında CORS açık olmalıdır.
- Canlı ortamda Vite proxy'si yoktur: ya `/api` yolu sunucuda (reverse proxy) backend'e yönlendirilmeli ya da derleme sırasında `VITE_API_BASE_URL` verilmelidir.
- Uygulama tek sayfalık (SPA) olduğu için statik sunucu, bulunamayan yolları `index.html` dosyasına düşürmelidir (örn. nginx `try_files $uri /index.html`).

## API tiplerini yeniden üretme

Tel tipleri `docs/api/openapi.json` sözleşmesinden üretilir:

```bash
npm run gen:api   # ../docs/api/openapi.json → src/api/schema.d.ts
```

`src/api/types.ts` bu çıktıya kısa takma adlar verir; uygulama tipleri oradan alır. Yeni bir tipe ihtiyaç olursa elle yazmayın, `types.ts` içine takma ad ekleyin. `schema.d.ts` elle düzenlenmez; API değiştikçe komut yeniden çalıştırılır.

## Tasarım dili

Referans: obilet ve enuygun'un arama ve sonuç akışı, daha sade ve mobil öncelikli.

- **Renkler** `src/index.css` içindeki `@theme` bloğunda. `brand-*` (lacivert/mavi) güven ve gezinme için, `accent-*` (turuncu) yalnızca ekrandaki ana eylem için (`Sefer Ara`, `Seç`, `Öde`). Nötrler Tailwind `slate`.
- **Yazı tipi** Plus Jakarta Sans (`@fontsource-variable`, kendi sunucumuzdan; Google'a istek gitmez).
- **İkonlar** `lucide-react`. Emoji ikon olarak kullanılmaz; süs ikonlarına `aria-hidden="true"`.
- **Hazır sınıflar** (`@layer components`): `btn` + `btn-primary | btn-accent | btn-secondary | btn-ghost`, `btn-lg`, `icon-btn`, `field-label`, `field-input`, `field-hint`, `field-box` (arama formundaki etiketli kutu), `card`, `chip` (`aria-pressed` ile seçili), `badge`, `skeleton`, `section-title`, `eyebrow`, `link`, `container-page`.
- **Bileşenler**: `PageHeader`, `StatusMessage` (yükleniyor/boş/hata), `Notice`, `CheckoutSteps`, `CompanyAvatar`, `DesiCalculator`, `Logo`.
- **Sayfa iskeleti**: `Layout` içerik genişliğini sınırlamaz; her sayfa içeriğini `container-page` ile sarar, tam genişlik bantlar (ana sayfa hero'su, sefer özeti) bunun dışında kalır.
- **Kurallar**: dokunma hedefi en az 44px, form girdileri 16px, görünür odak halkası, `prefers-reduced-motion` desteklenir. 360, 768 ve 1280 genişlikte yatay kaydırma yok.

## Notlar

- **TypeScript 5.9'a sabitlendi.** Vite şablonu TypeScript 7 ile gelir; ancak `openapi-typescript` TypeScript 5 derleyici API'sine ihtiyaç duyduğu için `gen:api` TypeScript 7 ile çalışmaz.
- **Lint aracı oxlint.** Güncel Vite şablonu ESLint yerine oxlint ile gelir; şablondaki ayar korunmuştur (`.oxlintrc.json`).
- Ödeme ekranı gerçek tahsilat yapmaz.
- Hukuki metinler (`src/content/legal.ts`) hackathon için yazılmıştır; bir hukukçu incelememiştir ve hukuki danışma niteliği taşımaz.
- İletişim e-postası `destek@obikargo.co` (footer, iletişim sayfası ve `index.html`).
- Canlı adres `https://obikargo.co`; `sitemap.xml`, `robots.txt`, `llms.txt` ve `index.html` bu alan adını kullanır. Site başka bir alan adına taşınırsa bu dosyalar güncellenmelidir.
- Sayfa başlığı ve açıklaması `useDocumentMeta(title, description)` ile ayarlanır; her sayfanın başında bir kez çağrılır.
