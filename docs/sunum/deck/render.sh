#!/usr/bin/env bash
# Renders the deck: one PNG per slide (1920x1080) into docs/sunum/dist/deck/png/ and one PDF
# (docs/sunum/dist/deck/obikargo-sunum.pdf, landscape 13.333in x 7.5in pages) with headless Chrome.
#
#   ./render.sh            # refresh live data (needs network), then render
#   ./render.sh --offline  # render only
set -eu

CHROME="${CHROME:-/Applications/Google Chrome.app/Contents/MacOS/Google Chrome}"
DECK_DIR="$(cd "$(dirname "$0")" && pwd)"
DIST="$DECK_DIR/../dist/deck"
PNG_DIR="$DIST/png"
PDF="$DIST/obikargo-sunum.pdf"
mkdir -p "$PNG_DIR"

if [ "${1:-}" != "--offline" ]; then
  (cd "$DECK_DIR" && node fetch-live.mjs)
fi

# Slide 1 is the intro video: its poster (the video's first frame) must exist before slide 1 is rendered.
VIDEO="$DECK_DIR/../dist/obikargo-intro.mp4"
if [ -f "$VIDEO" ]; then
  ffmpeg -y -v error -i "$VIDEO" -frames:v 1 "$DIST/poster.png"
elif [ -f "$DECK_DIR/poster.html" ]; then
  "$CHROME" --headless=new --screenshot="$DIST/poster.png" --window-size=1520,855 \
    --hide-scrollbars --virtual-time-budget=3000 "file://$DECK_DIR/poster.html" >/dev/null 2>&1 || true
fi
[ -s "$DIST/poster.png" ] || { echo "poster.png FAILED (no intro video, no poster.html)" >&2; exit 1; }

SLIDES=(1 2 3 4 5 6 A1 A2 A3 A4 A5)
for id in "${SLIDES[@]}"; do
  "$CHROME" --headless=new \
    --screenshot="$PNG_DIR/slide-$id.png" \
    --window-size=1920,1080 \
    --force-device-scale-factor=1 \
    --hide-scrollbars \
    --virtual-time-budget=4000 \
    "file://$DECK_DIR/deck.html#slide-$id" >/dev/null 2>&1 || true
  if [ -s "$PNG_DIR/slide-$id.png" ]; then
    echo "png/slide-$id.png  $(sips -g pixelWidth -g pixelHeight "$PNG_DIR/slide-$id.png" | awk '/pixel/ {printf "%s ", $2}')"
  else
    echo "png/slide-$id.png FAILED" >&2
    exit 1
  fi
done

rm -f "$PDF"
"$CHROME" --headless=new \
  --print-to-pdf="$PDF" \
  --no-pdf-header-footer \
  --virtual-time-budget=4000 \
  "file://$DECK_DIR/deck.html" >/dev/null 2>&1 || true
if [ -s "$PDF" ]; then
  echo "obikargo-sunum.pdf  $(sips -g pixelWidth -g pixelHeight "$PDF" 2>/dev/null | awk '/pixel/ {printf "%s ", $2}')$(du -h "$PDF" | cut -f1)"
else
  echo "PDF FAILED" >&2
  exit 1
fi

# Cue card (timings, lines, demo steps) for the speaker: PNG for a phone, PDF of the same size for printing.
"$CHROME" --headless=new --screenshot="$DIST/kursu-karti.png" --window-size=1200,1800 \
  --force-device-scale-factor=1 --hide-scrollbars --virtual-time-budget=4000 \
  "file://$DECK_DIR/cue-card.html" >/dev/null 2>&1 || true
"$CHROME" --headless=new --print-to-pdf="$DIST/kursu-karti.pdf" --no-pdf-header-footer \
  --virtual-time-budget=4000 "file://$DECK_DIR/cue-card.html" >/dev/null 2>&1 || true
if [ -s "$DIST/kursu-karti.png" ] && [ -s "$DIST/kursu-karti.pdf" ]; then
  echo "kursu-karti.png + .pdf  $(sips -g pixelWidth -g pixelHeight "$DIST/kursu-karti.png" | awk '/pixel/ {printf "%s ", $2}')"
else
  echo "cue card FAILED" >&2
  exit 1
fi
