// Renders the source images that `npm run assets` (@capacitor/assets) turns into every
// app icon and splash size. Same brand mark as web/src/components/Logo.tsx.
import sharp from 'sharp'
import { mkdirSync } from 'node:fs'

const BRAND_700 = '#1d42d8'
const BRAND_950 = '#121d4a'
const ACCENT_500 = '#f26a14'

/** The parcel mark, drawn in a 32x32 box. */
const mark = `
  <path d="M8 12.5 16 8l8 4.5v7L16 24l-8-4.5v-7Z" fill="#fff"/>
  <path d="m8 12.5 8 4.5 8-4.5M16 17v7" stroke="${BRAND_700}" stroke-width="1.6" fill="none"/>
  <path d="m12 10.25 8 4.5" stroke="${ACCENT_500}" stroke-width="2.2" fill="none"/>`

/** Mark scaled to `scale` of a size x size canvas, centred, on an optional background. */
function svg(size, scale, background) {
  const s = (size * scale) / 32
  const offset = (size - 32 * s) / 2
  const bg = background ? `<rect width="${size}" height="${size}" fill="${background}"/>` : ''
  return Buffer.from(
    `<svg xmlns="http://www.w3.org/2000/svg" width="${size}" height="${size}">${bg}` +
      `<g transform="translate(${offset} ${offset}) scale(${s})">${mark}</g></svg>`,
  )
}

mkdirSync('assets', { recursive: true })
const write = (name, buffer) => sharp(buffer).png().toFile(`assets/${name}`)

await Promise.all([
  write('icon-only.png', svg(1024, 1.15, BRAND_700)),
  // Adaptive icon: Android crops to the centre ~66%, so the mark stays small.
  write('icon-foreground.png', svg(1024, 0.85)),
  write('icon-background.png', svg(1024, 0, BRAND_700)),
  write('splash.png', svg(2732, 0.3, BRAND_950)),
  write('splash-dark.png', svg(2732, 0.3, BRAND_950)),
])
console.log('assets/ written')
