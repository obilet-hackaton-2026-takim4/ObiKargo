# A kolu: çekirdek (Tufan)

> Durum (2026-11-28 gece, denetim): A1–A8 tamam ve canlıda (örnek veri kaldırıldı). C kolunda kapatılanlar: alıcıya onay e-postası (`receiver.email`, isteğe bağlı; siparişte saklanmıyor), dördüncü onay (`acceptances.measurementDifference`, zorunlu), eşzamanlılık yolunun gerçek SQL Server'da sınanması (CI'da her push'ta), takip numarası çakışmasında yeni numarayla yeniden deneme. Açık: alıcı e-postasının saklanması (şema) ve gişeye getirilmeyen siparişin `Paid` kalması (karar); ikisi de `acik-eksikler.md` içinde. Aşağıdaki metin başlangıçtaki plandır.

Önce `00-ortak.md` dosyasını oku. Bu kol müşteri akışının iş mantığının, şemanın ve simülasyonun sahibidir.

## Senin alanın

- `api/src/ObiKargo.Api/Domain`, `Data` (entity, migration, seed)
- `api/src/ObiKargo.Api/Features/Lookups`, `Search`, `Orders`, `Tracking`, `Simulation`
- `api/tests` içinde bu özelliklerin testleri

Şemayı yalnızca sen değiştirirsin. Hakan ya da Taylan alan isterse migration'ı sen üretirsin.

## Hazır olanlar

- 21 tablo, ilk migration, seed (iller, ilçeler, istasyonlar, firmalar, otobüsler, tarifeler, 14 günlük sefer).
- `CapacityCalculator` ve `PriceCalculator`, testleriyle.
- `Lookups` uçları gerçek veriyle çalışıyor.
- `Search`, `Orders`, `Tracking` uçları gerçek veritabanı ve iş kurallarıyla çalışır; örnek veri kullanmaz.
- `SimulationService` sefer ufkunu 14 gün ileride tutar; ayrıca beş dakikada bir rastgele rotada demo seferi üretir.

## İşler

Sıra önemlidir. A1, A2, A3 bitmeden 1. kontrol noktası geçilmez ve diğer iki kol gerçek veriyle deneyemez.

### Omurga

**A1. Sefer arama** (`GET /api/public/trips/search`)
- Verilen Türkiye gününde (`IstanbulTime.DayRangeUtc`) kalkış ilinden geçip sonra varış iline uğrayan seferleri bul. Durak sırası doğru yönde olmalı.
- Geçmişte kalan ve `Scheduled` olmayan seferleri ele.
- Her sefer için bindiği ve indiği durak arasındaki segmentlerde `CapacityCalculator.FreeOnJourney` hesapla. İstenen kg ve desi sığmıyorsa listeleme.
- Fiyatı firmanın aktif tarifesi ve iki durak arasındaki mesafeyle `PriceCalculator.Calculate` üzerinden hesapla.
- Kabul: İstanbul'dan Ankara'ya arama ile aynı seferin ara durağı olan Bolu'ya arama farklı fiyat ve farklı boş kapasite verebilir. Kapasitesi yetmeyen sefer listede yoktur. Kalkış saatine göre sıralıdır.

**A2. Sipariş oluşturma** (`POST /api/public/orders`)
- Tek transaction içinde: kapasiteyi yeniden kontrol et, ilgili `TripSegment` satırlarına kg ve desi ekle, `Customer`, `Order`, `Cargo`, `Payment` (tür `Charge`, durum `Succeeded`) ve `ShipmentEvent` (`OrderCreated`) yaz.
- Tarife oranlarını siparişe kopyala.
- Eşzamanlı iki sipariş aynı son yeri alamaz: `TripSegment.RowVersion` çakışmasında bir kez yeniden dene, yine sığmıyorsa 409 dön ("Bu seferde yer kalmadı").
- Takip numarası üret: `OBK` + 10 rakam, benzersiz indeks var.
- Kart bilgisi saklanmaz. Yalnızca son dört hane `Payment.CardLast4` alanına yazılır.
- Kabul: sipariş sonrası aynı arama daha az boş kapasite gösterir. Kapasiteyi aşan sipariş 409 döner ve hiçbir satır yazılmaz.

**A3. Gönderi sorgulama** (`GET /api/public/tracking/{trackingNumber}`)
- Mantığı bir servise koy (örnek ad `ITrackingService`). Taylan'ın canlı destek aracı aynı servisi çağıracak.
- Olayları zamana göre sırala. İl, ilçe ve istasyon adı olayın istasyonundan gelir.
- Bulunamayan numara 404 döner.
- Kabul: A2 ile oluşan numara sorgulanınca en az `OrderCreated` olayı görünür.

**A4. Simülasyon job'u** (`Features/Simulation`)
- Her turda (varsayılan 60 saniye, `Simulation:IntervalSeconds`, en az 10):
  - Yaklaşan seferlerin segmentlerinde koltuk satışını artır. Kalkışa yaklaştıkça doluluk artsın, koltuk sayısını aşmasın.
  - Az sayıda sahte sipariş üret (`IsSimulated = true`). A2'deki servisi kullan, kapasite kuralını atlama.
  - Saati gelen seferleri ilerlet: `Scheduled`, `Departed`, `Completed`. Seferdeki kargolar için `DepartedStop`, `ArrivedAtStop`, `ReadyForPickup` olaylarını durak saatlerine uygun yaz ve sipariş durumunu güncelle.
  - Sefer ufkunu tamamla (hazır).
- Ayrıca her `Simulation:RandomTripSeconds`'ta (varsayılan 300 sn, 0 kapatır) katalogdaki bütün güzergâhlara iki yönde birer ek sefer açılır. Bilerek sınırsız; gerekçesi `kararlar.md`'de.
- Bir turdaki hata job'u durdurmamalı: yakala, logla, sonraki turda devam et.
- Kabul: uygulama 10 dakika açık kaldığında aynı aramanın boş kapasitesi değişir ve en az bir gönderi `InTransit` durumuna geçer.

**A5. Rezervasyon düzeltme servisi**
- Taylan'ın ölçüm ucu için: bir siparişin segmentlerdeki kg ve desi yükünü beyandan gerçek değere çeker.
- Gerçek değer kalan kapasiteyi aşsa bile kargo zaten gişededir: düzeltmeyi uygula, reddetme.
- Fiyat farkını bu servis hesaplamaz. O iş `PriceCalculator.Settle` ile ölçüm ucundadır.
- Taylan bunu beklemeden başlayabilsin diye arayüzü (interface) erken yaz, gövdesini sonra doldur.

### Tamamlayıcı

**A6. Sipariş e-postası.** A2 başarılı olunca `IEmailSender` ile alıcıya ve gönderene takip numarasını gönder. Gönderim hatası siparişi geri almaz, loglanır. SMTP uygulaması Taylan'da.

**A7. Arama önbelleği.** Arama sonucunu `IMemoryCache` ile kısa süre (30 saniye) tut. Anahtar: kalkış, varış, gün. Kapasite filtresini ve fiyatı önbellekten sonra uygula ki farklı kg/desi aynı girdiyi kullansın. Sipariş yazılınca ilgili girdiyi düşür.

**A8. Testler.** Arama (yön, kapasite, ara durak), sipariş (kapasite düşer, aşım 409), takip (olay sırası) için bellek içi SQLite testleri. `TestSupport.cs` içindeki `ApiFactory` hazır.

### Zaman kalırsa

**A9. Ek satışlar.** Sigorta gibi kalemler. `Order.ExtrasJson` alanı bunun için ayrıldı, şema değişikliği gerekmez. Sözleşmeye alan eklenir, Hakan arayüzünü yapar.

## Dikkat

- Segment yükünü yalnızca A2 ve A5 değiştirir. Başka hiçbir yer `TripSegment.CargoKg` ya da `CargoDesi` yazmaz.
- Uç gerçek veriye bağlanınca `SampleData` içindeki karşılığını ve `TODO(A)` yorumunu sil.
- Yanıt şeklini değiştirmen gerekirse sözleşmeyi yeniden üret ve aynı PR'a koy.
