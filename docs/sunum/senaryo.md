# Sunum senaryosu

> 29 Kasım 2026. 5 dakika canlı demo + 3 dakika soru-cevap. Konuşmacı metni, slayt metinleri, video kurgusu, demo akışı ve soru-cevap.
> Kaynak: `docs/plan/00-ortak.md`, `web/src/pages` (About, Home), proje hafızası ve git geçmişi. Sayılar üretimde yeniden doğrulanır.

## 1. Konuşmacı metni

### 0:00–0:10 Açılış videosu (slayt 1)

Video tam ekranda izlenir; kimse konuşmaz. Konuşan video bitince başlar.

### 0:10–0:40 Problem (slayt 2)

> Elif, İstanbul'dan Ankara'ya annesine küçük bir paket göndermek istiyor. Ekspres kargo pahalı, normal kargo iki gün. Oysa bu akşam Ankara'ya giden otobüslerin bagajında kilolarca yer boş kalacak.
>
> (Canlıda okunur) Az önce aradığım tek bir seferin bagajında … kilo yer var.

Tek rakam: canlı arama sonucunda bir seferin yanında görünen boş kg. Slaytta aynı sayı, "demo verisi" notuyla. Yedek: "On boş koltuk, iki yüz elli kilo boş bagaj demek; her yolcunun bagaj payı yirmi beş kilo."

### 0:40–1:00 Çözüm (slayt 3)

> ObiKargo, otobüs seferlerinin boş bagajını kargoya açar. Üç adım: seferi bul, öde ve istasyona bırak, sonra takip et.

### 1:00–3:30 Canlı demo (ekranda ürün)

| SN | Adım | Süre | Not |
| --- | --- | --- | --- |
| 1:00–1:30 | obikargo.co, arama: İstanbul → Ankara, bugün, 5 kg | 30 sn | Sonuç listesi: sefer, fiyat, boş kapasite |
| 1:30–2:15 | Sefer seç, gönderici ve alıcı bilgisi, dört onay, ödeme | 45 sn | Bilgiler hazır kopyalanır; dummy ödeme |
| 2:15–2:35 | Takip numarası; takip sayfasında olay zinciri | 20 sn | Hazır takip numarası: tamamlanmış bir gönderi |
| 2:35–3:10 | Panel: gönderiyi tart, gerçek ölçümü gir, fark otomatik çözülür | 35 sn | Panel sekmesi önceden açık ve giriş yapılmış |
| 3:10–3:30 | Canlı destek: "Kargom nerede?" | 20 sn | Süre yetmezse atlanır |

Hazırlık: iki sekme açık (müşteri sitesi, panel), formlar önceden doldurulmuş metinle, tamamlanmış bir gönderinin takip numarası hazır, panel girişi yapılmış. Terminal ve kod gösterilmez.

### 3:30–4:20 AI ile nasıl yaptık (slayt 4)

> Üç kişi, her biri kendi AI asistanıyla, paralel çalıştı. Dosya sahipliği kuralları sayesinde çakışma olmadan.
>
> İşi AI'a verirken doğrulamayı bizde tuttuk: API sözleşmesi ve tipler betikle üretiliyor, her özellik önce testle başlıyor, her push'ta CI çalışıyor. Şu an iki yüz kırk beş otomatik test var. Canlıda uçtan uca sipariş verip kapasiteyi ve fiyatı elle kontrol ettik.

Kanıt: test ve uç sayıları (ek slayt A4), canlı site.

### 4:20–5:00 Etki ve sonraki adım (slayt 5)

> oBilet'in elinde zaten seferler, güzergâhlar ve istasyonlar var. ObiKargo bunlara sıfır yeni araçla sefer başına ek gelir getiriyor; gönderici için tek gecede teslim.
>
> Üretime geçiş üç adım: gerçek firma ve sefer verisi, gerçek ödeme, firma paneli bağlantısı. Mobil uygulamanın iskeleti hazır.

Dürüstlük notu: hackathon kapsamında ödeme örnek, firma ve sefer verisi kurgusal.

### 5:00 Kapanış (slayt 6)

> ObiKargo. Kargonuz otobüsle yola çıksın. obikargo.co.

Ekip: Tufan, Hakan, Taylan (soyadlar ve roller ekibe sorulur).

### Süre disiplini (toplam 5:00, video dahil)

- Geç kalırsan sırayla at: (1) canlı destek adımı (3:10), (2) AI slaytını tek cümleye indir, (3) "üretime geçiş" cümlesi.
- Asla atma: demo ve etki.
- Demoda bir adım takılırsa konuşmayı sürdür ve bir sonraki adıma geç.
- Kürsü kartı: `dist/deck/kursu-karti.png` (telefon) ve `.pdf` (aynı boyut, basılı).

## 2. Slayt metinleri

Her slayt tek mesaj. Gövde metni 1920×1080 tuvalde en az 48 px (24 punto karşılığı), başlık en az 72 px.

### Ana slaytlar

| # | Başlık | İçerik |
| --- | --- | --- |
| 1 | Açılış videosu | Tam ekran video, otomatik başlar. PDF ve PNG'de videonun ilk karesi ve küçük logo |
| 2 | Boş bagaj, pahalı kargo | Büyük sayı: canlıdaki boş kg, not "tek seferin boş bagajı · demo verisi". İki madde: "Küçük paket: pahalı ya da yavaş" · "Her gece yüzlerce otobüs boş bagajla yola çıkıyor" |
| 3 | Otobüsün boş bagajı, göndericinin kargo ağı | Üç adım: "1 Sefer bul" · "2 Öde, istasyona bırak" · "3 Takip et" |
| 4 | AI ile nasıl yaptık | Üç madde: "3 kişi × 3 AI asistanı, paralel" · "Sözleşme önce, test önce" · "245 test, her push'ta CI, canlıda doğrulandı" |
| 5 | oBilet için: sıfır yeni araç, sefer başına ek gelir | Sol üç madde: "Mevcut seferler ve istasyonlar" · "Göndericiye tek gecede teslim" · "Firmaya sefer başına ek gelir". Sağ: "Üretime geçiş: gerçek veri → gerçek ödeme → panel bağlantısı" |
| 6 | Teşekkürler | Logo, "Kargonuz otobüsle yola çıksın.", "obikargo.co", ekip |

### Ek slaytlar (soru-cevap yedeği, sunulmaz)

| Kod | Başlık | İçerik |
| --- | --- | --- |
| A1 | Teknoloji | ".NET 10 API · React müşteri sitesi ve panel · SQL Server · MCP ucu · CI/CD". Basit mimari diyagramı |
| A2 | Kapasite ve fiyat | "boş = bagaj kapasitesi − satılan koltuk × 25 kg − segmentteki kargo" · "fiyat = taban ücret + birim × birim fiyatı + birim × mesafe × km fiyatı" · "birim = max(kg, desi)" |
| A3 | Firma tarafı | "Tart, ölç, farkı otomatik çöz: ek ücret ya da iade". Panel ya da müşteri sitesi ekran görüntüsü |
| A4 | Rakamlarla | "81 il · 973 ilçe · 10 firma (kurgusal) · günde 240 sefer · 42 uç · 245 test" |
| A5 | Dış asistanlar ve canlı destek | "ChatGPT ya da Claude ObiKargo'yu sorabilir: search_trips, track_shipment (salt okunur MCP ucu)". "Canlı destek gönderiyi okuyup yanıt verir; cevap yoksa talep açar" |

## 3. Video kurgusu

| SN | Görüntü | Kaynak | Ses |
| --- | --- | --- | --- |
| 0,0–3,5 | Gece otoyolda otobüs yaklaşır, farlar büyür | Klip A (K1'den) | Alçak motor uğultusu |
| 3,5–6,5 | Bagaj kapağı açılır, paketler yerleşir | Klip B (K2'den) | Kapak sesi, hafif vuruş |
| 6,5–8,3 | Türkiye haritasında güzergâh çizgileri sırayla yanar | SVG animasyon | Yükselen ton |
| 8,3–10,0 | Logo ve "Kargonuz otobüsle yola çıksın." | HTML'den PNG, ffmpeg | Soft vuruş, müzik bitişi |

Yedek (kredi ya da zaman yetmezse): K1 ve K2 kareleri üzerinde yavaş kaydırma (Ken Burns) + harita + logo. Aynı süre, aynı ses.

## 4. Soru-cevap: 10 soru, 20 saniyelik cevaplar

| # | Soru | Cevap |
| --- | --- | --- |
| 1 | Maliyeti ne? | Tek sunucu ve veritabanı; kargo başına yeni araç yok. Marjinal maliyet, sefer başına ek işlem. |
| 2 | Ölçeklenir mi? | Kapasite segment bazlı hesaplanır; sefer ve güzergâh ekledikçe ağ büyür. Aynı son koltuk için eşzamanlı rezervasyon gerçek SQL Server'da test edildi. |
| 3 | Güvenlik ve KVKK? | Firma kullanıcısı yalnız kendi firmasını görür; başka firmanın kaydı 404. İzin anahtarları uçlarda zorunlu. Dört zorunlu onay ve KVKK metinleri var; veri kurgusal. |
| 4 | Gerçek veriyle çalışır mı? | Evet, sözleşme hazır: firma, otobüs, tarife ve sefer uçları var. Hackathonda veri kurgusal. |
| 5 | Rakipler kim? | Ekspres kargo hızlı ama pahalı; bayi ağı yaygın ama yavaş. Biz zamanlamayı otobüs seferlerinden alıyoruz, yeni ağ kurmuyoruz. |
| 6 | Üretime ne kadar sürede? | Gerçek veri beslemesi, ödeme entegrasyonu ve firma paneli bağlantısıyla birkaç hafta. Mobil iskelet hazır. |
| 7 | AI hata yaparsa? | Canlı destek yalnız okuma araçlarını kullanır: sefer ara, gönderi sorgula. Güvenilir cevap yoksa destek talebi açar. MCP ucu salt okunur. |
| 8 | Neden bu fikir? | oBilet'in elinde sefer, güzergâh ve istasyon ağı zaten var. Boş bagaj kullanılmayan bir varlık. |
| 9 | Kayıp ve hasarda sorumluluk? | Taşıma koşulları ve ölçüm farkı sözleşmede açık; fark iade ya da ek ücret olarak otomatik çözülür. Sigorta ek satış olarak planlı. |
| 10 | Fiyat nasıl hesaplanıyor? | Taban ücret, birim fiyatı ve mesafe başına fiyatın toplamı; birim kilo ya da desinin büyüğü. Sipariş anındaki tarife sipariye kopyalanır, sonradan değişmez. |

Muhtemel takip soruları için ek slaytlar: maliyet → A1, ölçek → A2, güvenlik → A1, rakip → A2, AI → A5.
