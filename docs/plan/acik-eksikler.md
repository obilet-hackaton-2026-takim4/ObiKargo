# Açık eksikler

Son denetim: 29 Kasım 2026, akşam düzeltme dalgası `main`'e gönderilip canlıda doğrulandı. Kod düzeltmesi veya karar gerektiren açık madde kalmadı. Bu dosya yalnız kalan işletim sınırları ve bilinçli kabul edilen riskleri gösterir. Tarihli tam rapor ve kanıtlar: `eksik-raporu-2026-11-29.md`.

Kapatılan son maddeler: Paid siparişlerin otomatik iptali, alıcı e-postasının siparişte saklanması ve panelde görünmesi, e-posta teslim sonucu izinin tutulması, yedek geri yükleme tatbikatı ve imaj etiketlerinin sabitlenmesi. Runner `sudo`/dal koruması, SQL Edge, localStorage belirteci ve tarayıcı E2E kapsamı için kararlar `kararlar.md`'ye kaydedildi.

## Bilinçli kabul edilen riskler

- Runner parolasız `sudo` kullanıyor ve `main` teknik olarak korunmuyor. Demo öncesi değiştirmeme kararı verildi; demo sonrası ayrı sınırlı kullanıcı ve korumalı PR akışı hedef.
- Admin belirteci `localStorage`'da (`admin/src/auth/session.ts`); CSP/HSTS mevcut. HttpOnly çerez dönüşümü demo sonrası.
- Canlı Azure SQL Edge 1.0.7 EOL; ARM uyumlu desteklenen veritabanına geçiş demo sonrası tasarlanacak.
- CI'da tarayıcı E2E yok; lint/build ve dağıtım duman testi var. E2E demo sonrası.

## Küçük işletim sınırları

- GitHub `schedule` tetikleyicisi düzensiz; sunucu cron'u birincil, GitHub iş akışları yedek yol.
- Çalışma denetimi ve yedek uyarıları tek adrese gider; Cloudflare ücretsiz planında rastgele alıcıya e-posta gönderilemiyor.
- Sunucunun tamamı giderse onun cron'u da uyaramaz; bağımsız dış denetçi yok.
- MCP `McpServer` kategorisi `Critical`: bozuk argüman gürültüsüyle gerçek araç yığın izleri de Sentry'ye gitmez; çağıran yine hata sonucu alır.
- Hata izleme yalnız API'yi kapsar: web/admin'e Sentry tarayıcı SDK'sı bağlı değildir, önyüz hataları yalnız konsolda görünür (önyüz konsolu denetimlerde temiz). Hız sınırı bölümleri bellekte tutulur; yeniden başlatmada sıfırlanır, demo ölçeğinde sorun değil.
