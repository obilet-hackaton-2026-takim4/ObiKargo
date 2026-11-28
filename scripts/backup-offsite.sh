#!/usr/bin/env bash
# Off-site copy of the newest database backup, into the Workers KV namespace behind the obikargo-email Worker.
# Runs from cron on the server; see docs/deploy/canli-ortam.md ("Yedek").
#
# The "Off-site backup" workflow (a GitHub artifact) is started by GitHub's schedule, which has never fired
# in this repository, and GitHub cannot be started from this server without a token. The Worker can: the
# server already holds its secret for the order e-mails (CF_EMAIL_SECRET in .env). The Worker keeps the
# newest fourteen archives.
#
#   backup-offsite.sh   upload the newest archive, then make sure the store lists it with the same size
set -euo pipefail

app_dir="${APP_DIR:-$HOME/ObiKargo}"
backup_dir="${BACKUP_DIR:-$HOME/obikargo-backups}"
# "Older than this" is the alarm. The archive is written at 01:30 UTC and this runs at 02:41 UTC, so last
# night's archive is about 1 h 10 min old here. 26 hours still accepts it when this runs late or by hand the
# next day, and fails once the nightly backup has produced nothing for two nights.
max_age_hours="${MAX_AGE_HOURS:-26}"

mkdir -p "$backup_dir"
log="$backup_dir/offsite.log"
# The Worker's answers go to the first file; the second holds the header with the key (see below). Both go
# away on exit, after a success as well as a failure.
body="$(mktemp)"
headers="$(mktemp)"
trap 'rm -f "$body" "$headers"' EXIT

fail() { echo "ERROR: $*" >&2; exit 1; }

# The newest archive. No match is "none", not an error.
newest=""
for candidate in "$backup_dir"/obikargo-db-*.tar.gz; do
  [ -f "$candidate" ] || continue
  if [ -z "$newest" ] || [ "$candidate" -nt "$newest" ]; then newest="$candidate"; fi
done
[ -n "$newest" ] || fail "no backup in $backup_dir (obikargo-db-*.tar.gz): the nightly backup (scripts/backup-db.sh, cron 01:30 UTC) has produced nothing. See docs/deploy/canli-ortam.md."

# backup-db.sh writes an archive under its final name, so one this young may still be incomplete.
age=$(( $(date +%s) - $(stat -c %Y "$newest") ))
[ "$age" -ge 180 ] || fail "the newest backup is less than 3 minutes old and may still be written; run again in a few minutes."
[ "$age" -le $(( max_age_hours * 3600 )) ] || fail "the newest backup ($(basename "$newest")) is $(( age / 3600 )) hours old, more than $max_age_hours: the nightly backup (scripts/backup-db.sh, cron 01:30 UTC) did not run. See docs/deploy/canli-ortam.md."

# Two values out of .env, without sourcing it: the file holds every other secret of the stack too. Neither
# value is ever printed.
env_file="$app_dir/.env"
[ -f "$env_file" ] || fail "$env_file is missing."
env_value() {
  local value
  value="$(grep -E "^$1=" "$env_file" | tail -n 1 | cut -d= -f2- | tr -d '\r' || true)"
  # Compose accepts a quoted value in this file; the quotes are not part of it.
  value="${value#\"}"; value="${value%\"}"
  value="${value#\'}"; value="${value%\'}"
  printf '%s' "$value"
}
endpoint="$(env_value CF_EMAIL_ENDPOINT)"
secret="$(env_value CF_EMAIL_SECRET)"
[ -n "$endpoint" ] && [ -n "$secret" ] || fail "CF_EMAIL_ENDPOINT and CF_EMAIL_SECRET must both be set in $env_file. See docs/deploy/canli-ortam.md."
# The e-mail endpoint is {worker}/send; the backups live under the same Worker.
base="${endpoint%/send}"

name="$(basename "$newest")"
size="$(stat -c %s "$newest")"
# The key reaches curl through a file (mode 600 from mktemp), not its command line: every account on this
# server can read the command line of a running process, and the upload runs for a few seconds.
printf 'x-api-key: %s\n' "$secret" > "$headers"

status="$(curl -sS --connect-timeout 15 --max-time 300 --retry 2 -o "$body" -w '%{http_code}' \
  -X PUT --data-binary "@$newest" -H @"$headers" -H 'content-type: application/gzip' "$base/backups/$name")" \
  || fail "could not reach $base/backups/$name."
[ "$status" = 200 ] || fail "the upload of $name answered HTTP $status: $(head -c 200 "$body")"

# Workers KV is eventually consistent, so the listing is asked a few times before the upload is called lost.
# It is one line of JSON: [{"name":"...","size":123,"uploadedAt":"..."},...], newest first.
# The entry of this archive is taken whatever the order of its fields; the size must match as a whole number.
name_pattern="\{[^{}]*\"name\": *\"$name\"[^{}]*\}"
size_pattern="\"size\": *$size([,}])"
listed=""
for attempt in 1 2 3 4 5 6; do
  curl -sS --connect-timeout 15 --max-time 60 -o "$body" "$base/backups" -H @"$headers" \
    || fail "the upload of $name answered 200, but the listing at $base/backups could not be read."
  entry="$(grep -oE "$name_pattern" "$body" | head -n 1 || true)"
  if [[ "$entry" =~ $size_pattern ]]; then listed="$attempt"; break; fi
  if [ "$attempt" -lt 6 ]; then sleep 10; fi
done
[ -n "$listed" ] || fail "the upload of $name answered 200, but the listing at $base/backups does not show it with $size bytes after 6 attempts: $(head -c 300 "$body")"

echo "$(date -u '+%Y-%m-%dT%H:%M:%SZ') offsite ok: $name, $size bytes, $(( age / 3600 )) h $(( age % 3600 / 60 )) min old, listed with the same size on attempt $listed" >> "$log"
