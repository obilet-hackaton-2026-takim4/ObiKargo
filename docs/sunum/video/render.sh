#!/usr/bin/env bash
# Renders the two designed (non-AI) segments of the ObiKargo brand intro:
#   map.mp4        1.8 s, 54 frames at 30 fps, from map.html?t=<seconds>
#   map-last.png   the final map frame
#   logo-card.png  static logo card
#   logo.mp4       1.7 s, the card fading in from the navy background over 0.35 s
# Usage: ./render.sh   (needs Google Chrome, ffmpeg, python3)
set -euo pipefail

HERE="$(cd "$(dirname "$0")" && pwd)"
ROOT="$(cd "$HERE/../../.." && pwd)"   # repo root (docs/sunum/video -> repo)
OUT="$ROOT/docs/sunum/dist/segments"
FRAMES="$OUT/map_frames"
CHROME="/Applications/Google Chrome.app/Contents/MacOS/Google Chrome"
FFMPEG=/opt/homebrew/bin/ffmpeg
TMP="${TMPDIR:-/tmp}/obikargo-intro"
FPS=30
MAP_FRAMES=54            # 1.8 s
LOGO_SECONDS=1.7

mkdir -p "$FRAMES" "$TMP"
python3 "$HERE/build.py" >/dev/null

# $1 = page URL, $2 = PNG path, $3 = profile slot (parallel Chrome instances need their own profile)
shoot() {
  "$CHROME" --headless=new --screenshot="$2" --window-size=1920,1080 --hide-scrollbars \
    --force-device-scale-factor=1 --user-data-dir="$TMP/chrome-$3" --virtual-time-budget=2000 \
    "$1" >/dev/null 2>&1
}

# --- Segment 1: map ---------------------------------------------------------
render_frame() {
  local i=$1 t
  t=$(python3 -c "print(f'{$i / $FPS:.6f}')")
  local png
  png=$(printf '%s/frame_%03d.png' "$FRAMES" "$i")
  shoot "file://$HERE/map.html?t=$t" "$png" $((i % 4))
}
i=0
while ((i < MAP_FRAMES)); do
  for _ in 1 2 3 4; do
    ((i < MAP_FRAMES)) || break
    render_frame "$i" &
    i=$((i + 1))
  done
  wait
done
echo "rendered $MAP_FRAMES map frames"

"$FFMPEG" -y -loglevel error -framerate "$FPS" -i "$FRAMES/frame_%03d.png" \
  -c:v libx264 -pix_fmt yuv420p -crf 16 "$OUT/map.mp4"
cp "$FRAMES/frame_053.png" "$OUT/map-last.png"

# --- Segment 2: logo card ---------------------------------------------------
shoot "file://$HERE/logo-card.html" "$OUT/logo-card.png" 0
shoot "file://$HERE/bg.html" "$TMP/logo-bg.png" 0

# Crossfade from the bare background into the card (0.35 s), then hold the card.
"$FFMPEG" -y -loglevel error \
  -loop 1 -framerate "$FPS" -t "$LOGO_SECONDS" -i "$TMP/logo-bg.png" \
  -loop 1 -framerate "$FPS" -t "$LOGO_SECONDS" -i "$OUT/logo-card.png" \
  -filter_complex \
  "[0:v]format=yuv420p[a];[1:v]format=yuv420p[b];[a][b]xfade=transition=fade:duration=0.35:offset=0,format=yuv420p[v]" \
  -map '[v]' -t "$LOGO_SECONDS" -r "$FPS" -c:v libx264 -crf 16 -movflags +faststart "$OUT/logo.mp4"

echo "done: $OUT/map.mp4, $OUT/map-last.png, $OUT/logo-card.png, $OUT/logo.mp4"
