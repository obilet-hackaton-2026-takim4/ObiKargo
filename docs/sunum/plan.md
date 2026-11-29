# ObiKargo sunum planı

> **Durum:** tasarım, onay bekliyor. Sunum büyük olasılıkla bugün (29 Kasım 2026).
> **Kapsam:** final sunumunun üç parçası: 10 saniyelik açılış videosu, slayt destesi, teslim kalemleri; ve bunları üreten hat.

## 1. Amaç

oBilet iç hackathon finalindeki sunumu (5 dakika canlı demo + 3 dakika soru-cevap) üç varlıkla desteklemek: ilk 10 saniyede çalan açılış videosu, en çok 6 slaytlık deste ve teslim kalemleri.

Üç varlık tek görsel dilden konuşur: aynı anahtar kareler, aynı palet, aynı slogan. Slogan sitedeki ana başlıktır: **"Kargonuz otobüsle yola çıksın."**

Başarı ölçütü: jüri ilk 10 saniyede ne sunulduğunu anlar; slaytlar konuşanı yavaşlatmaz; hiçbir karede bozuk Türkçe karakter, yapay zekânın uydurduğu harf ya da filigran yoktur; teslim kalemleri eksiksizdir.

## 2. Kararlar

29 Kasım 2026'da alınan kararlar. Bir karar değişirse bu tablo ve ilgili bölüm birlikte güncellenir.

| Konu | Karar |
| --- | --- |
| Sunum formatı | 5 dakika canlı demo + 3 dakika soru-cevap (katılımcı kiti) |
| Üretim yaklaşımı | Hibrit: önce anahtar kareler (still), sonra hareket; slayt metni gerçek slaytta kalır |
| Bütçe | Ücretsiz araçlar temel; ek olarak Higgsfield Lite Annual (100 kredi/ay) satın alınır (bölüm 3.2) |
| Yönetmen ajanı | Zaman dar olduğu için bu oturum (OpenCode). Codex `gpt-6-luna` (`high`) inceleme işlerinde: soru-cevap hazırlığı, teslim kalemleri denetimi |
| Higgsfield | Ücretsiz plandan Lite Annual'a geçiş. Lite alınmazsa kamera Google Flow |
| Dil | Sunum metni Türkçe; üretim prompt'ları İngilizce |

## 3. Araştırma özeti

Kritik iddialar 29 Kasım 2026'da birinci elden kaynaklardan doğrulandı. Kaynaklar bölüm 6'da.

### 3.1 Sunum formatı: katılımcı kiti

Etkinliğin resmi sayfası bulunamadı. Tek genel kaynak, `@obilet.com` e-postalı bir yazarın yayımladığı katılımcı kiti (`EgKhaN/obilet-hackathon-kit`). Kit, ekibin yığınına uymayan Supabase ve Vercel kararları içeriyor; tarih ve format bilgileri yine de en iyi eldeki kaynak. Ekip teyit eder.

- Etkinlik: "28–29 Kasım 2026 oBilet iç hackathonu", Cumartesi 10:00 – Pazar 16:00.
- Final: **5 dakika canlı demo + 3 dakika jüri soru-cevap.**
- Hedef teslim **Pazar 15:30**; resmi son 16:00. Kod dondurma Pazar 12:00.
- Teslim kalemleri: (1) çalışan MVP, link ve sürüm; (2) kaynak kod ve kurulum kılavuzu; (3) bileşenler ve sınırlamalar; (4) AI kullanım özeti (3–5 örnek, doğrulama, kanıt).
- AI puanı ürünün AI özelliğine değil, geliştirmede AI'ın nasıl kullanıldığına veriliyor; jüri bunu ayrıca puanlıyor.
- Jüri yöneticilerden oluşuyor. Kitin koç notu: en çok 6 slayt, her slayt tek mesaj, demo ana öğe.

Kitin önerdiği 5 dakikalık akış:

| Zaman | Bölüm |
| --- | --- |
| 0:00–0:40 | Problem: tek kullanıcı hikâyesi + tek rakam |
| 0:40–1:00 | Çözüm: tek cümle |
| 1:00–3:30 | Canlı demo: tek akış, hazır veri, terminal veya kod yok |
| 3:30–4:20 | AI ile nasıl yaptık: 2–3 somut örnek + doğrulama yaklaşımı |
| 4:20–5:00 | Etki ve sonraki adım: oBilet için ölçülebilir fayda, üretime geçiş yolu |

Soru-cevap için muhtemel konular (kit): maliyet, ölçeklenme, güvenlik ve KVKK, gerçek veri, rakipler, üretime geçiş süresi, AI hatası, neden bu fikir. Her birine 20 saniyelik cevap hazırlanır.

### 3.2 Açılış videosu ve slayt hakkında kaynak tavsiyeleri

- **Dur-izle videosu risk.** Yatırım sunumu kaynakları (Y Combinator, StartupValley) dur-izle videosuna karşı. Zorunlu canlı demolu bu formatta aktarılabilir ders: kurulum saniyeleri 5 dakikadan gider. Video isteniyorsa 30 saniyenin altında ve sessiz, konuşanın arkasında.
- **Karar:** 10 saniyelik video korunur (kullanıcının isteği), ama sessiz izletilmez. Konuşan video çalarken 0:02'de kullanıcı hikâyesine başlar.
- **Video dayanıklılığı:** MP4 desteye gömülür, bağlantı verilmez. Yanında ayrı MP4, GIF ve ekran görüntüsü taşınır.
- **Demo yedeği:** Bir gece önce temiz demo kaydı alınır ve yerelde saklanır; ağ 30. saniyede ölebilir.
- **Slayt:** Kawasaki 10/20/30; slayt başına tek fikir; jüri aynı anda okuyup dinleyemez.
- **Video açılışının puana etkisini ölçen çalışma bulunamadı.**

### 3.3 "codex gpt 6 luna high" nedir

- Bu, Codex'teki `gpt-6-luna` modelinin `high` muhakeme ayarıdır. Modelin girdisi metin ve görsel, çıktısı yalnız metindir.
- OpenAI, Free ve Go planları için Luna'yı önerir ve "For Luna, start with High" der.
- Codex'in görsel üretimi ayrı bir araçtır (`$imagegen`, altyapısında `gpt-image-2`). OpenAI'ın fiyatlandırma sayfası açıkça yazar: "Image generation isn't available on the Free plan."
- Sonuç: Luna High ücretsiz ve elverişli bir yardımcıdır (senaryo, prompt, HTML/CSS, ffmpeg). Pikselleri başka araç üretir.

### 3.4 Higgsfield: ücretsiz plan mı, Lite Annual mı

**Ücretsiz plan finallerde kullanılamaz:**

- Ücretsiz planda üretimlerde görünebilir Higgsfield filigranı taşınabilir. Filigran hesap türüne bağlıdır, modele değil, ve üretim sırasında gömülür; sonradan ücretli plana geçilse bile eski dosyada kalır.
- Ücretsiz planda "Start & End Frame" kontrolü yoktur.
- Seedance 2.5, Veo ve 1080p Kling ücretli planlardadır.
- MCP ve CLI'dan her üretim kredi yakar. "Unlimited" yalnız web sitesinde geçerlidir.

**Lite Annual bu engelleri kaldırır.** Plan kartı (kullanıcının ekran görüntüsü): ayda 1 dolar, yıllık faturalandırma (liste ayda 7 dolar); 100 kredi/ay; 50 Nano Banana Pro görsel ya da yaklaşık 7 Seedance 2.5 video; 6 paralel video ve 8 paralel görsel; tüm Seedance modelleri; tüm modeller ve özellikler; ek kredi alımında indirim yok.

Ne kazanılır:

- Ücretli hesapta görünebilir filigran yok (yardım merkezinin kuralı; Lite kartında ayrıca yazmaz, satın alma sonrası tek görselle doğrulanır).
- Kling 3.0 (3–15 sn, ilk ve son kare, 1080p), Seedance 2.5 (4–30 sn, 1080p'ye kadar) ve GPT Image 2.6 açılır.
- CLI ile ajan tüm üretimi kendisi çalıştırabilir.
- Video doğal 1080p üretilir.

**100 kredi ne alır.** Kredi maliyetleri Higgsfield blogu ve üçüncü taraf okumalardan; canlı fiyat her işten önce CLI'da sorulur.

| İş | Kredi | 100 krediyle |
| --- | --- | --- |
| GPT Image 2.6 görsel | 0,25 | 400 görsel |
| Nano Banana Pro görsel | 2 | 50 görsel |
| Seedance 2.0 Mini, 5 sn, 720p | 5 | 20 klip |
| Seedance 2.5, 5 sn, 480p / 720p / 1080p | 15 / 35 / 80 | 6 / 2 / 1 klip |
| Kling 3.0, 5 sn, 1080p | yaklaşık 8 | yaklaşık 12 klip |
| Veo 3.1 Fast, 4 sn | yaklaşık 16 | yaklaşık 6 klip |

Karttaki "~7 videos Seedance 2.5" 480p ve 5 saniye üzerindendir. Seedance 2.5, Kling 3.0'dan klip başına yaklaşık dört kat pahalıdır.

**Kredi planı:**

- Anahtar kareler Nano Banana Pro ile üretilir (6–10 deneme = 12–20 kredi) ya da Google Flow'da ücretsiz.
- Taslak klipler Seedance 2.0 Mini (5 kredi).
- Final klipler Kling 3.0, 1080p, ilk kare (gerekirse son kare): 2 klip × 3 deneme × yaklaşık 8 kredi = yaklaşık 50 kredi.
- Her işten önce `higgsfield generate cost` ile fiyat sorulur; toplam 90 krediye ulaşınca durulur.
- Ek kredi alınmaz.

**Dikkat:**

- Ödeme ekranında toplam tutar ve yenileme fiyatı kontrol edilir. Kampanya yalnız ilk yılsa ikinci yıl liste fiyatından yenilenir.
- Hesap ayarlarından hemen iptal edilir. İptal, dönemin sonuna kadar planı aktif tutar.
- CLI oturumu kısa ömürlüdür; `higgsfield auth login` gerektiğinde tekrarlanır.

### 3.5 Google Flow ücretsiz kotası (yedek)

| Kaynak | Ücretsiz kota | Not |
| --- | --- | --- |
| Video kredisi | Günde 50 | Kullanılmayan kredi devretmez |
| Veo 3.1 Lite | 4, 6 veya 8 sn, 720p, 10 kredi | İlk kare ve ilk + son kare destekler |
| Omni Flash 1.2 | 3–10 sn; 360p 1 kredi/sn, 720p 3 kredi/sn | 15 sn ve 1080p ölçekleme ücretli plan ister |
| Nano Banana Pro görsel | Günde 20 | Kredi harcamaz |
| Nano Banana 2.1 + 2 Lite görsel | Günde 400 (ortak) | Kredi harcamaz |

- Aboneliksiz hesaplar 14:00–17:00 UTC (Türkiye'de 15:00–18:00) arasında video üretemeyebilir. Görsel üretimi çalışır.
- Görünebilir filigran, profil menüsündeki "Visible watermarking" anahtarıyla kapatılır; Türkiye zorunlu listede değil (üçüncü taraf kaynaklar). Üretmeden önce kontrol edilir.
- Flow web arayüzüdür; ajan tıklayamaz. Operatör üretir, ajan prompt'u yazar.

### 3.6 Slaytta metin neden görüntüye gömülmez

- Hibrit yöntem (gerçek metin + üretilmiş görsel) 1.728 üretimlik karşılaştırmada her boyutta en iyi sonucu vermiş ([arXiv 2611.28010](https://arxiv.org/abs/2611.28010)).
- OpenAI'ın görüntü rehberi yoğun metni "tasarım aracında bitir" der.
- Küçük puntoda Türkçe diakritikler düşebiliyor (üçüncü taraf kaynak).
- Tek harflik düzeltme tüm slaytı yeniden üretir.

### 3.7 Diğer

- **Sora yok.** OpenAI: "As of April 26, 2026, the Sora product is no longer available."
- **Bu ortamda sıfır maliyetli modeller var:** `opencode/grok-imagine-image-2.0` ve `opencode/grok-imagine-video-1.5`. Tüketici sürümünde kaldırılamayan Grok filigranı vardır (üçüncü taraf). Bu ortamdan gelen çıktıda filigran bilinmiyor; eldeki ilk karede kontrol edilir.
- **Video modelleri küçük metinleri yanlış yazabiliyor.** Videoda model üretimi metin ya da logo olmaz; başlık ve logo ffmpeg ile bindirilir.
- **Kurgu:** ffmpeg kurulu. CapCut ücretsiz planı yalnız ücretsiz varlıkla 1080p filigransız dışa aktarır (üçüncü taraf).

## 4. Tasarım

### 4.1 İlkeler

1. **Metin önce.** Senaryo, slayt metinleri ve demo senaryosu yazılır; ekip hızlı onaylar.
2. **Görsel üret, slayt değil.** Görüntü modeli arka plan ve illüstrasyon üretir; metin, formül, diyagram ve ekran görüntüsü gerçek slayt aracında kalır.
3. **Önce still, sonra hareket.** Anahtar kareler onaylanır. Klipler onaylı karelerin ilk karesinden üretilir. Aynı kareler slayta girer.
4. **Model metin ve logo üretmez.** Slogan, başlık ve logo ffmpeg ile bindirilir.
5. **Ücretsizde taslak, kredide final.** Kredi yalnız onaylı kurgunun 1080p finaline harcanır.
6. **Her adımın düşük maliyetli yedeği var.** Kredi, saat ya da araç yetmezse bir alt yedek devreye girer; omurga kaybolmaz.

### 4.2 Roller

| Rol | Kim | İş |
| --- | --- | --- |
| Üretim ajanı | Bu oturum (OpenCode) | Senaryo, prompt, anahtar kareler, klipler, ffmpeg, HTML/CSS deck, dışa aktarım, doğrulama |
| İnceleme ajanı | Codex `gpt-6-luna` (`high`) | 10 soru ve 20 saniyelik cevaplar; teslim kalemlerinin denetimi; slayt metninin Türkçe denetimi |
| Operatör | Taylan | Satın alma, `higgsfield auth login`, onaylar (stil, kurgu) |
| Konuşan | Ekip | Sunum ve demo |

### 4.3 Araç seçimi

| İş | Seçim | Yedek |
| --- | --- | --- |
| Anahtar kare ve slayt görseli | Higgsfield Nano Banana Pro (CLI, 2 kredi) | Google Flow Nano Banana Pro (ücretsiz, elle); Higgsfield GPT Image 2.6 (0,25 kredi) |
| Taslak klip | Higgsfield Seedance 2.0 Mini (5 kredi) | Flow Veo 3.1 Lite (ücretsiz) |
| Final klip | Higgsfield Kling 3.0, 1080p, ilk kare | Seedance 2.5 720p (35 kredi); Flow 720p; tamamen tasarlanmış hareketli grafik intro |
| Harita animasyonu ve logo kartı | HTML/SVG, ffmpeg | — |
| Kurgu | ffmpeg | Keynote |
| Müzik ve efekt | Pixabay | Kling'nin ürettiği ortam sesi |
| Deck | HTML/CSS, 16:9 → Chrome ile PDF ve PNG → PptxGenJS ile PPTX | Keynote |

### 4.4 Takvim

Kitin takvimine göre kod dondurma 12:00, hedef teslim 15:30. Saatler buna göre; sunum saati teyit edilince kaydırılır.

| Saat | İş | Kim | Kapı |
| --- | --- | --- | --- |
| 11:20–11:40 | Lite Annual satın al ve iptali hallet; `brew install higgsfield-ai/tap/higgsfield`; `higgsfield auth login`; filigran testi (1 görsel, 0,25 kredi) | Operatör + ajan | Go/no-go |
| 11:20–11:50 | `senaryo.md`: video kurgusu, slayt metinleri, demo senaryosu, 10 soru | Ajan | Ekip hızlı onayı |
| 11:50–12:20 | Anahtar kareler (6 kare, Nano Banana Pro) | Ajan | Stil onayı |
| 12:20–13:10 | Animatik (5 dk), taslak klipler, final klipler (Kling 3.0 1080p) | Ajan | Kurgu onayı |
| 12:20–13:30 | Deck: HTML/CSS, ekran görüntüleri, harita animasyonu, logo kartı | Ajan | — |
| 13:30–14:10 | Final video ve sessiz sürüm; dışa aktarım PDF, PNG, PPTX | Ajan | Kabul kriterleri |
| 14:10–14:40 | Teslim kalemleri: README, AI kullanım özeti, bileşenler ve sınırlamalar | Ajan + inceleme ajanı | — |
| 14:40–15:20 | İki prova; salondaki bilgisayarda video ve demo testi; demo kaydı | Ekip | 2 prova, her biri 5:00 içinde |
| 15:20–15:30 | Dondur | — | — |

Sunum saati 16:00'dan sonraysa aynı sıra daha geniş aralıklarla izlenir.

### 4.5 Dosya yapısı

Depoda, `docs/sunum/` altında:

```
docs/sunum/
  plan.md          bu belge
  senaryo.md       video kurgusu, slayt metinleri, demo senaryosu, 10 soru
  promptlar.md     her kare ve klip için prompt ve ayarlar
  deck/            slaytların HTML/CSS kaynağı, betikler, kartlar
  dist/            üretim çıktıları (git dışı: .gitignore'daki dist/ kuralı)
docs/ai-kullanimi.md  AI kullanım özeti (teslim kalemi)
```

- `docs/**` CI'ı ve dağıtımı tetiklemez (`ci.yml` içindeki `paths-ignore`). Kod dondurmasından sonra yalnız bu klasörlere yazılır.
- MP4, PNG ve PDF git'e girmez. `.gitignore` değiştirilmez.

### 4.6 Görsel kimlik

| Öge | Değer | Kaynak |
| --- | --- | --- |
| Lacivert (gece, zemin) | `#121d4a` | `web/src/index.css`, `brand-950` |
| Marka mavisi | `#2554eb` | `brand-600` |
| Turuncu (tek vurgu) | `#f26a14` | `accent-500` |
| Font | Plus Jakarta Sans | `web/src/index.css` |
| Logo | `web/src/components/Logo.tsx` içindeki SVG | Turuncu bantlı beyaz paket, iki renkli yazı |

Favicon (`web/public/favicon.svg`) teal (`#0f766e`) ve markayla çelişiyor. Sunumda kullanılmaz.

Stil sayfası, her prompt'un başına aynen yazılır (İngilizce): gece laciverti, tek sıcak vurgu, yumuşak gradyan, 16:9, metin için sol üçte bir boş, metin yok, logo yok, gerçek marka yok. İlk onaylanan kare, sonraki üretimlerde referans görsel olarak eklenir.

### 4.7 Açılış videosu

**Teknik hedef:** 10,0 saniye, 1920×1080, 30 fps, H.264 High Profile yaklaşık 8 Mbps, AAC-LC 48 kHz stereo. Ses: −16 ile −14 LUFS arası, gerçek tepe en çok −1 dBTP. Ayrıca sessiz sürüm ve 720p GIF.

**Anahtar kareler:**

| Kod | Kare | Kullanım |
| --- | --- | --- |
| K1 | Gece otoyolda otobüs, farlar, ıslak asfalt | Klip A'nın ilk karesi |
| K2 | Açık bagaj kapağı, yerleşen paketler, sıcak ışık | Klip B'nin ilk karesi |
| K3 | Boş bagaj ile dolu güzergâhın karşıtlığı | Problem slaytı |
| K4 | Türkiye haritası, etiketsiz, koyu zemin | Etki slaytı ve harita animasyonu |
| K5 | İstasyonda görevlinin paketi teslim alması | Demo sonrası slayt arka planı |
| K6 | Koyu, sade kapanış zemini | Kapanış slaytı |

**Kurgu:**

| SN | Görüntü | Kaynak | Ses |
| --- | --- | --- | --- |
| 0,0–3,5 | Otobüs yaklaşır, farlar büyür | Klip A (K1'den) | Alçak motor uğultusu |
| 3,5–6,5 | Bagaj kapağı açılır, paketler yerleşir | Klip B (K2'den) | Kapak sesi, hafif vuruş |
| 6,5–8,3 | Türkiye haritasında güzergâh çizgileri sırayla yanar | SVG animasyon | Yükselen ton |
| 8,3–10,0 | Logo ve "Kargonuz otobüsle yola çıksın." | HTML'den PNG, ffmpeg | Soft vuruş, müzik bitişi |

**Kullanım:** Video destenin ilk slaydına gömülüdür ve otomatik başlar. Konuşan 0:02'de kullanıcı hikâyesine başlar; video sessiz izlenmez.

**Reçete (ajan, Higgsfield CLI):**

1. `higgsfield account` ile plan ve kredi. Tek görsel üretilir, karede filigran ara.
2. Her işten önce fiyat: `higgsfield generate cost <model> ...` (sözdizimi `--help` ile doğrulanır).
3. Kare: `higgsfield generate create nano_banana_2 --prompt "..." --aspect_ratio 16:9 --resolution 2k --image dist/stills/ref.png --wait`
4. Taslak: `higgsfield generate create seedance_2_0_mini --prompt "..." --start-image dist/stills/K1.png --duration 5 --resolution 720p --wait`
5. Final: `higgsfield generate create kling3_0 --prompt "..." --start-image dist/stills/K1.png --duration 5 --aspect_ratio 16:9 --mode std --sound off --wait`
6. Toplam 90 krediye ulaşınca dur; kalan klipler yedeğe geçer.

**Flow reçetesi (Lite alınmazsa):** profil menüsünde "Visible watermarking" kapalı; görsel Nano Banana Pro, 16:9; video Veo 3.1 Lite, 16:9, 8 sn, "Frames to Video: First"; 15:00–18:00 dışında üret; "720p original" indir; ffmpeg ile 1080p'ye ölçekle.

### 4.8 Slaytlar

Kitin kuralı: en çok 6 ana slayt, her slayt tek mesaj. Soru-cevap için ek slaytlar sunulmaz, hazır bekletilir.

**Ana slaytlar:**

| # | Slayt | Tek mesaj | Görüntü modeli üretir | Görüntü modeli üretmez |
| --- | --- | --- | --- | --- |
| 1 | Kapak | "Kargonuz otobüsle yola çıksın." | K6 arka planı | Logo, metin; video gömülü |
| 2 | Problem | Tek kullanıcı hikâyesi + tek rakam | K3 | Metin, rakam |
| 3 | Çözüm | Tek cümle + üç adım | — | HTML diyagramı |
| 4 | AI ile nasıl yaptık | 2–3 somut örnek + doğrulama | — | Metin, kanıt (test sayısı, CI) |
| 5 | Etki ve sonraki adım | oBilet için ölçülebilir fayda + üretime geçiş | K4 | HTML rota çizgileri, metin |
| 6 | Kapanış | Ekip ve obikargo.co | K6 | Logo, metin |

Demo slaytı yok: 1:00–3:30 arasında ekranda ürün vardır.

**Ek slaytlar (soru-cevap yedeği):**

| Kod | Slayt |
| --- | --- |
| A1 | Teknoloji ve mimari |
| A2 | Segment kapasitesi ve fiyat formülü |
| A3 | Firma tarafı: ölçüm → fark → ek ücret ya da iade (K5 arka planı) |
| A4 | Rakamlarla (sözleşme, test, coğrafya, filo) |
| A5 | MCP ucu ve canlı destek |

**Kurallar:**

- Slayt başına tek mesaj; gövde metni en az 24 punto (1920×1080 ölçeğinde).
- Ekran görüntüleri canlı siteden 2 ölçekli alınır.
- Rakamlar üretim anında yeniden sayılır:
  - Sözleşme: `git show origin/main:docs/api/openapi.json` içindeki yol ve işlem sayısı (29 Kasım 2026, `d722a13`: 36 yol, 42 işlem).
  - Testler: `git grep -c -E "\[(Fact|Theory)" origin/main -- api/tests` (aynı commit: 245).
  - Coğrafya ve filo (`00-ortak.md`: 81 il, 973 ilçe, 10 firma, günde 240 sefer) `Data/Seed` üzerinden doğrulanır.
- Konuşmacı notları zaman payını ve söylenecek tek cümleyi taşır.
- Dışa aktarım: PDF (birincil), PPTX (video gömülü), PNG (slayt başına).

### 4.9 Sunum akışı

| Zaman | Bölüm | Ekranda |
| --- | --- | --- |
| 0:00–0:10 | Açılış videosu çalar; konuşan 0:02'de başlar | Slayt 1 (video) |
| 0:00–0:40 | Problem: kullanıcı hikâyesi + tek rakam | Slayt 2 (0:10'dan itibaren) |
| 0:40–1:00 | Çözüm: tek cümle, üç adım | Slayt 3 |
| 1:00–3:30 | Canlı demo: tek akış, hazır veri | Ürün |
| 3:30–4:20 | AI ile nasıl yaptık: 2–3 örnek + doğrulama | Slayt 4 |
| 4:20–5:00 | Etki ve sonraki adım | Slayt 5 |
| 5:00 | Kapanış | Slayt 6 |
| +3:00 | Soru-cevap: 10 soru, 20 saniyelik cevaplar | Gerekirse ek slaytlar |

Demo senaryosu `senaryo.md` içinde: arama, seçim, ödeme, takip numarası, takip sayfası; ardından panelde ölçüm ve fiyat farkı. Demo çökerse yereldeki kayıt oynatılır.

### 4.10 Teslim kalemleri

Kitin dört kalesi:

| Kalem | Durum | İş |
| --- | --- | --- |
| Çalışan MVP, link ve sürüm | https://obikargo.co canlıda | Sürüm: `main` commit kısa adı slayt 6'da; ek `v1.0.0` etiketi ekibin kararına bağlı |
| Kaynak kod ve kurulum kılavuzu | README'de `docker compose up -d --build` var | Jüri 5 dakikada çalıştırabilsin diye README'den bir kez elle denenir |
| Bileşenler ve sınırlamalar | README'de kısmen | README'ye "Bileşenler" ve "Sınırlamalar" bölümleri: dummy ödeme, kurgusal veri, e-posta, mobil |
| AI kullanım özeti | Yok | Yeni `docs/ai-kullanimi.md`: 3–5 örnek, doğrulama yöntemi, kanıt (commit, test, CI) |

### 4.11 Kabul kriterleri

**Video:**

- Süre 10,0 ± 0,2 saniye; 1920×1080; 30 fps; H.264 High; AAC 48 kHz stereo (`ffprobe` ile).
- Ses −16 ile −14 LUFS; gerçek tepe en çok −1 dBTP. Sessiz sürüm var.
- Her karede filigran yok, model üretimi harf ya da logo yok.
- Slogan ve logo HTML/SVG'den render; harf harf doğru.
- Desteye gömülü; ayrı MP4 yerelden QuickTime ve Chrome'da oynar.

**Deck:**

- 6 ana slayt + 5 ek slayt; 16:9; PDF, PPTX ve PNG.
- ğ ş ı İ ç ö ü her slaytta gözle kontrol edilir.
- Gövde metni en az 24 punto.
- Sayılar 4.8'deki komutlarla yeniden sayılmış ve eşleşiyor.

**Teslim:**

- Dört kalem tamam; README'den kurulum bir kez elle denenmiş.
- 10 sorunun 20 saniyelik cevapları `senaryo.md`'de.

**Harcama:**

- Higgsfield'den çekilen kredi 100'ü aşmaz (`higgsfield account` ile doğrulanır).

**Prova:**

- İki tam prova, her biri 5:00 içinde; sunum 16:00'dan sonraysa üç.
- Video ve demo salondaki bilgisayarda denenmiş; demo kaydı yerelde.

### 4.12 Riskler ve yedekler

| Risk | Önlem | Yedek |
| --- | --- | --- |
| Zaman yetmez | Öncelik sırası: senaryo → deck → teslim kalemleri → video klipleri. Klipler en son üretilir | Tamamen tasarlanmış intro (K1 ve K2 kareleri + harita + logo, ffmpeg ile kaydırma; 0 kredi, 10 dk) |
| 100 kredi yetmez | Taslak Mini (5 kredi); final Kling 3.0; 90 kredide dur | Kalan klipler Flow (720p) |
| Lite Annual'da da filigran çıkar | İlk görselde kontrol | Flow; tasarlanmış intro |
| Plan istenmeden yenilenir | Satın alır almaz iptal | — |
| CLI oturumu düşer | `higgsfield auth login` tekrarı | Flow; tasarlanmış intro |
| Model üretimi harf veya logo çıkarır | Prompt'ta "no text, no letters, no logos"; otobüs kurgusal firma | Yeniden üret |
| Türkçe diakritik bozulur | Metin görüntü modeline verilmez | — |
| Demo canlıda çöker | Yerel demo kaydı | Kaydı oynat |
| Salonda ses çıkmaz | Sessiz sürüm; konuşan videosuz da açabiliyor | — |
| Video salonda açılmaz | Gömülü + ayrı MP4 + GIF + PDF karesi | PDF; slaytı atla |
| Codex Free kullanım payı biter | Codex'a yalnız inceleme işleri | Ajan aynı işi yapar |

## 5. Açık sorular

1. Sunum tam olarak saat kaçta ve nerede? Kitin takvimine göre bugün 16:00 civarı; teyit gerekli.
2. Kitin teslim kalemleri (AI kullanım özeti dahil) bu ekip için bağlayıcı mı?
3. Lite Annual'ın ödeme ekranındaki toplam tutarı ve yenileme fiyatı nedir?
4. Konuşan ve demoyu kim yapacak?
5. oBilet adı ve logosu slaytlarda kullanılabilir mi?

## 6. Kaynaklar

29 Kasım 2026'da okundu.

- oBilet hackathon katılımcı kiti: <https://github.com/EgKhaN/obilet-hackathon-kit> (AGENTS.md ve pitch-coach)
- OpenAI, GPT-6 Luna: <https://developers.openai.com/api/docs/models/gpt-6-luna>
- OpenAI, Codex fiyatlandırması: <https://developers.openai.com/codex/pricing>
- OpenAI, Codex modelleri: <https://developers.openai.com/codex/models>
- OpenAI, Codex görüntü üretimi: <https://developers.openai.com/codex/image-generation>
- OpenAI, Sora 2 (kapanış notu): <https://openai.com/index/sora-2/>
- Higgsfield, ücretsiz plan: <https://higgsfield.ai/creator-hub/help-center/plans/what-does-the-free-plan-include>
- Higgsfield, fiyatlandırma: <https://higgsfield.ai/pricing.md>
- Higgsfield, fiyatlandırma blogu: <https://higgsfield.ai/blog/higgsfield-pricing-explained>
- Higgsfield, MCP ve kredi: <https://higgsfield.ai/creator-hub/help-center/integrations/what-is-higgsfield-mcp>
- Higgsfield CLI ve model parametreleri: <https://github.com/higgsfield-ai/cli>
- Kling kredi maliyetleri (üçüncü taraf): <https://genativity.com/guides/higgsfield-pricing>, <https://www.ai-media-studio.com/higgsfield-pricing>
- Higgsfield filigran kuralı (üçüncü taraf): <https://novoads.ai/en/blog/is-higgsfield-free>
- Google Flow, krediler: <https://support.google.com/flow/answer/16526234>
- Google Flow, görseller: <https://support.google.com/flow/answer/16729550>
- Google Flow, modeller: <https://support.google.com/flow/answer/16352836>
- SlidesWeaver: <https://arxiv.org/abs/2611.28010>
- Y Combinator, Demo Day sunumları: <https://www.ycombinator.com/blog/guide-to-demo-day-pitches/>
- StartupValley sunum rehberi: <https://startupvalley.club/blog/pitch-guide>
- xAI, Grok video modelleri: <https://docs.x.ai/developers/model-capabilities/video/overview>

## 7. Gerçekleşme notu (29 Kasım 2026, 12:15)

Üretim sırasında planın değişen yerleri. Bu bölüm yukarıdaki tasarımdan yeni.

- **Deneme planı 100 kredi değil 10 kredi verdi** (hesap "ultra" plan, 10 kredi). Kredi planı buna göre sıkıştırıldı.
- **Denemede CLI yolu kapalı.** Sunucu `only_mcp_usage_on_trial_is_available` döndürüyor; CLI'nin kendi belirteci MCP ucuna da kabul edilmiyor. Çözüm: MCP sunucusunun OAuth akışı (dinamik istemci kaydı + PKCE, `docs/sunum/video/hfmcp.py`). Token `docs/sunum/dist/.hf-mcp-token.json` altında, git dışı.
- **Harcanan kredi (10 / 10):** K1 kare 2, K2 kare 2, K3 kare 2, Klip A 4 (Seedance 2.0 Mini, 4 sn, 720p, ilk kare K1). Fiyatlar MCP `estimate_*_cost` ile üretimden önce soruldu.
- **Filigran yok:** üç kare ve klip karelerinde görünebilir filigran çıkmadı.
- **Final kurgu:** 0,0–3,5 Klip A (720p'den 1080p'ye ölçekli) · 3,5–6,5 K2'de yavaş yakınlaşma · 6,5–8,3 harita · 8,3–10,0 logo. İkinci klip (K2'den) kredi olmadığı için kareyle çözüldü.
- **Grok Imagine bu oturumda çalışmıyor:** iki deneme de "Invalid credential" verdi.
- **K4 yapay zekâdan gelmedi:** harita gerçek geometriden vektör olarak çizildi (`docs/sunum/video/build.py`).
- **Slayt 2'deki sayı canlıdan:** `deck/fetch-live.mjs` her renderda arama uçundan bir seferin boş kg değerini alır; slaytta "demo verisi" notuyla.
- **Teslim kalemleri:** ekip kitin dört kaleminin bağlayıcı olmadığını bildirdi; yalnız video ve deste üretildi.
- **Çıktılar:** `docs/sunum/dist/obikargo-intro.mp4` (10,000 sn, 1920×1080, 30 fps, H.264 High + AAC, −14,6 LUFS, tepe −1,6 dBTP), sessiz sürüm, GIF; `docs/sunum/dist/deck/` altında PDF (11 sayfa), PPTX (11 slayt, video 1. slayda gömülü, otomatik başlar) ve slayt başına PNG.
- **Doğrulanmayan:** PPTX'in PowerPoint veya Keynote'da video oynatması; salon bilgisayarında denenecek.
