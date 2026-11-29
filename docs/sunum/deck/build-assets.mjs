// Generates the brand SVGs and the Turkey route map from local sources only (no network, no AI).
//   node build-assets.mjs
// Outputs: logo.svg, logo-wordmark.svg (light), logo-wordmark-dark.svg, assets/turkey-routes.svg
import fs from 'node:fs'
import path from 'node:path'
import { fileURLToPath } from 'node:url'
import * as fontkit from 'fontkit'
import { feature } from 'topojson-client'

const here = path.dirname(fileURLToPath(import.meta.url))
const out = (p) => path.join(here, p)
const round = (n, digits = 2) => Number(n.toFixed(digits)).toString()

// ---------------------------------------------------------------------------
// 1. Logo mark: identical geometry to web/src/components/Logo.tsx (viewBox 0 0 32 32).
// ---------------------------------------------------------------------------
const MARK = {
  tile: { d: 'M0 0h32v32H0z', rx: 9, fill: '#1d42d8' }, // fill-brand-700
  parcel: { d: 'M8 12.5 16 8l8 4.5v7L16 24l-8-4.5v-7Z', fill: '#ffffff' },
  edges: { d: 'm8 12.5 8 4.5 8-4.5M16 17v7', stroke: '#1d42d8', width: 1.6 },
  tape: { d: 'm12 10.25 8 4.5', stroke: '#f26a14', width: 2.2 }, // stroke-accent-500
}

function markMarkup(scale = 1, dx = 0, dy = 0) {
  const t = scale === 1 && dx === 0 && dy === 0 ? '' : ` transform="translate(${dx} ${dy}) scale(${scale})"`
  return [
    `<g${t}>`,
    `  <rect width="32" height="32" rx="${MARK.tile.rx}" fill="${MARK.tile.fill}"/>`,
    `  <path d="${MARK.parcel.d}" fill="${MARK.parcel.fill}"/>`,
    `  <path d="${MARK.edges.d}" stroke="${MARK.edges.stroke}" stroke-width="${MARK.edges.width}"/>`,
    `  <path d="${MARK.tape.d}" stroke="${MARK.tape.stroke}" stroke-width="${MARK.tape.width}"/>`,
    '</g>',
  ].join('\n')
}

fs.writeFileSync(
  out('logo.svg'),
  `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 32 32" width="512" height="512" fill="none" role="img" aria-label="ObiKargo">
${markMarkup()}
</svg>
`,
)

// ---------------------------------------------------------------------------
// 2. Wordmark: the mark plus "Obi" + "Kargo" outlined from the bundled brand font
//    (Plus Jakarta Sans, weight 800, letter-spacing -0.025em like `font-extrabold tracking-tight`).
// ---------------------------------------------------------------------------
const font = fontkit.openSync(out('fonts/plus-jakarta-sans-latin-wght-normal.woff2'))
const extrabold = font.getVariation({ wght: 800 })

/** Outlines `text` at `size` px starting at (x, baseline). Returns path data and the end x. */
function outline(text, size, x, baseline, trackingEm = -0.025) {
  const run = extrabold.layout(text)
  const k = size / font.unitsPerEm
  const tracking = trackingEm * size
  let dx = x
  let d = ''
  run.glyphs.forEach((glyph, i) => {
    const p = glyph.path.transform(k, 0, 0, -k, dx, baseline) // y is up in font units: flip and scale
    d += `${p.toSVG()} `
    dx += run.positions[i].xAdvance * k + tracking
  })
  return { d: d.trim(), end: dx - tracking }
}

function wordmark({ obi, kargo }) {
  const mark = 96 // 3x the 32px component mark, so the text is 60px (3x of text-xl)
  const gap = 24 // 3x gap-2
  const size = 60
  const baseline = 64 // centres the cap/descender band on the mark
  const obiPath = outline('Obi', size, mark + gap, baseline)
  const kargoPath = outline('Kargo', size, obiPath.end, baseline)
  const width = Math.ceil(kargoPath.end)
  return `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 ${width} 96" width="${width * 4}" height="384" fill="none" role="img" aria-label="ObiKargo">
${markMarkup(3)}
<path d="${obiPath.d}" fill="${obi}"/>
<path d="${kargoPath.d}" fill="${kargo}"/>
</svg>
`
}

fs.writeFileSync(out('logo-wordmark.svg'), wordmark({ obi: '#ffffff', kargo: '#fb8a3c' })) // light tone (navy backgrounds)
fs.writeFileSync(
  out('logo-wordmark-dark.svg'),
  wordmark({ obi: '#1b2f7d', kargo: '#cf4a0e' }), // dark tone (white backgrounds)
)

// ---------------------------------------------------------------------------
// 3. Turkey silhouette with route lines (Natural Earth via world-atlas, public domain).
// ---------------------------------------------------------------------------
const topo = JSON.parse(fs.readFileSync(out('node_modules/world-atlas/countries-10m.json'), 'utf8'))
const turkey = feature(topo, topo.objects.countries).features.find((f) => Number(f.id) === 792)
if (!turkey) throw new Error('Turkey (id 792) not found in world-atlas')

// Simple equirectangular projection centred on Turkey; x is compressed by cos(39.2°) so shapes stay true.
const LON0 = 25.9
const LAT_TOP = 42.25
const KX = Math.cos((39.2 * Math.PI) / 180)
const S = 100 // 1 degree of latitude = 100 units
const project = ([lon, lat]) => [(lon - LON0) * KX * S, (LAT_TOP - lat) * S]

function simplify(points, eps) {
  if (points.length < 3) return points
  const keep = new Uint8Array(points.length)
  keep[0] = keep[points.length - 1] = 1
  const stack = [[0, points.length - 1]]
  while (stack.length) {
    const [a, b] = stack.pop()
    let maxD = 0
    let idx = -1
    const [ax, ay] = points[a]
    const [bx, by] = points[b]
    const dx = bx - ax
    const dy = by - ay
    const len = Math.hypot(dx, dy) || 1e-12
    for (let i = a + 1; i < b; i++) {
      const d = Math.abs(dy * points[i][0] - dx * points[i][1] + bx * ay - by * ax) / len
      if (d > maxD) {
        maxD = d
        idx = i
      }
    }
    if (maxD > eps) {
      keep[idx] = 1
      stack.push([a, idx], [idx, b])
    }
  }
  return points.filter((_, i) => keep[i])
}

const polygons = turkey.geometry.type === 'Polygon' ? [turkey.geometry.coordinates] : turkey.geometry.coordinates
let land = ''
for (const poly of polygons) {
  // Rings are closed (first point repeated at the end); the duplicate confuses the simplifier, so drop it.
  const raw = poly[0]
  const closed = raw.length > 1 && raw[0][0] === raw[raw.length - 1][0] && raw[0][1] === raw[raw.length - 1][1]
  const ring = (closed ? raw.slice(0, -1) : raw).map(project)
  // Area in projected units²: keeps the larger islands, drops skerries.
  let area = 0
  for (let i = 0, n = ring.length; i < n; i++) {
    const [x1, y1] = ring[i]
    const [x2, y2] = ring[(i + 1) % n]
    area += x1 * y2 - x2 * y1
  }
  if (Math.abs(area) / 2 < 250) continue
  const pts = simplify(ring, 0.9)
  land += `${pts.map(([x, y], i) => `${i ? 'L' : 'M'}${round(x, 1)} ${round(y, 1)}`).join('')}Z`
}

const cities = {
  İstanbul: [28.97, 41.01],
  Ankara: [32.86, 39.93],
  İzmir: [27.14, 38.42],
  Bursa: [29.06, 40.19],
  Antalya: [30.71, 36.9],
  Konya: [32.48, 37.87],
  Kayseri: [35.48, 38.72],
  Samsun: [36.33, 41.29],
  Trabzon: [39.72, 41.0],
  Erzurum: [41.27, 39.9],
  Kars: [43.1, 40.6],
  Gaziantep: [37.38, 37.07],
  Adana: [35.32, 37.0],
  Diyarbakır: [40.24, 37.91],
  Eskişehir: [30.52, 39.78],
  Edirne: [26.56, 41.67],
  Mersin: [34.64, 36.81],
  Denizli: [29.09, 37.78],
}
const pt = (name) => project(cities[name])

/** Slightly bowed line between two cities so overlapping routes stay readable. */
function arc(a, b, bow = 0.08) {
  const [x1, y1] = pt(a)
  const [x2, y2] = pt(b)
  const mx = (x1 + x2) / 2 - (y2 - y1) * bow
  const my = (y1 + y2) / 2 + (x2 - x1) * bow
  return `M${round(x1, 1)} ${round(y1, 1)}Q${round(mx, 1)} ${round(my, 1)} ${round(x2, 1)} ${round(y2, 1)}`
}

const routes = [
  ['İstanbul', 'İzmir', 0.05],
  ['İstanbul', 'Bursa', 0.1],
  ['İstanbul', 'Edirne', 0.08],
  ['İstanbul', 'Eskişehir', 0.1],
  ['İstanbul', 'Konya', 0.05],
  ['İstanbul', 'Kayseri', 0.1],
  ['İstanbul', 'Samsun', 0.08],
  ['İstanbul', 'Trabzon', 0.12],
  ['Ankara', 'Antalya', 0.06],
  ['Ankara', 'Adana', 0.1],
  ['Ankara', 'Trabzon', 0.05],
  ['Ankara', 'Erzurum', 0.06],
  ['Erzurum', 'Kars', 0.08],
  ['Ankara', 'Samsun', 0.08],
  ['Ankara', 'Konya', 0.1],
  ['Ankara', 'Kayseri', 0.04],
  ['İzmir', 'Antalya', 0.1],
  ['İzmir', 'Denizli', 0.05],
  ['Antalya', 'Konya', 0.06],
  ['Adana', 'Gaziantep', 0.08],
  ['Gaziantep', 'Diyarbakır', 0.1],
  ['Adana', 'Mersin', 0.12],
  ['Konya', 'Gaziantep', 0.1],
]

const dots = Object.keys(cities)
  .map((name) => {
    const [x, y] = pt(name)
    return `<circle cx="${round(x, 1)}" cy="${round(y, 1)}" r="7" fill="#ffffff"/>`
  })
  .join('\n')

const viewW = Math.ceil((44.9 - LON0) * KX * S)
const viewH = Math.ceil((LAT_TOP - 35.7) * S)
const map = `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 ${viewW} ${viewH}" fill="none">
<path d="${land}" fill="#ffffff" fill-opacity="0.07" stroke="#ffffff" stroke-opacity="0.5" stroke-width="3" stroke-linejoin="round"/>
<g stroke="#ffffff" stroke-opacity="0.55" stroke-width="3" stroke-linecap="round" stroke-dasharray="2 16">
${routes.map(([a, b, bow]) => `  <path d="${arc(a, b, bow)}"/>`).join('\n')}
</g>
<path d="${arc('İstanbul', 'Ankara', 0.07)}" stroke="#f26a14" stroke-width="7" stroke-linecap="round"/>
<g fill="#ffffff">
${dots}
</g>
<g>
  <circle cx="${round(pt('İstanbul')[0], 1)}" cy="${round(pt('İstanbul')[1], 1)}" r="15" fill="#f26a14"/>
  <circle cx="${round(pt('Ankara')[0], 1)}" cy="${round(pt('Ankara')[1], 1)}" r="15" fill="#f26a14"/>
</g>
</svg>
`
fs.mkdirSync(out('assets'), { recursive: true })
fs.writeFileSync(out('assets/turkey-routes.svg'), map)

console.log(
  `logo.svg, logo-wordmark.svg, logo-wordmark-dark.svg, assets/turkey-routes.svg (${viewW}x${viewH}, ${polygons.length} polygons) written`,
)
