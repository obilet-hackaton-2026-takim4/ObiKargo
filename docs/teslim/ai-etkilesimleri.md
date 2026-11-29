# ObiKargo: AI ile geliştirme özeti

Teslim kalemi (Hackathon Rehberi, madde 8). Sürüm: `teslim-2026-11-29` etiketi; commit SHA için kök `README.md` içindeki "Teslim sürümü" bölümüne bakın.

## Kullanılan araçlar

| Araç | Ne için |
| --- | --- |
| Claude Code | Planlama, kapsam ve kesme sırası, çekirdek API, panel ve web geliştirme, testler, bug taraması, eksik denetimi |
| Codex | İnceleme ve denetim |
| OpenCode | Sunum planı ve video kurgusu |
| z.ai GLM | Ürünün içindeki canlı destek (takip numarasını araçla sorgular) |
| Gemini 4 Neon | 10 saniyelik tanıtım videosu |

Çalışma biçimi: üç kişi, her biri kendi asistanıyla, paralel çalıştı. Asistanlara bağlam repodaki `CLAUDE.md` ve `docs/plan/` dosyalarıyla verildi (kapsam, alan modeli, dosya sahipliği, değişmez kurallar). API sözleşmesi `docs/api/openapi.json` tek kaynaktır; istemci tipleri betikle üretilir. Doğrulama ekipte kaldı: her push'ta test, lint ve derleme (GitHub Actions), yarış durumları gerçek SQL Server'da, canlıda uçtan uca sipariş. Gece yapılan AI denetimlerinde 41 eksik bulundu ve her biri kanıtıyla kapatıldı (`docs/plan/eksik-raporu-2026-11-29.md`).

## Örnek 1 · Geliştirme: son boş yeri iki sipariş alamasın

1. **AI'a verilen görev:** Kapasite segment bazlı ve tek yerden hesaplansın (`Domain/Capacity/CapacityCalculator`); aynı anda gelen iki sipariş aynı son yeri alamasın. Alan modeli ve kurallar `docs/plan/00-ortak.md` içinde verildi.
2. **AI çıktısı:** Rezervasyon kodu ve bellek içi SQLite testleri. Denetimde iki açık çıktı: yarış yolu gerçek SQL Server'da hiç sınanmamıştı; iki sipariş aynı takip numarasını seçince API 500 dönüyordu.
3. **Ekibin kararı:** SQLite sonucunu yeterli saymadık. Gerçek SQL Server'da yarış testi yazdırıp CI'a ekledik. Takip numarası çakışınca sipariş yeni numarayla yeniden deneniyor.
4. **Doğrulama ve sonuç:** CI'daki `api-sqlserver` işi her push'ta koşuyor ve yeşil. Kanıt: commit `4774808`, `622d208`; eksik raporu A7, A8.

## Örnek 2 · Test: tüm uygulamalarda bug taraması

1. **AI'a verilen görev:** Siteyi, paneli, API'yi ve mobil uygulamayı tara; bulduğun hataları düzelt, tek commit ile gönder.
2. **AI çıktısı:** 10 hata buldu ve düzeltti. Örnekler: ödeme sayfasında API hataları alanların altında görünmüyordu; pasif otobüsün seferi aramada çıkıp ödemede 409 veriyordu; Android geri tuşu uygulamayı kapatıyordu.
3. **Ekibin kararı:** Onunu kabul ettik. İki öneriyi bilerek uygulamadık: aynı otobüse çakışan sefer kontrolü panelden sefer açmayı zorlaştırırdı; yeniden aktif edilen otobüsün 30 saniyelik önbellek gecikmesi kabul edilebilir. "Ödeme sayfası yenilenince sefer kayboluyor" iddiası yenilemede tekrarlanmadı, yalnız adres yeni sekmede açılınca oluyordu; sonradan seçimi adres çubuğuna taşıdık.
4. **Doğrulama ve sonuç:** Her hata tarayıcıda yeniden denendi; lint, derleme ve testler geçti. Kanıt: commit `329a113`; eksik raporu W5.

## Örnek 3 · Geliştirme: yapay zekâlı canlı destek

1. **AI'a verilen görev:** z.ai GLM modeliyle canlı destek penceresi. MCP'yi beklemeden, API içinden araç çağırarak takip numarasını sorgulasın.
2. **AI çıktısı:** Araç çağıran destek sohbeti ve model yanıt vermezse kural tabanlı yedek. Asistanın yanıtındaki markdown işaretleri pencerede ham görünüyordu.
3. **Ekibin kararı:** Bot yalnız okuma araçlarını kullanır; çözemezse destek talebi açar. Destek uçlarına hız sınırı eklendi. Dış asistanlar için MCP ucu sonra ayrı ve salt okunur yapıldı.
4. **Doğrulama ve sonuç:** Canlıda yanıt verdi ve takip aracını çağırdı (28 Kasım denetimi). Markdown sorunu bug taramasında düzeltildi. MCP ucu 10 testle. Kanıt: commit `c5740a6`, `f93eb0f`, `dd9d190`. Jüri bunu sitedeki destek penceresinde "Kargom nerede?" yazarak deneyebilir.

## Örnek 4 · İyileştirme: onay e-postası müşteriye gitmiyordu

1. **AI'a verilen görev:** Sipariş sonrası gönderene ve alıcıya markalı onay e-postası gönderilsin; gönderim hatası siparişi bozmasın.
2. **AI çıktısı:** Cloudflare e-posta işçisiyle gönderim; testler geçti. Canlı denemede e-posta yalnız hesapta doğrulanmış adreslere gitti (alıcı kısıtı).
3. **Ekibin kararı:** Testlerin yeşil olmasını yeterli saymadık. Brevo SMTP'ye geçtik, alan adını kimliklendirdik (üç DNS kaydı). Gönderim sonucu artık siparişe yazılıyor ve panelde görünüyor.
4. **Doğrulama ve sonuç:** Brevo günlüğünde gerçek bir sipariş e-postası "Delivered"; canlı sipariş yanıtında ve panelde e-posta durumu `sent`. Kanıt: commit `30c68fa`, `f490909`; eksik raporu E1, A15.
