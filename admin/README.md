# ObiKargo Yönetim Paneli

Site yöneticileri ve otobüs firması kullanıcıları için yönetim paneli. Şu an **iskelet** halinde: giriş, yetki, menü ve rota altyapısı gerçek; sayfa gövdeleri yer tutucu.

React 19 · Vite · TypeScript · React Router · TanStack Query · Tailwind CSS v4

## Komutlar

```bash
npm install
npm run dev       # http://localhost:5174  (/api istekleri http://localhost:8080 adresine yönlendirilir)
npm run build     # tip kontrolü (tsc -b) + üretim derlemesi (dist/)
npm run lint      # oxlint (.oxlintrc.json)
npm run preview   # dist/ çıktısını 5174 portunda sunar
npm run gen:api   # ../docs/api/openapi.json -> src/api/schema.d.ts
```

API başka bir adresteyse `.env.example` dosyasını `.env` olarak kopyalayıp `VITE_API_BASE_URL` değerini verin. Boş bırakılırsa istekler aynı adrese gider (geliştirmede Vite vekili).

## Klasör yapısı

```
src/
  api/         client.ts (fetch sarmalayıcı, ApiError), schema.d.ts (üretilir), types.ts (takma adlar), queryClient.ts
  auth/        permissions.ts, session.ts (token), AuthProvider, useAuth, RequireAuth, RequirePermission
  navigation/  menu.ts (ekranların tek listesi), AppRoutes.tsx (rotalar bu listeden üretilir)
  layout/      AppLayout, Sidebar, TopBar
  components/  PageHeader, PlaceholderPage, FullPageMessage
  pages/       Her ekran için bir dosya
```

## Yetkiler ve menü nasıl çalışır?

- Giriş (`POST /api/admin/auth/login`) sonrası token `localStorage`'da tutulur; sayfa yenilenince kullanıcı `GET /api/admin/auth/me` ile yüklenir.
- Yetki anahtarları `src/auth/permissions.ts` içindeki `Permissions` sabitindedir ve API'deki anahtarlarla birebir aynı olmalıdır. Kullanıcının yetkileri `/me` yanıtındaki `permissions` dizisinden gelir; site yöneticisine arayüzde otomatik yetki verilmez.
- **Ekranların tek kaynağı `src/navigation/menu.ts` dosyasıdır.** Yan menü bu listeden yalnızca kullanıcının erişebildiği öğeleri çizer; rotalar da aynı listeden üretilir ve her biri `RequirePermission` ile sarılır. Yetkisiz kullanıcı adresi elle yazsa bile ekran yerine "Yetkiniz yok" sayfasını görür.
- `siteAdminOnly: true` olan öğe, yetkiye ek olarak `isSiteAdmin` ister (ör. Firmalar).
- Sayfa içindeki düğme ve bölümler için: `const { hasPermission } = useAuth()` ve `hasPermission(Permissions.ShipmentsMeasure) && <.../>`. Örnek: `pages/ShipmentDetailPage.tsx`.
- API 401 dönerse oturum silinir ve `/giris` sayfasına gidilir (`api/client.ts`). Asıl güvenlik API'dedir; arayüzdeki kontroller yalnızca kullanıcının göremeyeceği şeyi göstermemek içindir.

## Yeni ekran eklemek

1. `src/pages/` altına sayfa bileşenini yazın (ör. `StopsPage.tsx`).
2. `src/navigation/menu.ts` içindeki `menuItems` dizisine bir satır ekleyin:
   ```ts
   { label: 'Duraklar', path: '/duraklar', permission: Permissions.TripsManage, component: StopsPage },
   ```
   Menü öğesi ve korumalı rota birlikte oluşur. Detay sayfası için öğeye `subRoutes: [{ path: '/duraklar/:id', component: StopDetailPage }]` ekleyin; alt rota aynı yetkiyi devralır.
3. Yeni bir yetki anahtarı gerekiyorsa önce `permissions.ts` dosyasına ekleyin (API ile aynı metin).
4. Veri için `api` ve TanStack Query kullanın:
   ```ts
   const trips = useQuery({
     queryKey: ['trips', { date, page }],
     queryFn: ({ signal }) => api.get<Paged<TripListItem>>('/api/admin/trips', { query: { date, page }, signal }),
   })
   ```
   Hata metni için `getErrorMessage(error)` kullanın.

`AppRoutes.tsx` dosyasına elle panel rotası eklemeyin; menü ile rota korumaları birbirinden kopar.

## API tipleri

Tel tipleri `docs/api/openapi.json` sözleşmesinden üretilir: `npm run gen:api` komutu `src/api/schema.d.ts` dosyasını yazar. `src/api/types.ts` bu çıktıya kısa takma adlar verir. Yeni bir tipe ihtiyaç olursa elle yazmayın, `types.ts` içine takma ad ekleyin. `schema.d.ts` elle düzenlenmez.

## Demo kullanıcıları

API'nin örnek verisiyle gelir; giriş sayfasında yalnızca geliştirme modunda (`npm run dev`) gösterilir.

| Rol | E-posta | Şifre |
| --- | --- | --- |
| Site yöneticisi | `admin@obikargo.test` | `Admin123!` |
| Firma kullanıcısı | `firma@obikargo.test` | `Firma123!` |
