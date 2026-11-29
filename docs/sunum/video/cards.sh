#!/usr/bin/env bash
# Renders the two typographic fallback cards of the intro (no AI, no credits):
#   dist/cards/card-title.png   shot A (0.0-3.5 s) when no clip exists
#   dist/cards/card-steps.png   shot B (3.5-6.5 s) when no clip exists
# Fonts are embedded as base64 so the pages render offline. Turkish UI, English code.
set -euo pipefail

HERE="$(cd "$(dirname "$0")" && pwd)"
OUT="$HERE/../dist/cards"
TMP="${TMPDIR:-/tmp}/obikargo-intro"
CHROME="/Applications/Google Chrome.app/Contents/MacOS/Google Chrome"
mkdir -p "$OUT" "$TMP"

python3 - "$HERE" <<'PY'
import base64, pathlib, sys
here = pathlib.Path(sys.argv[1])
faces = []
for name, rng in (("latin-ext", "U+0100-02BA,U+02BD-02C5,U+02C7-02CC,U+02CE-02D7,U+02DD-02FF,U+0304,U+0308,U+0329,U+1D00-1DBF,U+1E00-1E9F,U+1EF2-1EFF,U+2020,U+20A0-20AB,U+20AD-20C0,U+2113,U+2C60-2C7F,U+A720-A7FF"),
                  ("latin", "U+0000-00FF,U+0131,U+0152-0153,U+02BB-02BC,U+02C6,U+02DA,U+02DC,U+0304,U+0308,U+0329,U+2000-206F,U+20AC,U+2122,U+2191,U+2193,U+2212,U+2215,U+FEFF,U+FFFD")):
    data = base64.b64encode((here / "fonts" / f"plus-jakarta-sans-{name}-wght-normal.woff2").read_bytes()).decode()
    faces.append(f"@font-face{{font-family:'Plus Jakarta Sans Variable';font-style:normal;font-weight:200 800;font-display:block;src:url(data:font/woff2;base64,{data}) format('woff2');unicode-range:{rng};}}")
font_css = "\n".join(faces)

base = """
html, body { margin: 0; width: 1920px; height: 1080px; overflow: hidden; }
body {
  font-family: 'Plus Jakarta Sans Variable', system-ui, sans-serif;
  color: #fff;
  background:
    radial-gradient(ellipse 1500px 900px at 50% 46%, rgba(37, 84, 235, 0.20), rgba(37, 84, 235, 0) 70%),
    linear-gradient(135deg, #121d4a 0%, #17265f 40%, #1b2f7d 78%, #2554eb 135%);
}
.center { width: 100%; height: 100%; display: flex; flex-direction: column; align-items: center; justify-content: center; }
"""

head = '<!doctype html><html><head><meta charset="utf-8"><style>' + base + font_css + '</style>'

title = head + """
<style>
.eyebrow { display: inline-block; padding: 16px 40px; border-radius: 999px; background: rgba(255,255,255,0.10);
  border: 1px solid rgba(255,255,255,0.16); color: #dbe8fe; font-size: 34px; font-weight: 600; }
h1 { margin: 44px 0 0; font-size: 168px; font-weight: 800; line-height: 1.04; letter-spacing: -0.02em; text-align: center; }
h1 span { color: #fb8a3c; }
.sub { margin: 44px 0 0; font-size: 50px; font-weight: 500; color: #bfd5fe; }
</style></head><body>
<div class="center">
  <div class="eyebrow">Şehirler arası otobüs kargosu</div>
  <h1>Boş bagaj,<br><span>dolu güzergâhlar</span></h1>
  <p class="sub">Otobüs seferlerinin boş bagajı, gönderici için kargo ağı.</p>
</div>
</body></html>
"""

steps = head + """
<style>
.steps { width: 100%; height: 100%; display: flex; align-items: center; justify-content: center; gap: 56px; }
.step { width: 500px; height: 560px; box-sizing: border-box; display: flex; flex-direction: column; justify-content: center;
  padding: 60px 52px; border-radius: 36px; background: rgba(255,255,255,0.06); border: 1px solid rgba(255,255,255,0.13); }
.num { font-size: 132px; font-weight: 800; line-height: 1; color: #fb8a3c; }
h2 { margin: 26px 0 18px; font-size: 62px; font-weight: 800; line-height: 1.12; letter-spacing: -0.01em; }
p { margin: 0; font-size: 42px; line-height: 1.38; font-weight: 500; color: #bfd5fe; }
</style></head><body>
<div class="steps">
  <div class="step"><div class="num">1</div><h2>Sefer bul</h2><p>Bagajında yer olan otobüs seferlerini gör.</p></div>
  <div class="step"><div class="num">2</div><h2>Öde, istasyona bırak</h2><p>Kargonu kalkış istasyonuna bırakın.</p></div>
  <div class="step"><div class="num">3</div><h2>Takip et</h2><p>Takip numaranla adım adım izle.</p></div>
</div>
</body></html>
"""
(here / "card-title.html").write_text(title, encoding="utf-8")
(here / "card-steps.html").write_text(steps, encoding="utf-8")
PY

shoot() {
  "$CHROME" --headless=new --screenshot="$2" --window-size=1920,1080 --hide-scrollbars \
    --force-device-scale-factor=1 --user-data-dir="$TMP/chrome-$3" --virtual-time-budget=2000 \
    "file://$1" >/dev/null 2>&1
}
shoot "$HERE/card-title.html" "$OUT/card-title.png" 5 &
shoot "$HERE/card-steps.html" "$OUT/card-steps.png" 6 &
wait
ls -la "$OUT"
