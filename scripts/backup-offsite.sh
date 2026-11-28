#!/usr/bin/env bash
# Off-site copy of the newest database backup, into the Workers KV namespace behind the obikargo-email Worker.
# Runs from cron on the server; see docs/deploy/canli-ortam.md ("Yedek").
#
# The "Off-site backup" workflow (a GitHub artifact) is started by GitHub's schedule, which has never fired
# in this repository, and GitHub cannot be started from this server without a token. The Worker can: the
# server already holds its secret for the order e-mails (CF_EMAIL_SECRET in .env). The Worker keeps the
# newest fourteen archives.
#
# A failed run tells someone. It leaves one line in the log and mails one alert through the same Worker, on
# the order e-mails' path (POST {CF_EMAIL_ENDPOINT}): at most one mail a run, so a mail a night at most. A
# mail that cannot be sent (no key, Worker unreachable) is said so in the log line; the run fails all the same.
#
#   backup-offsite.sh   upload the newest archive, then make sure the store lists it with the same size
#
# Overrides, for by-hand runs and tests: APP_DIR, BACKUP_DIR, MAX_AGE_HOURS, ALERT_TO and LISTING_WAIT (below).
# Exit code: 0 the archive is uploaded and listed, 1 anything else.
set -euo pipefail
# Since bash 5.2 an & in the replacement of a ${var//pattern/replacement} means "the text that matched"; the
# server's bash 5.1 takes it literally, as the replacements below (html) expect.
shopt -u patsub_replacement 2>/dev/null || true

app_dir="${APP_DIR:-$HOME/ObiKargo}"
backup_dir="${BACKUP_DIR:-$HOME/obikargo-backups}"
# "Older than this" is a failure. The archive is written at 01:30 UTC and this runs at 02:41 UTC, so last
# night's archive is about 1 h 10 min old here. When the nightly backup did not run, the newest one is about
# 25 h 10 min old: 24 hours notices that the same night, a limit above 25 hours not until the next one.
max_age_hours="${MAX_AGE_HOURS:-24}"
alert_to="${ALERT_TO:-taylanekin01@gmail.com}"
# Seconds between the tries to read the listing; the tests set 0 so that the tries take no time.
listing_wait="${LISTING_WAIT:-10}"

mkdir -p "$backup_dir"
log="$backup_dir/offsite.log"
# A private directory (0700) for the temporary files; `finish` removes it on every exit.
work="$(mktemp -d)" || { echo "ERROR: could not create a temporary directory." >&2; exit 1; }
body="$work/body"        # what the Worker answers
headers="$work/headers"  # the header with the key
mail="$work/mail"        # the alert, as JSON
err="$work/err"          # what curl says when it fails

# What failed, in the words of the log and of the mail; empty while nothing has. `step` names what is under
# way, for a failure that no check saw coming.
failure="" mail_text="" step="starting"
endpoint="" secret=""

# fail LOG_TEXT MAIL_TEXT: what failed, in English for the log and in Turkish for the mail. `finish` does the rest.
fail() { failure="$1"; mail_text="$2"; exit 1; }

# json TEXT: TEXT as a JSON string. html TEXT: TEXT fit for the mail. code TEXT: TEXT inside <code> in the mail.
json() {
  local s="$1"
  s="${s//\\/\\\\}"; s="${s//\"/\\\"}"
  s="${s//$'\n'/\\n}"; s="${s//$'\r'/}"; s="${s//$'\t'/\\t}"
  # Other control characters would make the JSON invalid; none belongs in a path, a name or a sentence.
  s="${s//[$'\001'-$'\010'$'\013'$'\014'$'\016'-$'\037']/}"
  printf '"%s"' "$s"
}
html() {
  local s="$1"
  s="${s//&/&amp;}"; s="${s//</&lt;}"; s="${s//>/&gt;}"; s="${s//\"/&quot;}"
  printf '%s' "$s"
}
code() { printf '<code>%s</code>' "$(html "$1")"; }
# squash LIMIT FILE...: what curl wrote, or the Worker answered, as one line of at most LIMIT characters
squash() {
  local limit="$1"; shift
  cat "$@" 2>/dev/null | tr '\n' ' ' | head -c "$limit" | sed -e 's/[[:space:]]*$//'
}

# Mails the failure through the Worker's /send, the order e-mails' path. Prints how it went, for the log line.
send_mail() {
  local subject='[ObiKargo] Gece yedeği site dışına alınamadı' http rc
  if [ -z "$endpoint" ] || [ -z "$secret" ]; then
    echo "NOT sent (CF_EMAIL_ENDPOINT or CF_EMAIL_SECRET is not set in $app_dir/.env)"
    return
  fi
  printf '{"to":%s,"subject":%s,"html":%s}\n' "$(json "$alert_to")" "$(json "$subject")" \
    "$(json "<p><strong>Gece yedeği site dışına alınamadı.</strong> $mail_text Ayrıntı: $(code "$log").</p>")" > "$mail"
  # One attempt, not curl's retries: a second attempt could put a second copy of the alert in the mailbox.
  http="$(curl -sS --connect-timeout 15 --max-time 60 -o "$body" -w '%{http_code}' \
    -X POST -H @"$headers" -H 'content-type: application/json' --data-binary @"$mail" "$endpoint" 2>"$err")"
  rc=$?
  if [ "$rc" -eq 0 ] && [ "$http" = 200 ]; then
    echo "sent ($(squash 160 "$body"))"
  else
    echo "NOT sent (curl exit $rc, HTTP ${http:-000}: $(squash 200 "$body" "$err"))"
  fi
}

# Is stderr already this log? Under cron it is, because the crontab line ends in `>> log 2>&1`, and that is
# how the failure line reaches the log there. Linux only; elsewhere the answer is no.
stderr_is_log() {
  local a b
  a="$(stat -Lc '%d:%i' "/proc/$$/fd/2" 2>/dev/null)" && b="$(stat -c '%d:%i' "$log" 2>/dev/null)" && [ -n "$a" ] && [ "$a" = "$b" ]
}

# Runs on every exit. A failure is written to the log once and mailed once, however the script got there:
# through `fail`, or through an error no check saw coming (then `step` is all it can say about where).
finish() {
  local rc=$? status line
  set +e
  if [ "$rc" -ne 0 ]; then
    if [ -z "$failure" ]; then
      failure="the script stopped unexpectedly while $step (exit code $rc)."
      mail_text="Betik, $(code "$step") adımında beklenmedik bir hatayla durdu (çıkış kodu $rc)."
    fi
    status="$(send_mail)"
    # Every failure text ends with its own full stop.
    line="$(date -u '+%Y-%m-%dT%H:%M:%SZ') offsite FAILED: $failure Alert mail to $alert_to: $status"
    stderr_is_log || printf '%s\n' "$line" >> "$log"
    printf '%s\n' "$line" >&2
  fi
  rm -rf "$work"
  exit "$rc"
}
trap finish EXIT

# Two values out of .env, without sourcing it: the file holds every other secret of the stack too. Neither
# value is ever printed.
step="reading $app_dir/.env"
env_file="$app_dir/.env"
[ -f "$env_file" ] || fail "$env_file is missing." "$(code "$env_file") dosyası yok."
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
[ -n "$endpoint" ] && [ -n "$secret" ] || fail "CF_EMAIL_ENDPOINT and CF_EMAIL_SECRET must both be set in $env_file. See docs/deploy/canli-ortam.md." \
  "$(code "$env_file") içinde CF_EMAIL_ENDPOINT ya da CF_EMAIL_SECRET eksik."
# The e-mail endpoint is {worker}/send; the backups live under the same Worker.
base="${endpoint%/send}"
# The key reaches curl through a file in the private directory, not its command line: every account on this
# server can read the command line of a running process, and the upload runs for a few seconds.
printf 'x-api-key: %s\n' "$secret" > "$headers"

# The newest archive. No match is "none", not an error.
step="looking for the newest archive"
newest=""
for candidate in "$backup_dir"/obikargo-db-*.tar.gz; do
  [ -f "$candidate" ] || continue
  if [ -z "$newest" ] || [ "$candidate" -nt "$newest" ]; then newest="$candidate"; fi
done
see_runbook=' See docs/deploy/canli-ortam.md.'
nightly='the nightly backup (scripts/backup-db.sh, cron 01:30 UTC)'
[ -n "$newest" ] || fail "no backup in $backup_dir (obikargo-db-*.tar.gz): $nightly has produced nothing.$see_runbook" \
  "$(code "$backup_dir") içinde arşiv yok (obikargo-db-*.tar.gz): gecelik yedek hiç üretilmemiş ya da silinmiş."

# backup-db.sh writes an archive under its final name, so one this young may still be incomplete.
name="$(basename "$newest")"
step="checking the age of $name"
age=$(( $(date +%s) - $(stat -c %Y "$newest") ))
age_text="$(( age / 3600 )) h $(( age % 3600 / 60 )) min"
[ "$age" -ge 180 ] || fail "the newest backup is less than 3 minutes old and may still be written; run again in a few minutes." \
  "En yeni arşiv $(code "$name") üç dakikadan genç; henüz yazılıyor olabilir."
[ "$age" -le $(( max_age_hours * 3600 )) ] || fail "the newest backup ($name) is $age_text old, more than $max_age_hours: $nightly did not run.$see_runbook" \
  "En yeni arşiv $(code "$name") $(( age / 3600 )) saat $(( age % 3600 / 60 )) dakika eski (sınır $max_age_hours saat): gecelik yedek en az bir gecedir yapılmıyor."

size="$(stat -c %s "$newest")"
name_pattern="\{[^{}]*\"name\": *\"$name\"[^{}]*\}"
size_pattern="\"size\": *$size([,}])"

step="uploading $name"
status="$(curl -sS --connect-timeout 15 --max-time 300 --retry 2 -o "$body" -w '%{http_code}' \
  -X PUT --data-binary "@$newest" -H @"$headers" -H 'content-type: application/gzip' "$base/backups/$name" 2>"$err")" \
  || fail "could not reach $base/backups/$name: $(squash 200 "$err")." \
  "$(code "$name") arşivi yüklenemedi: Worker'a ulaşılamadı ($(html "$(squash 200 "$err")"))."
[ "$status" = 200 ] || fail "the upload of $name answered HTTP $status: $(squash 200 "$body")." \
  "$(code "$name") arşivi yüklenemedi (HTTP $status)."

# Workers KV is eventually consistent, so the listing is asked a few times before the upload is called lost.
# It is one line of JSON: [{"name":"...","size":123,"uploadedAt":"..."},...], newest first.
# The entry of this archive is taken whatever the order of its fields; the size must match as a whole number.
step="checking that the store lists $name"
listed=""
for attempt in 1 2 3 4 5 6; do
  curl -sS --connect-timeout 15 --max-time 60 -o "$body" "$base/backups" -H @"$headers" 2>"$err" \
    || fail "the upload of $name answered 200, but the listing at $base/backups could not be read: $(squash 200 "$err")." \
    "$(code "$name") arşivi yüklendi ama deponun listesi okunamadı."
  entry="$(grep -oE "$name_pattern" "$body" | head -n 1 || true)"
  if [[ "$entry" =~ $size_pattern ]]; then listed="$attempt"; break; fi
  if [ "$attempt" -lt 6 ]; then sleep "$listing_wait"; fi
done
[ -n "$listed" ] || fail "the upload of $name answered 200, but the listing at $base/backups does not show it with $size bytes after 6 attempts: $(squash 300 "$body")." \
  "$(code "$name") arşivi yüklendi ama depo listesi onu $size baytla göstermedi (6 deneme)."

printf '%s\n' "$(date -u '+%Y-%m-%dT%H:%M:%SZ') offsite ok: $name, $size bytes, $age_text old, listed with the same size on attempt $listed" >> "$log"
