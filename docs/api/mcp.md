# MCP ucu (C14)

ObiKargo, dış AI asistanlarına (Claude, Cursor, Copilot ve benzerleri) iki araç açan bir MCP (Model Context Protocol) sunucusu barındırır. Sunucu API'nin içindedir; ayrı konteyner, anahtar ya da üyelik yok.

- **Adres:** `https://obikargo.co/api/public/mcp`
- **Taşıma:** Streamable HTTP. İstekler `POST` ile JSON-RPC 2.0 olarak gönderilir.
- **Kimlik doğrulama:** yok. İki araç da herkese açık REST uçlarının (`GET /api/public/trips/search`, `GET /api/public/tracking/{trackingNumber}`) zaten herkese döndürdüğü veriyi döndürür.
- **Hız sınırı:** API'nin genel sınırı geçerlidir: istemci başına dakikada 300 istek. Aşınca `429` ve `application/problem+json`.
- **Sipariş verme burada olmaz.** Sunucu salt okunurdur; sipariş ve ödeme `https://obikargo.co` adresinde yapılır ve sunucu bunu modele söyler.

Canlı destek sohbeti bu ucu kullanmaz; aynı servisleri doğrudan çağırır.

## Araçlar

Araç adları ve açıklamaları İngilizcedir (model okur), dönen veri Türkçedir. Saatler Türkiye saatinidir ve sapma metnin içinde taşınır (`2026-11-29T06:30+03:00`).

### `search_trips`

İki il arasında, verilen günkü seferleri ve fiyatı arar. En çok 10 sefer döner.

| Parametre | Zorunlu | Anlamı |
| --- | --- | --- |
| `fromCity` | evet | Kalkış ilinin adı, örneğin `İstanbul`. Büyük-küçük harf ve Türkçe harfler yok sayılır: `istanbul` ve `ISTANBUL` da aynı ili bulur. |
| `toCity` | evet | Varış ilinin adı, örneğin `Ankara`. |
| `date` | evet | Kalkış günü, Türkiye günü olarak `YYYY-MM-DD`. |
| `kg` | hayır | Kilonun ağırlığı (0-1000). |
| `desi` | hayır | Desi (0-1000): en × boy × yükseklik (cm) / 3000. |

Fiyat bir kiloya göre hesaplanır. `kg` de `desi` de verilmezse (ya da ikisi de 0 ise) arama 1 kg ile yapılır ve sonuç bunu `note` alanında söyler; kesin fiyat için gerçek kg ya da desi ile tekrar aranmalıdır. O gün 10 seferden fazlası varsa `moreTrips` `true` olur.

### `track_shipment`

Takip numarasıyla gönderiyi bulur: durum ve Türkçe karşılığı, firma, kalkış ve varış durağı, tahmini varış, yük (beyan edilen ve ölçülen kg/desi, varsa fiyat farkı) ve eskiden yeniye olaylar.

| Parametre | Zorunlu | Anlamı |
| --- | --- | --- |
| `trackingNumber` | evet | Takip numarası, örneğin `OBK2611289001`. Büyük-küçük harf yok sayılır. |

## Hatalar

Bulunamayan il, belirsiz il adı, geçersiz tarih ve bilinmeyen takip numarası HTTP hatası değil, **araç hatasıdır**: yanıt `200` olur, sonuçta `isError: true` ve Türkçe bir açıklama bulunur. Model açıklamayı okuyup isteğini düzeltebilir. Sunucu tarafındaki beklenmeyen bir hata da istemciye araç hatası olarak görünür; ayrıntısı sunucunun günlüğünde kalır.

## İstemciye ekleme

Çoğu istemcide sunucu, kimlik bilgisi istemeden adresiyle eklenir.

Cursor ve Windsurf (`mcp.json`):

```json
{
  "mcpServers": {
    "obikargo": {
      "url": "https://obikargo.co/api/public/mcp"
    }
  }
}
```

VS Code (komut paletinde "MCP: Open User Configuration", `mcp.json`):

```json
{
  "servers": {
    "obikargo": {
      "type": "http",
      "url": "https://obikargo.co/api/public/mcp"
    }
  }
}
```

Claude Code komut satırında:

```bash
claude mcp add --transport http obikargo https://obikargo.co/api/public/mcp
```

Claude Desktop'ta Ayarlar → Bağlayıcılar bölümünden yeni bir özel bağlayıcı olarak aynı adres eklenir.

Resmî denetçi (inspector) ile araçları listelemek ve bir aracı çağırmak:

```bash
npx -y @modelcontextprotocol/inspector --cli https://obikargo.co/api/public/mcp --method tools/list
npx -y @modelcontextprotocol/inspector --cli https://obikargo.co/api/public/mcp --method tools/call --tool-name track_shipment --tool-arg trackingNumber=OBK2611289001
```

## Elle çağırma (curl)

```bash
curl -s https://obikargo.co/api/public/mcp \
  -H 'Content-Type: application/json' \
  -H 'Accept: application/json, text/event-stream' \
  -d '{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{"name":"track_shipment","arguments":{"trackingNumber":"OBK2611289001"}}}'
```

Yanıt tek bir sunucu olayıdır; JSON-RPC iletisi `data:` satırındadır ve aracın ürettiği JSON, ilk metin bloğunun `text` alanındadır:

```text
event: message
data: {"result":{"content":[{"type":"text","text":"{\"trackingNumber\":\"OBK2611289001\", … }"}]},"id":1,"jsonrpc":"2.0"}
```

Sefer aramak için `params` şöyle olur:

```json
{"name":"search_trips","arguments":{"fromCity":"istanbul","toCity":"Ankara","date":"2026-12-01","kg":5}}
```

`text` içindeki sıkıştırılmış JSON, 29 Kasım 2026 için 10 kg / 12 desi ile yapılan gerçek bir aramada şöyleydi:

```json
{"from":{"id":40,"name":"İstanbul"},"to":{"id":7,"name":"Ankara"},"date":"2026-11-29","kg":10,"desi":12,"moreTrips":false,"trips":[{"tripId":41,"company":"Anadolu Yıldızı Turizm","bus":{"brand":"Mercedes-Benz","model":"Travego 16"},"departureAt":"2026-11-29T06:30+03:00","arrivalAt":"2026-11-29T13:25+03:00","durationMinutes":415,"from":{"station":"Esenler Otogarı","district":"Bayrampaşa","city":"İstanbul"},"to":{"station":"AŞTİ","district":"Yenimahalle","city":"Ankara"},"availableKg":1740.0,"price":178.80,"currency":"TRY"}]}
```

## Kablo üstündeki davranış

Sunucu resmî C# SDK'sı (`ModelContextProtocol.AspNetCore` 2.4.0) ile oturumsuz çalışır: her istek kendi başınadır, `Mcp-Session-Id` verilmez, bellekte istemci başına bir şey tutulmaz.

- `Accept` başlığı hem `application/json` hem `text/event-stream` içermeli; yalnızca birini içeren istek `406` alır.
- Başarılı yanıt `200` ve `text/event-stream` olur; gövdede her JSON-RPC iletisi bir `data:` satırındadır.
- `initialize` isteğine protokol sürümü, sunucu bilgisi (`obikargo 1.0.0`) ve kısa bir kullanım notu ile cevap verilir. Oturum açılmadığı için sonraki istekler bu adıma bağlı değildir.
- Yalnızca bildirim içeren istek `202` alır. `GET` ve `DELETE` oturumsuz sunucuda yoktur: `405`.
- Tanınmayan `MCP-Protocol-Version` değeri `400`dür.

Kod: `api/src/ObiKargo.Api/Features/Mcp/`. Testler: `api/tests/ObiKargo.Api.Tests/McpEndpointTests.cs`.
