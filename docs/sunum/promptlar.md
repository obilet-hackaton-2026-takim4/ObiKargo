# Prompt sayfası

Her prompt İngilizce. Görüntü modeline Türkçe metin, logo ya da gerçek marka verilmez. İlk onaylanan kare, sonraki üretimlerde referans görsel olarak eklenir.

## Stil öneki (her kare prompt'unun başına aynen)

```
Cinematic still frame, 16:9. Night scene, deep navy palette (#121d4a shadows, #1b2f7d midtones), one warm orange accent (#f26a14), soft gradients, subtle film grain, photorealistic, shallow depth of field. Keep the left third dark and uncluttered. No text, no letters, no numbers, no logos, no real brands.
```

## Anahtar kareler (Nano Banana Pro, `nano_banana_2`, 16:9, 2K)

| Kod | Konu | Prompt gövdesi | Ek yasak |
| --- | --- | --- | --- |
| K1 | Gece otoyolda otobüs | A modern white intercity coach bus with a plain, unbranded livery driving on a wet highway at night, low front three-quarter angle, headlights glowing through light rain, reflective asphalt, distant city lights as soft bokeh. | no people |
| K2 | Açık bagaj kapağı | Close-up of an open luggage bay door of a parked intercity coach at a bus terminal at night; warm interior light spills out of the hold; plain brown cardboard parcels, each with a single orange tape stripe, resting neatly on the metal luggage rack; fine dust motes in the light beam. | no shipping labels, no barcodes, no people |
| K3 | Boş bagaj, tek paket | Wide shot inside a mostly empty intercity coach luggage compartment at night: a large metal floor with plenty of free space, one small cardboard parcel with an orange tape stripe sitting alone, cool navy light through the open door. | no people |
| K5 | İstasyonda teslim | A gloved terminal worker's hands receiving a cardboard parcel with an orange tape stripe at a bus station counter at night, warm practical light, shallow depth of field. | hands only, no faces, no labels |
| K6 | Kapanış zemini | Abstract minimal background: deep navy gradient with faint, out-of-focus road-light trails, very dark, lots of empty space. | no objects in focus |

K4 (Türkiye haritası) görüntü modelinden gelmez: gerçek geometriden vektör olarak çizilir (`docs/sunum/dist/segments/map-last.png`).

## Klipler (Kling 3.0, `kling3_0`, ilk kare = onaylı K1/K2, 5 sn, 16:9, ses kapalı)

| Klip | İlk kare | Prompt |
| --- | --- | --- |
| A | K1 | The bus drives steadily toward the camera on the wet highway at night, headlights glowing, light rain, subtle slow camera push-in, reflections shimmering on the asphalt. Smooth, cinematic, slow-motion feel. No text, no logos. |
| B | K2 | The luggage bay door is open; two cardboard parcels slide gently into place on the metal rack, dust drifting in the warm light beam, slight handheld camera drift. No people, no text, no logos. |

## Komutlar

Sözdizimi `higgsfield generate cost --help` ve `higgsfield generate create --help` ile doğrulanır. Her işten önce fiyat sorulur.

```bash
# Fiyat sor
higgsfield generate cost nano_banana_2 --aspect_ratio 16:9 --resolution 2k
higgsfield generate cost kling3_0 --duration 5 --aspect_ratio 16:9 --mode std

# Kare (referanslı)
higgsfield generate create nano_banana_2 --prompt "$(cat k1.txt)" --aspect_ratio 16:9 --resolution 2k --image docs/sunum/dist/stills/ref.png --wait

# Taslak klip
higgsfield generate create seedance_2_0_mini --prompt "$(cat clipA.txt)" --start-image docs/sunum/dist/stills/K1.png --duration 5 --resolution 720p --wait

# Final klip
higgsfield generate create kling3_0 --prompt "$(cat clipA.txt)" --start-image docs/sunum/dist/stills/K1.png --duration 5 --aspect_ratio 16:9 --mode std --sound off --wait
```

Toplam 90 krediye ulaşınca durulur.
