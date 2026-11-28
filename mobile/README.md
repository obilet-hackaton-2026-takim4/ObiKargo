# ObiKargo mobil uygulaması

Capacitor 8 ile `web` derlemesini saran Android ve iOS uygulaması (plan: B11). Ayrı bir mobil arayüz yok:
uygulama sitedeki akışın aynısıdır (sefer arama, ödeme ve sigorta, sipariş onayı, gönderi takibi, canlı destek)
ve canlı API'ye (`https://obikargo.co`) bağlanır. GitHub Actions'ta mobil işi yoktur, derleme yerelde yapılır.

## Gerekenler

- Node 22+
- Android: Android Studio (JDK 21 ve Android SDK onunla gelir)
- iOS: Xcode 16+ olan bir Mac

## Derleme

```bash
cd mobile
npm ci
npm run sync          # web'i mobil ayarlarıyla derler (www/) ve android/ ile ios/ içine kopyalar
npm run open:android  # Android Studio'da aç, Run ile emülatöre ya da telefona kur
npm run open:ios      # Xcode'da aç, Signing'de takımı seç, Run
```

Komut satırından APK: `npm run sync && cd android && ./gradlew assembleDebug`
(çıktı: `android/app/build/outputs/apk/debug/app-debug.apk`).

Web'de bir şey değişince yalnızca `npm run sync` yeterli; yerel projeler yeniden üretilmez.

## Nasıl çalışır

- `npm run build:web`, web'i `VITE_API_BASE_URL=https://obikargo.co` ve `VITE_SITE_URL=https://obikargo.co` ile
  `mobile/www` klasörüne derler. Sitenin kendi derlemesine (`web/dist`) dokunmaz.
- Uygulama web görünümünü `capacitor://localhost` (iOS) ve `https://localhost` (Android) adresinden açar. API bu iki
  adrese CORS izni verir (`api/src/ObiKargo.Api/appsettings.json`, test: `MobileCorsTests`).
- Yeni sekmede açılan bağlantılar (ödeme adımındaki sözleşmeler) `VITE_SITE_URL` sayesinde sistem tarayıcısında
  açılır, uygulamadaki form kaybolmaz.
- Çentikli ekranlar için web `viewport-fit=cover` ve `env(safe-area-inset-*)` boşlukları kullanır (üst menü, alt
  bilgi, destek düğmesi ve paneli). Tarayıcıda bu değerler 0 olduğu için sitede görünüm değişmez.
- Android'in geri tuşu `@capacitor/app` eklentisiyle uygulama içinde bir önceki sayfaya döner (eklenti yokken tuş
  hangi sayfada basılırsa basılsın uygulamayı kapatıyordu). İlk sayfada tuş bir şey yapmaz.
- Uygulama her zaman açık temadadır (Android `Theme.AppCompat.Light`, iOS `UIUserInterfaceStyle = Light`), durum
  çubuğu simgeleri koyudur.

## Simge ve açılış ekranı

`npm run assets` önce `scripts/make-assets.mjs` ile `assets/` içindeki kaynak görselleri (sitedeki logo işareti,
marka renkleri) üretir, sonra `@capacitor/assets` ile tüm Android ve iOS boyutlarını yazar.

## Kapsam dışı

Push bildirimi, kamera veya QR, çevrimdışı mod, mağaza yayını, imzalı sürüm derlemesi.
