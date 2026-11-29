#!/usr/bin/env bash
# Uptime check for the live site, run from the server's own cron every 15 minutes.
# Runbook: docs/deploy/canli-ortam.md ("İzleme").
#
# Why here and not in GitHub Actions: GitHub's "schedule" trigger has never fired in this repository, so
# .github/workflows/uptime.yml only works when started by hand. The server's cron is reliable (it already runs the
# nightly backup).
#
# What one run does:
#   1. GETs every address twice, a few seconds apart. An address ending in /health must answer HTTP 200 with the
#      body {"status":"ok"}; every other address must answer HTTP 200. A User-Agent is sent: Cloudflare refuses
#      requests without one.
#   2. Nothing fails and nothing failed in the previous run: nothing happens.
#   3. An address fails in two consecutive runs: that is an outage. One alert e-mail names every failing address
#      with its HTTP status or curl error and the time. While the outage lasts the alert is repeated at most every
#      60 minutes.
#   4. Everything passes again after an alert was sent: one recovery e-mail.
#   A single failed run raises nothing: a deploy restarts the stack for some seconds.
#   One line per run is appended to the log, which is kept below about 1 MB.
#
# State, under $HOME/obikargo-uptime/ (outside the deploy directory, so a deploy does not touch it):
#   failed       the addresses that failed in the previous run, one per line
#   last-alert   time (epoch seconds) of the last alert e-mail handed over during the current outage
#   check.log    one line per run
#
# E-mail goes through the Cloudflare e-mail Worker (ops/email-worker). Its endpoint and key are read from the .env
# in the repository root, the directory above this script's (CF_EMAIL_ENDPOINT, CF_EMAIL_SECRET), and are never
# printed. A value already set in the environment wins over the file, which is how the script is tested against a
# mock. The Worker only reaches destination addresses verified in the Cloudflare account.
#
# Exit code: 0 every address answered, 1 at least one failed, 2 the script could not run (no state directory).
# Nothing is printed except in that last case, which has no log to write to: cron has nobody to show output to.
#
# Overrides for tests: OBIKARGO_UPTIME_URLS (space-separated addresses, replacing the four below) and
# OBIKARGO_UPTIME_TO (recipient). The health rule follows the address: it applies to any address ending in /health.
#
# Install: one crontab line, `*/15 * * * * $HOME/ObiKargo/scripts/uptime-check.sh # obikargo-uptime`. The deploy
# copies this file to ~/ObiKargo/scripts/ with its executable bit; the crontab line is installed by hand. To install
# it again (after an edit, or on a new server), drop the line that carries the marker `# obikargo-uptime` from the
# CURRENT `crontab -l` output, append the line and load the result back with `crontab -`; the runbook has the
# command. Never load a crontab composed earlier: the same crontab holds another project's lines.
#
# Limit: if the whole server is gone, its cron cannot alert either.
set -u
export LC_ALL=C
# bash 5.2 turns patsub_replacement on by default: "&" in a ${var/pat/rep} replacement then expands to the
# matched text, so html_escape's ${s//</&lt;} would emit "<lt;". Older bash rejects the option; ignore that.
shopt -u patsub_replacement 2>/dev/null || true

# --- settings ---------------------------------------------------------------------------------------------------
urls="${OBIKARGO_UPTIME_URLS:-https://obikargo.co/health https://obikargo.co/ https://admin.obikargo.co/ https://obikargo.co/api/public/cities}"
recipient="${OBIKARGO_UPTIME_TO:-taylanekin01@gmail.com}"
state_dir="$HOME/obikargo-uptime"
failed_file="$state_dir/failed"
last_alert_file="$state_dir/last-alert"
log_file="$state_dir/check.log"
tries=2                 # attempts per address in one run
max_time=10             # seconds per attempt (connect and transfer together)
pause=3                 # seconds between the two attempts
repeat_seconds=3600     # while an outage lasts, the alert is repeated at most this often ...
repeat_slack=60         # ... less this much, so that a run delayed by a second does not wait another 15 minutes
log_max_bytes=1000000   # once the log is past this, only its last lines are kept
log_keep_lines=5000
user_agent='ObiKargo-UptimeCheck/1.0 (+https://obikargo.co)'
expected_health_body='{"status":"ok"}'

script_path=$(readlink -f "${BASH_SOURCE[0]}") || exit 2
env_file="$(dirname "$(dirname "$script_path")")/.env"

# env_value KEY: prints the value of KEY from the .env file without quotes, or nothing when it is not set
env_value() {
  local key="$1" line value
  [ -r "$env_file" ] || return 0
  while IFS= read -r line || [ -n "$line" ]; do
    line=${line%$'\r'}
    case "$line" in
      "export $key="*) line=${line#"export "} ;;
      "$key="*) ;;
      *) continue ;;
    esac
    value=${line#*=}
    # trim whitespace at both ends
    value=${value#"${value%%[![:space:]]*}"}
    value=${value%"${value##*[![:space:]]}"}
    case "$value" in
      \"*\") value=${value#\"}; value=${value%\"} ;;
      \'*\') value=${value#\'}; value=${value%\'} ;;
      *) value=${value%%[[:space:]]#*}; value=${value%"${value##*[![:space:]]}"} ;;   # unquoted: " # ..." is a comment
    esac
    printf '%s\n' "$value"
    return 0
  done < "$env_file"
}

# --- state directory and temporary files -----------------------------------------------------------------------
if ! mkdir -p "$state_dir" 2>/dev/null || ! chmod 700 "$state_dir" 2>/dev/null; then
  echo "uptime-check: cannot create $state_dir" >&2
  exit 2
fi
work_dir=$(mktemp -d "$state_dir/tmp.XXXXXX") || { echo "uptime-check: cannot write into $state_dir" >&2; exit 2; }
trap 'rm -rf "$work_dir"' EXIT

mail_endpoint="${CF_EMAIL_ENDPOINT:-$(env_value CF_EMAIL_ENDPOINT)}"
mail_secret="${CF_EMAIL_SECRET:-$(env_value CF_EMAIL_SECRET)}"

# log TEXT: appends "<UTC time> TEXT" to the log and keeps the log small
log() {
  local size
  printf '%s %s\n' "$(date -u +%Y-%m-%dT%H:%M:%SZ)" "$*" >> "$log_file" || {
    echo "uptime-check: cannot write $log_file: $*" >&2
    return 0
  }
  size=$(( $(wc -c < "$log_file") ))
  if [ "$size" -gt "$log_max_bytes" ] && tail -n "$log_keep_lines" "$log_file" > "$work_dir/log.cut" 2>/dev/null; then
    cat "$work_dir/log.cut" > "$log_file"
  fi
}

# check URL: 0 when the address answers, else 1 with the reason in REASON
check() {
  local url="$1" attempt rc status message body
  for ((attempt = 1; attempt <= tries; attempt++)); do
    status=$(curl --silent --show-error --output "$work_dir/body" --write-out '%{http_code}' \
                  --max-time "$max_time" --user-agent "$user_agent" "$url" 2>"$work_dir/stderr")
    rc=$?
    if [ "$rc" -eq 0 ] && [ "$status" = 200 ]; then
      body=$(< "$work_dir/body")
      # $(< file) drops trailing newlines, so a final line break is accepted, anything else is not the body.
      if [ "${url%/health}" != "$url" ] && [ "$body" != "$expected_health_body" ] && [ "$body" != "$expected_health_body"$'\r' ]; then
        REASON="HTTP 200 but not the body $expected_health_body"
      else
        return 0
      fi
    elif [ "$rc" -eq 0 ]; then
      REASON="HTTP $status"
    else
      message=$(tr '\n' ' ' < "$work_dir/stderr")
      case "$message" in 'curl: ('*') '*) message=${message#*') '} ;; esac
      REASON="curl error $rc: ${message:-no detail}"
    fi
    [ "$attempt" -lt "$tries" ] && sleep "$pause"
  done
  return 1
}

# short REASON: the form used in the log line
short() {
  case "$1" in
    'curl error '*) printf '%s' "${1%%:*}" ;;
    'HTTP 200 but'*) printf 'body' ;;
    *) printf '%s' "$1" ;;
  esac
}

# html_escape TEXT / json_escape TEXT / config_escape TEXT: the same text for the mail body, the JSON payload
# (there is no jq on the server) and a double-quoted string in a curl config file
html_escape() {
  local s="$1"
  s=${s//&/&amp;}
  s=${s//</&lt;}
  s=${s//>/&gt;}
  s=${s//\"/&quot;}
  printf '%s' "$s"
}
json_escape() {
  local s="$1"
  s=${s//\\/\\\\}
  s=${s//\"/\\\"}
  s=${s//$'\n'/\\n}
  s=${s//$'\r'/}
  s=${s//$'\t'/\\t}
  printf '%s' "$s"
}
config_escape() {
  local s="$1"
  s=${s//\\/\\\\}
  s=${s//\"/\\\"}
  printf '%s' "$s"
}

# send_mail SUBJECT HTML: 0 when the Worker accepted the mail (HTTP 2xx), else 1. Sets MAIL_NOTE and MAIL_ERROR.
send_mail() {
  local subject="$1" html="$2" payload http rc message_id code
  MAIL_NOTE=''
  MAIL_ERROR=''
  if [ -z "$mail_endpoint" ] || [ -z "$mail_secret" ]; then
    MAIL_ERROR="CF_EMAIL_ENDPOINT or CF_EMAIL_SECRET is not set in $env_file"
    return 1
  fi
  # The endpoint and the key go through a private file (the work directory is 0700), not the curl command line,
  # where other users' ps would show them. The Worker answers 200 {"messageId": "..."}; failures carry a "code".
  printf 'url = "%s"\nheader = "x-api-key: %s"\n' "$(config_escape "$mail_endpoint")" "$(config_escape "$mail_secret")" > "$work_dir/mail.conf"
  payload=$(printf '{"to":"%s","subject":"%s","html":"%s"}' "$(json_escape "$recipient")" "$(json_escape "$subject")" "$(json_escape "$html")")
  http=$(curl --config "$work_dir/mail.conf" --silent --output "$work_dir/mail.out" --write-out '%{http_code}' \
              --max-time 20 --request POST --header 'Content-Type: application/json' --data-binary "$payload" 2>/dev/null)
  rc=$?
  rm -f "$work_dir/mail.conf"
  if [ "$rc" -eq 0 ] && [ "$http" -ge 200 ] && [ "$http" -lt 300 ]; then
    message_id=$(sed -n 's/.*"messageId"[[:space:]]*:[[:space:]]*"\([^"]*\)".*/\1/p' "$work_dir/mail.out" 2>/dev/null | head -n 1)
    MAIL_NOTE=", Worker HTTP $http${message_id:+, messageId ${message_id:0:60}}"
    return 0
  fi
  code=$(sed -n 's/.*"code"[[:space:]]*:[[:space:]]*"\([^"]*\)".*/\1/p' "$work_dir/mail.out" 2>/dev/null | head -n 1)
  MAIL_ERROR="curl exit $rc, HTTP $http${code:+, code $code}"
  return 1
}

# alert_html REPEAT: the Turkish body of an alert naming every failing address
alert_html() {
  local html i=0 url reason note
  html='<p><strong>ObiKargo şu anda yanıt vermiyor.</strong></p>'
  html="$html<p>Denetim zamanı: $tr_time (Türkiye saati), $utc_time UTC.</p>"
  if [ "$1" = repeat ]; then
    html="$html<p>Kesinti sürüyor: son uyarıdan bu yana $(((started - last_alert) / 60)) dakika geçti.</p>"
  fi
  html="$html"'<table cellpadding="0" cellspacing="0" border="0" style="border-collapse:collapse">'
  while [ "$i" -lt "${#fail_urls[@]}" ]; do
    url=${fail_urls[$i]}
    reason=${fail_reasons[$i]}
    if grep -Fxq -- "$url" "$work_dir/failed.prev"; then note='iki koşu üst üste hatalı'; else note='bu koşuda ilk kez hatalı'; fi
    html="$html<tr><td style=\"padding:4px 16px 4px 0;font-family:monospace;white-space:nowrap\">$(html_escape "$url")</td><td style=\"padding:4px 16px 4px 0\">$(html_escape "$reason")</td><td style=\"padding:4px 0;color:#6b7280\">$note</td></tr>"
    i=$((i + 1))
  done
  html="$html"'</table>'
  html="$html<p>Her adres bu koşuda iki kez denendi. Denetimi sunucunun kendi cron'u 15 dakikada bir yineliyor. Kesinti sürerken bu uyarı en fazla saatte bir yinelenir; her adres düzelince <strong>\"Site yeniden yanıt veriyor\"</strong> e-postası gelir.</p>"
  html="$html<p style=\"color:#6b7280;font-size:13px\">Otomatik ileti. Betik: <code>~/ObiKargo/scripts/uptime-check.sh</code>. Günlük: <code>~/obikargo-uptime/check.log</code>. Runbook: <code>docs/deploy/canli-ortam.md</code>.</p>"
  printf '%s' "<html lang=\"tr\"><body style=\"font-family:Arial,Helvetica,sans-serif;font-size:15px;line-height:1.5;color:#1f2937\">$html</body></html>"
}

# recovery_html: the Turkish body of the recovery mail
recovery_html() {
  local html
  html='<p><strong>ObiKargo yeniden yanıt veriyor.</strong> Tüm denetimler geçti.</p>'
  html="$html<p>Denetim zamanı: $tr_time (Türkiye saati), $utc_time UTC.</p>"
  html="$html<p>Son uyarıdan bu yana $(((started - last_alert) / 60)) dakika geçti.</p>"
  html="$html<p>Denetim 15 dakikada bir sürüyor. Yeni bir kesintide aynı adres iki koşu üst üste hatalı olunca uyarı gelir.</p>"
  html="$html<p style=\"color:#6b7280;font-size:13px\">Otomatik ileti. Günlük: <code>~/obikargo-uptime/check.log</code>. Runbook: <code>docs/deploy/canli-ortam.md</code>.</p>"
  printf '%s' "<html lang=\"tr\"><body style=\"font-family:Arial,Helvetica,sans-serif;font-size:15px;line-height:1.5;color:#1f2937\">$html</body></html>"
}

# --- the run ----------------------------------------------------------------------------------------------------
started=$(date +%s)
read -r -a url_list <<< "$urls"

REASON=''
fail_urls=()
fail_reasons=()
for url in "${url_list[@]}"; do
  if ! check "$url"; then
    fail_urls+=("$url")
    fail_reasons+=("$REASON")
  fi
done

# What the previous run left behind.
: > "$work_dir/failed.prev"
[ -f "$failed_file" ] && cat "$failed_file" > "$work_dir/failed.prev"
last_alert=''
[ -f "$last_alert_file" ] && read -r last_alert < "$last_alert_file"
case "$last_alert" in '' | *[!0-9]*) last_alert='' ;; esac

tr_time=$(TZ=Europe/Istanbul date '+%d.%m.%Y %H:%M')
utc_time=$(date -u '+%d.%m.%Y %H:%M')

if [ "${#fail_urls[@]}" -eq 0 ]; then
  if [ -n "$last_alert" ]; then
    if send_mail '[ObiKargo] Site yeniden yanıt veriyor' "$(recovery_html)"; then
      log "pass (recovered, recovery mail sent$MAIL_NOTE)"
    else
      log "pass (recovered, recovery mail FAILED: $MAIL_ERROR)"
    fi
  else
    log 'pass'
  fi
  rm -f "$failed_file" "$last_alert_file"
  exit 0
fi

printf '%s\n' "${fail_urls[@]}" > "$work_dir/failed"
mv -f "$work_dir/failed" "$failed_file"

# An address that failed in the previous run too makes this an outage.
confirmed=0
summary=''
i=0
while [ "$i" -lt "${#fail_urls[@]}" ]; do
  grep -Fxq -- "${fail_urls[$i]}" "$work_dir/failed.prev" && confirmed=$((confirmed + 1))
  summary="$summary ${fail_urls[$i]}=$(short "${fail_reasons[$i]}")"
  i=$((i + 1))
done

if [ "$confirmed" -eq 0 ]; then
  log "fail$summary (first failure, no alert yet)"
  exit 1
fi

if [ -n "$last_alert" ]; then
  elapsed=$((started - last_alert))
  if [ "$elapsed" -lt $((repeat_seconds - repeat_slack)) ]; then
    log "fail$summary (outage, alert sent $((elapsed / 60)) min ago, not repeated)"
    exit 1
  fi
  subject='[ObiKargo] Site hâlâ yanıt vermiyor'
  body=$(alert_html repeat)
else
  subject='[ObiKargo] Site yanıt vermiyor'
  body=$(alert_html first)
fi
subject="$subject: ${#url_list[@]} adresten $confirmed hatalı"

if send_mail "$subject" "$body"; then
  printf '%s\n' "$started" > "$last_alert_file"
  log "fail$summary (outage, alert sent$MAIL_NOTE)"
else
  log "fail$summary (outage, ALERT MAIL FAILED: $MAIL_ERROR)"
fi
exit 1
