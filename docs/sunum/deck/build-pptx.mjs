// Builds docs/sunum/dist/deck/obikargo-sunum.pptx from the rendered slide PNGs: 16:9, one full-bleed image per
// slide, speaker notes for the six main slides taken from docs/sunum/senaryo.md section 1, and the Q&A answers
// from section 4 on the matching appendix slides. When dist/obikargo-intro.mp4 exists it is embedded on slide 1
// (autoplay); otherwise the script prints a notice so it can simply be re-run once the video exists.
//
//   node build-pptx.mjs                       # uses ../dist/deck/png/*.png (run render.sh first)
//   OBIKARGO_VIDEO=/path/intro.mp4 node build-pptx.mjs   # test the video path with another file
import fs from 'node:fs'
import path from 'node:path'
import { fileURLToPath } from 'node:url'
import PptxGenJS from 'pptxgenjs'
import JSZip from 'jszip'

const here = path.dirname(fileURLToPath(import.meta.url))
const DIST = path.join(here, '..', 'dist')
const DECK = path.join(DIST, 'deck')
const PNG = path.join(DECK, 'png')
const VIDEO = process.env.OBIKARGO_VIDEO ?? path.join(DIST, 'obikargo-intro.mp4')
const POSTER = path.join(DECK, 'poster.png')
const SCENARIO = path.join(here, '..', 'senaryo.md')
const OUT = path.join(DECK, 'obikargo-sunum.pptx')

const SLIDES = ['1', '2', '3', '4', '5', '6', 'A1', 'A2', 'A3', 'A4', 'A5']
const W = 13.333
const H = 7.5

// ---------------------------------------------------------------------------
// Speaker notes from senaryo.md
// ---------------------------------------------------------------------------
const md = fs.readFileSync(SCENARIO, 'utf8')
const section = (n) => {
  const start = md.indexOf(`\n## ${n}.`)
  if (start < 0) return ''
  const rest = md.slice(start + 1)
  const end = rest.search(/\n## \d+\./)
  return end < 0 ? rest : rest.slice(0, end)
}

/** Turns the blockquotes, tables and plain paragraphs of a speaker section into plain-text notes. */
function parseSpeakerSection(body) {
  const parts = { heading: '', quote: [], table: [], notes: [] }
  for (const raw of body.split('\n')) {
    const line = raw.trimEnd()
    if (line.startsWith('### ')) parts.heading = line.slice(4).trim()
    else if (/^>/.test(line)) parts.quote.push(line.replace(/^>\s?/, ''))
    else if (/^\|/.test(line)) {
      if (/^\|\s*-+/.test(line)) continue // header separator
      const cells = line.slice(1, -1).split('|').map((c) => c.trim())
      if (cells[0] === 'SN' || cells[0] === '#' || cells[0] === '# | Soru') continue
      parts.table.push(cells)
    } else if (line) parts.notes.push(line)
  }
  return parts
}

const clock = (heading) => {
  const m = heading.match(/^(\d+:\d+(?:–\d+:\d+)?)/)
  return m ? m[1] : ''
}
const title = (heading) => heading.replace(/^\d+:\d+(?:–\d+:\d+)?\s*/, '').replace(/\s*\(slayt \d+\)\s*$/, '')

const speaker = {}
const demo = { heading: '', table: [] }
for (const chunk of section(1).split(/\n(?=### )/)) {
  if (!chunk.startsWith('### ')) continue
  const p = parseSpeakerSection(chunk)
  const slideMatch = p.heading.match(/\(slayt (\d)\)/)
  if (!slideMatch) {
    if (clock(p.heading).startsWith('1:00')) Object.assign(demo, p) // the live demo runs on the product, not on a slide
    continue
  }
  const lines = [`⏱ ${clock(p.heading)} · ${title(p.heading)}`, '']
  if (p.quote.length) lines.push(p.quote.join('\n'), '')
  if (p.notes.length) lines.push(`Not: ${p.notes.join(' ')}`, '')
  speaker[slideMatch[1]] = lines.join('\n').trim()
}
if (demo.table.length) {
  const steps = demo.table.map(([sn, step, dur]) => `${sn} ${step} (${dur})`).join('\n')
  speaker['3'] += `\n\n⏱ ${clock(demo.heading)} · ${title(demo.heading).replace(/\s*\(ekranda ürün\)/, '')} — ekranda ürün, slayt yok:\n${steps}`
}

const qa = parseSpeakerSection(section(4)).table
const answers = (ids) =>
  qa
    .filter(([id]) => ids.includes(id))
    .map(([id, q, a]) => `${id}. ${q}\n→ ${a}`)
    .join('\n\n')
const appendix = {
  A1: answers(['1', '3']), // maliyet, güvenlik
  A2: answers(['2', '5', '10']), // ölçek, rakip, fiyat
  A5: answers(['7']), // AI hatası
}
const notesFor = (id) => {
  if (speaker[id]) return speaker[id]
  const q = appendix[id]
  const head = 'Ek slayt — sunulmaz, soru-cevap yedeği.'
  return q ? `${head}\n\nOlası sorular (senaryo.md bölüm 4):\n\n${q}` : head
}

// ---------------------------------------------------------------------------
// Deck
// ---------------------------------------------------------------------------
const pptx = new PptxGenJS()
pptx.defineLayout({ name: 'OBI_16x9', width: W, height: H })
pptx.layout = 'OBI_16x9'
pptx.author = 'ObiKargo · Takım 4'
pptx.company = 'oBilet Hackathon 2026'
pptx.subject = 'ObiKargo sunum destesi'
pptx.title = 'ObiKargo — Kargonuz otobüsle yola çıksın.'
pptx.lang = 'tr-TR'
pptx.theme = { headFontFace: 'Plus Jakarta Sans', bodyFontFace: 'Plus Jakarta Sans', lang: 'tr-TR' }

const slides = {}
for (const id of SLIDES) {
  const png = path.join(PNG, `slide-${id}.png`)
  if (!fs.existsSync(png)) throw new Error(`missing ${png} — run ./render.sh first`)
  const slide = pptx.addSlide()
  slide.background = { color: '121D4A' }
  slide.addImage({ path: png, x: 0, y: 0, w: W, h: H, altText: `ObiKargo slayt ${id}` })
  slide.addNotes(notesFor(id))
  slides[id] = slide
}

// Slide 1 reserves the right-hand slot of the canvas (x 880–1800 px, y 287–793 px at 1920×1080) for the intro
// video; the logo and slogan stay readable on the left. Slot in inches: 880/144, 287/144, 900/144, 506/144.
const hasVideo = fs.existsSync(VIDEO)
if (hasVideo) {
  const media = { type: 'video', path: VIDEO, x: 6.111, y: 1.993, w: 6.25, h: 3.514 }
  // pptxgenjs wants the cover as a base64 data URI.
  if (fs.existsSync(POSTER)) media.cover = `data:image/png;base64,${fs.readFileSync(POSTER).toString('base64')}`
  slides['1'].addMedia(media)
  console.log(`video embedded on slide 1: ${path.relative(process.cwd(), VIDEO)}`)
} else {
  console.log(
    `NOTICE: ${path.relative(process.cwd(), VIDEO)} not found — slide 1 has no video. ` +
      'Re-run "node build-pptx.mjs" once the intro video exists to embed it (autoplay).',
  )
}

await pptx.writeFile({ fileName: OUT })

// ---------------------------------------------------------------------------
// Autoplay: pptxgenjs embeds the media but writes no timing tree, so add the PowerPoint
// "Start: Automatically" node (a playFrom media call bound to the video shape) to slide 1.
// ---------------------------------------------------------------------------
async function makeAutoplay(file) {
  const zip = await JSZip.loadAsync(fs.readFileSync(file))
  const name = 'ppt/slides/slide1.xml'
  const entry = zip.file(name)
  if (!entry) throw new Error(`${name} missing`)
  let xml = await entry.async('string')
  const pic = xml.match(/<p:pic>(?:(?!<\/p:pic>)[\s\S])*?<p:cNvPr id="(\d+)"(?:(?!<\/p:pic>)[\s\S])*?<a:videoFile/)
  if (!pic) {
    console.log('WARN: no video shape on slide 1; autoplay not set')
    return
  }
  if (xml.includes('<p:timing')) return
  const timing =
    '<p:timing><p:tnLst><p:par><p:cTn id="1" dur="indefinite" restart="never" nodeType="tmRoot"><p:childTnLst>' +
    '<p:seq concurrent="1" nextAc="seek"><p:cTn id="2" dur="indefinite" nodeType="mainSeq"><p:childTnLst>' +
    '<p:par><p:cTn id="3" fill="hold"><p:stCondLst><p:cond delay="indefinite"/>' +
    '<p:cond evt="onBegin" delay="0"><p:tn val="2"/></p:cond></p:stCondLst><p:childTnLst>' +
    '<p:par><p:cTn id="4" fill="hold"><p:stCondLst><p:cond delay="0"/></p:stCondLst><p:childTnLst>' +
    '<p:par><p:cTn id="5" presetID="1" presetClass="mediacall" presetSubtype="0" fill="hold" nodeType="afterEffect">' +
    '<p:stCondLst><p:cond delay="0"/></p:stCondLst><p:childTnLst>' +
    `<p:cmd type="call" cmd="playFrom(0.0)"><p:cBhvr><p:cTn id="6" dur="1" fill="hold"/><p:tgtEl><p:spTgt spid="${pic[1]}"/></p:tgtEl></p:cBhvr></p:cmd>` +
    '</p:childTnLst></p:cTn></p:par></p:childTnLst></p:cTn></p:par></p:childTnLst></p:cTn></p:par></p:childTnLst></p:cTn>' +
    '<p:prevCondLst><p:cond evt="onPrev" delay="0"><p:tgtEl><p:sldTgt/></p:tgtEl></p:cond></p:prevCondLst>' +
    '<p:nextCondLst><p:cond evt="onNext" delay="0"><p:tgtEl><p:sldTgt/></p:tgtEl></p:cond></p:nextCondLst>' +
    '</p:seq></p:childTnLst></p:cTn></p:par></p:tnLst></p:timing>'
  if (!xml.includes('</p:sld>')) throw new Error('unexpected slide XML')
  xml = xml.replace('</p:sld>', `${timing}</p:sld>`)
  zip.file(name, xml)
  fs.writeFileSync(file, await zip.generateAsync({ type: 'nodebuffer', compression: 'DEFLATE' }))
  console.log(`autoplay timing added on slide 1 (video shape id ${pic[1]})`)
}
if (hasVideo) await makeAutoplay(OUT)

const size = fs.statSync(OUT).size
console.log(`wrote ${path.relative(process.cwd(), OUT)} (${(size / 1024 / 1024).toFixed(1)} MB, ${SLIDES.length} slides)`)
