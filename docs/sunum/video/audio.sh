#!/usr/bin/env bash
# Synthesizes the 10-second sound bed for the intro video with ffmpeg only
# (no licensed music): low rumble, a soft pad, a luggage thump, a riser and a
# logo hit. Timings match the cut in docs/sunum/plan.md (section 4.7).
set -euo pipefail

OUT="$(cd "$(dirname "$0")/.." && pwd)/dist/audio"
mkdir -p "$OUT"
SR=48000
D=10.0

# 0.0-3.9  low rumble under the bus shot
ffmpeg -y -v error -f lavfi -i "anoisesrc=c=brown:r=$SR:a=0.6:d=4.0" \
  -af "lowpass=f=140,volume='if(lt(t,0.4),t/0.4,if(lt(t,3.3),1,max(0,(3.9-t)/0.6)))':eval=frame" \
  -ac 1 "$OUT/rumble.wav"

# 0.0-10.0  soft pad (D minor) under everything
ffmpeg -y -v error \
  -f lavfi -i "sine=frequency=146.83:r=$SR:d=$D" \
  -f lavfi -i "sine=frequency=220.00:r=$SR:d=$D" \
  -f lavfi -i "sine=frequency=293.66:r=$SR:d=$D" \
  -f lavfi -i "sine=frequency=349.23:r=$SR:d=$D" \
  -filter_complex "[0][1][2][3]amix=inputs=4:normalize=0,tremolo=f=0.25:d=0.35,afade=t=in:st=0:d=1.4,afade=t=out:st=9.0:d=1.0,volume=0.12" \
  -ac 1 "$OUT/pad.wav"

# 3.5  luggage bay thump and click
ffmpeg -y -v error -f lavfi -i "sine=frequency=55:r=$SR:d=0.6" \
  -af "afade=t=out:st=0.04:d=0.56,volume=0.6,adelay=3500" -ac 1 "$OUT/thump.wav"
ffmpeg -y -v error -f lavfi -i "anoisesrc=c=white:r=$SR:a=0.8:d=0.08" \
  -af "lowpass=f=900,afade=t=out:st=0.005:d=0.075,volume=0.3,adelay=3500" -ac 1 "$OUT/click.wav"

# 3.5-6.5  faint hold hum
ffmpeg -y -v error -f lavfi -i "sine=frequency=98:r=$SR:d=3.0" \
  -af "afade=t=in:st=0:d=0.3,afade=t=out:st=2.5:d=0.5,volume=0.10,adelay=3500" -ac 1 "$OUT/hum.wav"

# 6.4-8.3  riser under the map
ffmpeg -y -v error -f lavfi -i "aevalsrc=0.22*sin(2*PI*(160*t+0.5*(640/1.9)*t*t)):s=$SR:d=1.9" \
  -af "afade=t=in:st=0:d=0.2,afade=t=out:st=1.85:d=0.05,volume='min(1,t/1.9)':eval=frame,adelay=6400" \
  -ac 1 "$OUT/riser.wav"

# 8.3  logo hit and chime
ffmpeg -y -v error -f lavfi -i "sine=frequency=48:r=$SR:d=1.3" \
  -af "afade=t=out:st=0.03:d=1.27,volume=0.6,adelay=8300" -ac 1 "$OUT/impact.wav"
ffmpeg -y -v error \
  -f lavfi -i "sine=frequency=880.00:r=$SR:d=1.6" \
  -f lavfi -i "sine=frequency=1318.51:r=$SR:d=1.6" \
  -filter_complex "[0][1]amix=inputs=2:normalize=0,afade=t=out:st=0.02:d=1.58,volume=0.10,adelay=8300" \
  -ac 1 "$OUT/chime.wav"

# Mix, upmix to stereo, normalize to -15 LUFS / -1.5 dBTP, trim to 10.0 s
ffmpeg -y -v error \
  -i "$OUT/rumble.wav" -i "$OUT/pad.wav" -i "$OUT/thump.wav" -i "$OUT/click.wav" \
  -i "$OUT/hum.wav" -i "$OUT/riser.wav" -i "$OUT/impact.wav" -i "$OUT/chime.wav" \
  -filter_complex "[0][1][2][3][4][5][6][7]amix=inputs=8:normalize=0,pan=stereo|c0=c0|c1=c0,loudnorm=I=-15:TP=-1.5:LRA=11,atrim=0:10.0" \
  -c:a pcm_s16le "$OUT/bed.wav"

rm -f "$OUT"/rumble.wav "$OUT"/pad.wav "$OUT"/thump.wav "$OUT"/click.wav "$OUT"/hum.wav "$OUT"/riser.wav "$OUT"/impact.wav "$OUT"/chime.wav
ffprobe -v error -show_entries format=duration -of csv=p=0 "$OUT/bed.wav"
