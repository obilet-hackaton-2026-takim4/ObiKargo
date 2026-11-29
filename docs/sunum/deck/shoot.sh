#!/usr/bin/env bash
# Captures public pages of the live site with headless Chrome at device scale factor 2 (2880x1800 for a
# 1440x900 viewport). Output: docs/sunum/dist/shots/*.png
#
#   ./shoot.sh                 # captures every page listed below
#   ./shoot.sh search tracking # captures only the named ones
set -eu

CHROME="${CHROME:-/Applications/Google Chrome.app/Contents/MacOS/Google Chrome}"
DECK_DIR="$(cd "$(dirname "$0")" && pwd)"
OUT="$DECK_DIR/../dist/shots"
SITE="${SITE:-https://obikargo.co}"
mkdir -p "$OUT"

# Europe/Istanbul day for the screenshot; the results page needs a future day.
TODAY="$(TZ=Europe/Istanbul date +%Y-%m-%d)"
TOMORROW="$(TZ=Europe/Istanbul date -v+1d +%Y-%m-%d)"

# İstanbul (40) → Ankara (7); same query format as web/src/lib/tripSearch.ts builds it.
SEARCH_QUERY="fromCityId=40&toCityId=7&date=${TOMORROW}&kg=5&desi=12"
# A completed shipment (Teslim edildi, Kayseri → Nevşehir) and one in transit; both public tracking pages.
TRACKING_DONE="OBK2611289000"
TRACKING_TRANSIT="OBK2611290003"

url_for() {
  case "$1" in
    home) echo "${SITE}/" ;;
    search) echo "${SITE}/seferler?${SEARCH_QUERY}" ;;
    search-today) echo "${SITE}/seferler?fromCityId=40&toCityId=7&date=${TODAY}&kg=5&desi=12" ;;
    tracking) echo "${SITE}/gonderi-sorgula/${TRACKING_DONE}" ;;
    tracking-transit) echo "${SITE}/gonderi-sorgula/${TRACKING_TRANSIT}" ;;
    tracking-empty) echo "${SITE}/gonderi-sorgula" ;;
    *) echo "" ;;
  esac
}

ORDER=(home search search-today tracking tracking-transit tracking-empty)
if [ "$#" -gt 0 ]; then ORDER=("$@"); fi

# Narrow viewport for the slide-3 device frame: the result card reads larger at 1024 px.
if [ "$#" -eq 0 ] || [[ " $* " == *" search-today-1024 "* ]]; then
  "$CHROME" --headless=new --screenshot="$OUT/search-today-1024.png" --window-size=1024,760 \
    --force-device-scale-factor=2 --hide-scrollbars --virtual-time-budget=8000 \
    "${SITE}/seferler?fromCityId=40&toCityId=7&date=${TODAY}&kg=5&desi=12" >/dev/null 2>&1 || true
  [ -s "$OUT/search-today-1024.png" ] && echo "shots/search-today-1024.png  2048 1520"
fi

for name in "${ORDER[@]}"; do
  url="$(url_for "$name")"
  if [ -z "$url" ]; then echo "unknown page: $name" >&2; exit 1; fi
  "$CHROME" --headless=new \
    --screenshot="$OUT/$name.png" \
    --window-size=1440,900 \
    --force-device-scale-factor=2 \
    --hide-scrollbars \
    --virtual-time-budget=8000 \
    "$url" >/dev/null 2>&1 || true
  if [ -s "$OUT/$name.png" ]; then
    echo "shots/$name.png  $(sips -g pixelWidth -g pixelHeight "$OUT/$name.png" | awk '/pixel/ {printf "%s ", $2}')"
  else
    echo "shots/$name.png  FAILED ($url)" >&2
  fi
done
