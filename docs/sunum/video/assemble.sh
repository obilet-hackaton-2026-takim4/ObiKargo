#!/usr/bin/env bash
# Assembles docs/sunum/dist/obikargo-intro.mp4: 10.0 s, 1920x1080, 30 fps, H.264 + AAC.
#
# Cut (docs/sunum/plan.md section 4.7):
#   0.0-3.5  shot A   3.5-6.5  shot B   6.5-8.3 map   8.3-10.0 logo
#
# Usage: assemble.sh <shotA> <shotB>
#   A shot is one of:
#     clip:<path>        a rendered clip (mp4); or a bare path
#     still              stills/K1.png (shot A) or stills/K2.png (shot B)
#     still:<path>       any still image; a slow push-in is applied
#   Default when called without arguments: both shots from stills/K1.png and K2.png.
#   Zero-credit fallback: assemble.sh still:dist/cards/card-title.png still:dist/cards/card-steps.png
set -euo pipefail

DIST="$(cd "$(dirname "$0")/.." && pwd)/dist"
A="${1:-still}"
B="${2:-still}"
MAP="$DIST/segments/map.mp4"
LOGO="$DIST/segments/logo.mp4"
BED="$DIST/audio/bed.wav"
[ -f "$MAP" ] || MAP="$DIST/segments/map-last.png"
[ -f "$LOGO" ] || LOGO="$DIST/segments/logo-card.png"
mkdir -p "$DIST"

inputs=()
filters=""

# Shot A: 3.5 s (105 frames)
ROOT="$(cd "$(dirname "$0")/../../.." && pwd)"
A="${A#clip:}"
case "$A" in
still) A_IMG="$DIST/stills/K1.png" ;;
still:*) A_IMG="${A#still:}" ;;
*) A_IMG="" ;;
esac
if [ -n "$A_IMG" ]; then
  [ -f "$A_IMG" ] || A_IMG="$ROOT/$A_IMG"
  inputs+=(-loop 1 -framerate 30 -t 3.5 -i "$A_IMG")
  filters+="[0:v]scale=3840:2160:force_original_aspect_ratio=increase,crop=3840:2160,"
  filters+="zoompan=z='min(1+0.06*on/105,1.06)':d=1:x='1920-1920/zoom':y='1080-1080/zoom':s=1920x1080:fps=30,"
  filters+="trim=0:3.5,setpts=PTS-STARTPTS,fps=30,format=yuv420p,settb=AVTB[a];"
else
  inputs+=(-i "$A")
  filters+="[0:v]trim=0:3.5,setpts=PTS-STARTPTS,fps=30,scale=1920:1080:force_original_aspect_ratio=increase:flags=lanczos,crop=1920:1080,unsharp=5:5:0.35:5:5:0.0,format=yuv420p,settb=AVTB[a];"
fi

# Shot B: 3.0 s (90 frames)
B="${B#clip:}"
case "$B" in
still) B_IMG="$DIST/stills/K2.png" ;;
still:*) B_IMG="${B#still:}" ;;
*) B_IMG="" ;;
esac
if [ -n "$B_IMG" ]; then
  [ -f "$B_IMG" ] || B_IMG="$ROOT/$B_IMG"
  inputs+=(-loop 1 -framerate 30 -t 3.0 -i "$B_IMG")
  filters+="[1:v]scale=3840:2160:force_original_aspect_ratio=increase,crop=3840:2160,"
  filters+="zoompan=z='min(1+0.06*on/90,1.06)':d=1:x='1920-1920/zoom':y='1080-1080/zoom':s=1920x1080:fps=30,"
  filters+="trim=0:3.0,setpts=PTS-STARTPTS,fps=30,format=yuv420p,settb=AVTB[b];"
else
  inputs+=(-i "$B")
  filters+="[1:v]trim=0:3.0,setpts=PTS-STARTPTS,fps=30,scale=1920:1080:force_original_aspect_ratio=increase:flags=lanczos,crop=1920:1080,unsharp=5:5:0.35:5:5:0.0,format=yuv420p,settb=AVTB[b];"
fi

# Map: 1.8 s (54 frames)
if [[ "$MAP" == *.mp4 ]]; then
  inputs+=(-i "$MAP")
else
  inputs+=(-loop 1 -framerate 30 -t 1.8 -i "$MAP")
fi
filters+="[2:v]trim=0:1.8,setpts=PTS-STARTPTS,fps=30,scale=1920:1080,format=yuv420p,settb=AVTB[m];"

# Logo card: 2.1 s, held on the last frame
if [[ "$LOGO" == *.mp4 ]]; then
  inputs+=(-i "$LOGO")
  filters+="[3:v]tpad=stop_mode=clone:stop_duration=2,"
else
  inputs+=(-loop 1 -framerate 30 -t 2.1 -i "$LOGO")
  filters+="[3:v]"
fi
filters+="trim=0:2.1,setpts=PTS-STARTPTS,fps=30,scale=1920:1080,format=yuv420p,settb=AVTB[l];"

inputs+=(-i "$BED")

filters+="[a][b]concat=n=2:v=1:a=0[ab];"
filters+="[ab][m]xfade=transition=fade:duration=0.2:offset=6.3[abm];"
filters+="[abm][l]xfade=transition=fade:duration=0.2:offset=7.9,trim=0:10.0[vout]"

encode=(-c:v libx264 -profile:v high -level 4.1 -pix_fmt yuv420p -crf 17 -preset slow -r 30
        -c:a aac -b:a 192k -ar 48000 -ac 2 -movflags +faststart -shortest)

ffmpeg -y -v error "${inputs[@]}" -filter_complex "$filters" -map "[vout]" -map 4:a "${encode[@]}" "$DIST/obikargo-intro.mp4"
ffmpeg -y -v error -i "$DIST/obikargo-intro.mp4" -c copy -an "$DIST/obikargo-intro-silent.mp4"
ffmpeg -y -v error -i "$DIST/obikargo-intro.mp4" -vf "fps=12,scale=720:-1:flags=lanczos" -loop 0 "$DIST/obikargo-intro.gif"

ffprobe -v error -show_entries format=duration:stream=codec_name,width,height,r_frame_rate -of default=nw=1 "$DIST/obikargo-intro.mp4"
