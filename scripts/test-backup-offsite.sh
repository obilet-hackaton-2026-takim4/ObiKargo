#!/usr/bin/env bash
# Tests for scripts/backup-offsite.sh. Nothing here reaches the server, Cloudflare or a mailbox: the script is
# run through its cases on this machine against the real Worker code, served by
# scripts/test-support/fake-email-worker.mjs on a fake KV namespace and an e-mail stand-in that records every
# message instead of sending it. Each case checks the exit code, the log, stderr, the temporary files and what
# the Worker was asked to send.
#
# Needs Linux (bash 4 or later, GNU coreutils, curl) and Node; CI runs it in the "config" job. On a Mac, run
# it in a Linux container that has both, for example:
#   docker run --rm -v "$PWD:/repo" -w /repo node:24-bookworm bash scripts/test-backup-offsite.sh
#
# Exit code: 0 every check passed, 1 at least one failed, 2 the tests could not run here.
set -uo pipefail

here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
script="$here/backup-offsite.sh"
fake="$here/test-support/fake-email-worker.mjs"

for tool in curl node stat; do
  command -v "$tool" >/dev/null 2>&1 || { echo "missing on this machine: $tool" >&2; exit 2; }
done
stat -c %s / >/dev/null 2>&1 || { echo "needs GNU coreutils (stat -c); see the head of this file" >&2; exit 2; }

work="$(mktemp -d)" || exit 2
cases="$work/cases"
mkdir -p "$cases" "$work/tmp"
workers=()
cleanup() { for pid in ${workers[@]+"${workers[@]}"}; do kill "$pid" 2>/dev/null; done; rm -rf "$work"; }
trap cleanup EXIT

# --- what the checks are written with -----------------------------------------------------------------------------
pass=0; failed=0
ok() { pass=$((pass + 1)); printf '  ok    %s\n' "$1"; }
bad() { failed=$((failed + 1)); printf '  FAIL  %s\n' "$1"; }
heading() { printf '\n%s\n' "$1"; }
a_eq() { if [ "$2" = "$3" ]; then ok "$1"; else bad "$1: expected [$2], got [$3]"; fi; }
a_re() { if grep -qE -- "$2" "$3" 2>/dev/null; then ok "$1"; else bad "$1: no match for /$2/ in $(basename "$3")"; fi; }
a_nre() { if grep -qE -- "$2" "$3" 2>/dev/null; then bad "$1: unexpected match for /$2/"; else ok "$1"; fi; }
a_count() { local n; n="$(grep -cE -- "$3" "$4" 2>/dev/null)"; a_eq "$1" "$2" "$n"; }
a_has() { if printf '%s' "$html" | grep -qF -- "$2"; then ok "$1"; else bad "$1: not in the mail: $2"; fi; }

# j PORT EXPRESSION: an expression over d, the Worker stand-in's record { mailCalls, sent }
j() {
  curl -sS "http://127.0.0.1:$1/_sent" \
    | node -e 'let text = ""; process.stdin.on("data", (c) => (text += c)).on("end", () => { const d = JSON.parse(text); console.log(eval(process.argv[1])) })' "$2" 2>/dev/null
}
reset() { for p in "$@"; do curl -sS -X POST "http://127.0.0.1:$p/_reset" >/dev/null; done; }
attempts() { j "$1" 'd.mailCalls'; }
delivered() { j "$1" 'd.sent.length'; }
# first_mail PORT: puts the html of the first recorded mail into `html`
first_mail() { html="$(j "$1" 'd.sent.length ? d.sent[0].html : ""')"; }

log_of() { printf '%s/backups/offsite.log' "$cases/$1"; }
rc_of() { cat "$cases/$1/rc"; }
tmp_of() { cat "$cases/$1/tmp"; }

# --- the Workers: plain; listing lagging two calls; listing never showing the newest key; every mail refused
# start_worker [VAR=value ...]: starts one on a free port; its port is then in worker_port.
worker_port=''
start_worker() {
  local out="$work/worker-$#-$RANDOM.out" pid
  env PORT=0 "$@" node "$fake" > "$out" 2>&1 &
  pid=$!
  workers+=("$pid")
  for _ in $(seq 1 100); do
    grep -q '^listening [0-9]' "$out" 2>/dev/null && break
    sleep 0.1
  done
  if ! grep -q '^listening [0-9]' "$out"; then
    echo "the Worker stand-in did not start; its output:" >&2
    cat "$out" >&2
    exit 2
  fi
  worker_port="$(sed -n 's/^listening \([0-9]*\).*/\1/p' "$out")"
}
start_worker; plain="$worker_port"
start_worker HIDE_LISTS=2; lag="$worker_port"
start_worker HIDE_LISTS=99; never="$worker_port"
start_worker MAIL_FAILS=1; nomail="$worker_port"
# A port nothing listens on, for "the Worker is unreachable": one that was free a moment ago.
closed="$(node -e 'const s = require("net").createServer(); s.listen(0, "127.0.0.1", () => { console.log(s.address().port); s.close() })')"

# --- how the script is run ----------------------------------------------------------------------------------------
# run CASE [VAR=value ...]: by hand, with stderr captured to CASE/stderr. Later VAR=value arguments win.
# The script's temporary files go to a directory of their own, so that anything it leaves behind is seen.
run() {
  local c="$1" before after
  shift
  before="$(ls -1A "$work/tmp")"
  env TMPDIR="$work/tmp" LISTING_WAIT=0 APP_DIR="$cases/$c/app" BACKUP_DIR="$cases/$c/backups" "$@" \
    bash "$script" 2>"$cases/$c/stderr"
  echo "rc=$?" > "$cases/$c/rc"
  after="$(ls -1A "$work/tmp")"
  if [ "$before" = "$after" ] && [ -z "$after" ]; then echo clean > "$cases/$c/tmp"; else echo DIRTY > "$cases/$c/tmp"; fi
}
# run_cron CASE [VAR=value ...]: the crontab line itself, redirection included
run_cron() {
  local c="$1" before after
  shift
  before="$(ls -1A "$work/tmp")"
  env TMPDIR="$work/tmp" LISTING_WAIT=0 APP_DIR="$cases/$c/app" BACKUP_DIR="$cases/$c/backups" "$@" \
    bash -c "bash '$script' >> '$cases/$c/backups/offsite.log' 2>&1 # obikargo-backup-offsite"
  echo "rc=$?" > "$cases/$c/rc"
  after="$(ls -1A "$work/tmp")"
  if [ "$before" = "$after" ] && [ -z "$after" ]; then echo clean > "$cases/$c/tmp"; else echo DIRTY > "$cases/$c/tmp"; fi
}

# --- the cases on disk --------------------------------------------------------------------------------------------
GOOD=obikargo-db-20261128T013004Z.tar.gz
SIZE=2097152
# mk CASE: an app directory with an .env holding only an unrelated line, and an empty backup directory
mk() { mkdir -p "$cases/$1/app" "$cases/$1/backups"; echo 'OTHER=value' > "$cases/$1/app/.env"; }
# with_key CASE PORT: the endpoint and the key in the .env
with_key() {
  printf 'CF_EMAIL_ENDPOINT=http://127.0.0.1:%s/send\nCF_EMAIL_SECRET=test-secret\n' "$2" >> "$cases/$1/app/.env"
}
# put CASE SECONDS-AGO NAME: a 2 MB "archive" with that age
put() { cp "$work/archive.bin" "$cases/$1/backups/$3"; touch -d "@$(( $(date +%s) - $2 ))" "$cases/$1/backups/$3"; }
# stamp CASE SECONDS-AGO: a nightly.stamp with that age, as the NIGHTLY=1 cron run of backup-db.sh writes it
stamp() { printf '%s\n' "$(date -u -d "@$(( $(date +%s) - $2 ))" '+%Y-%m-%dT%H:%M:%SZ')" > "$cases/$1/backups/nightly.stamp"; }
head -c "$SIZE" /dev/urandom > "$work/archive.bin"

mk none; with_key none "$plain"
mk cronfail; with_key cronfail "$plain"
mk old; with_key old "$plain"; put old $((25 * 3600 + 660)) "$GOOD"
mk oldok; with_key oldok "$plain"; put oldok $((25 * 3600 + 660)) "$GOOD"
mk young; with_key young "$plain"; put young 0 "$GOOD"
mk upload; with_key upload "$plain"
put upload $((20 * 3600)) obikargo-db-20261127T013004Z.tar.gz
put upload 7200 obikargo-db-old.tar.gz
mk unreachable; with_key unreachable "$closed"
mk wrongkey
printf 'CF_EMAIL_ENDPOINT=http://127.0.0.1:%s/send\nCF_EMAIL_SECRET=nope\n' "$plain" >> "$cases/wrongkey/app/.env"
mk nomail; with_key nomail "$nomail"
mk badto; with_key badto "$plain"
mk alertto; with_key alertto "$plain"
mk noenv; mk noenvfile; rm "$cases/noenvfile/app/.env"
mk unexpected; with_key unexpected "$plain"; put unexpected 7200 "$GOOD"
mk lag; with_key lag "$lag"; put lag 7200 "$GOOD"
mk never; with_key never "$never"; put never 7200 "$GOOD"
mk ok; with_key ok "$plain"; put ok $((3600 + 660)) "$GOOD"
mk cronok; with_key cronok "$plain"; put cronok 7200 "$GOOD"
mk stampok; with_key stampok "$plain"; stamp stampok $((3600 + 660)); put stampok $((3600 + 660)) "$GOOD"
mk stampold; with_key stampold "$plain"; stamp stampold $((25 * 3600 + 660)); put stampold 660 "$GOOD"
mk badstamp; with_key badstamp "$plain"; put badstamp 7200 "$GOOD"; printf 'not-a-timestamp\n' > "$cases/badstamp/backups/nightly.stamp"
mk oddname; with_key oddname "$plain"; put oddname 7200 'obikargo-db-a&b<c>"d.tar.gz'
mk quotedir; with_key quotedir "$plain"
reset "$plain" "$lag" "$never" "$nomail"

# --- failures: exit code 1, one line in the log, one mail --------------------------------------------------------
heading '1. no archive, run by hand (stderr captured)'
run none
a_eq 'exit code' 'rc=1' "$(rc_of none)"
a_eq 'mail attempts at the Worker' 1 "$(attempts "$plain")"
a_eq 'mails delivered' 1 "$(delivered "$plain")"
a_eq 'subject' '[ObiKargo] Gece yedeği site dışına alınamadı' "$(j "$plain" 'd.sent[0].subject')"
a_eq 'recipient, the default' 'taylanekin01@gmail.com' "$(j "$plain" 'd.sent[0].to')"
a_eq 'sender, fixed by the Worker' 'no-reply@obikargo.co' "$(j "$plain" 'd.sent[0].from')"
first_mail "$plain"
a_has 'mail: the step that failed' 'içinde arşiv yok (obikargo-db-*.tar.gz): gecelik yedek hiç üretilmemiş ya da silinmiş.'
a_has 'mail: where it looked' "<code>$cases/none/backups</code>"
a_has 'mail: where the log is' "Ayrıntı: <code>$cases/none/backups/offsite.log</code>."
a_eq 'mail: one paragraph' 1 "$(printf '%s' "$html" | grep -o '<p>' | wc -l | tr -d ' ')"
a_count 'log: one FAILED line' 1 'offsite FAILED' "$(log_of none)"
a_re 'log: what failed' "^....-..-..T..:..:..Z offsite FAILED: no backup in $cases/none/backups \(obikargo-db-\*\.tar\.gz\): the nightly backup \(scripts/backup-db\.sh, cron 01:30 UTC\) has produced nothing\. See docs/deploy/canli-ortam\.md\. Alert mail" "$(log_of none)"
a_re 'log: that the mail went, with its message id' 'Alert mail to taylanekin01@gmail.com: sent \(\{"messageId":"mail-[0-9]+"\}\)$' "$(log_of none)"
a_re 'stderr: the same line' "offsite FAILED: no backup in $cases/none/backups .* Alert mail to taylanekin01@gmail.com: sent \(" "$cases/none/stderr"
a_eq 'temporary files left behind' clean "$(tmp_of none)"

heading '2. the same failure once more: one more mail and one more line, one per failed run'
run none
a_eq 'mails delivered after two failed runs' 2 "$(delivered "$plain")"
a_eq 'mail attempts after two failed runs' 2 "$(attempts "$plain")"
a_count 'log: one line per failed run, in the same log' 2 'offsite FAILED' "$(log_of none)"

heading '3. the crontab line itself (>> log 2>&1): the failure is in the log exactly once'
reset "$plain"; run_cron cronfail
a_eq 'exit code' 'rc=1' "$(rc_of cronfail)"
a_count 'log: exactly one FAILED line, not twice' 1 'offsite FAILED' "$(log_of cronfail)"
a_re 'log: with the mail status' 'offsite FAILED: no backup .* Alert mail to taylanekin01@gmail.com: sent \(' "$(log_of cronfail)"
a_eq 'mails delivered' 1 "$(delivered "$plain")"
a_eq 'temporary files left behind' clean "$(tmp_of cronfail)"

heading '4. no nightly.stamp, archive 25 h 11 min old against the default limit of 24 h: the legacy fallback (the missed night)'
reset "$plain"; run old
a_eq 'exit code' 'rc=1' "$(rc_of old)"
a_re 'log: age and limit' "offsite FAILED: the newest backup \($GOOD\) is 25 h 1[0-9] min old, more than 24: the nightly backup \(scripts/backup-db\.sh, cron 01:30 UTC\) did not run\." "$(log_of old)"
a_eq 'mails delivered' 1 "$(delivered "$plain")"
first_mail "$plain"
age_pattern="<code>$GOOD</code> 25 saat 1[0-9] dakika eski \\(sınır 24 saat\\): gecelik yedek en az bir gecedir yapılmıyor\\."
if printf '%s' "$html" | grep -qE "$age_pattern"; then ok 'mail: the archive, its age and the limit'; else bad "mail text: $html"; fi

heading '5. the same archive with MAX_AGE_HOURS=30: overridable, the upload succeeds, no mail'
reset "$plain"; run oldok 'MAX_AGE_HOURS=30'
a_eq 'exit code' 'rc=0' "$(rc_of oldok)"
a_eq 'mail attempts' 0 "$(attempts "$plain")"
a_re 'log: ok, with the age' "^....-..-..T..:..:..Z offsite ok: $GOOD, $SIZE bytes, 25 h 1[0-9] min old, listed with the same size on attempt 1$" "$(log_of oldok)"

heading '5a. a fresh nightly stamp with a fresh archive: the stamp is the proof of the night, no mail'
reset "$plain"; run stampok
a_eq 'exit code' 'rc=0' "$(rc_of stampok)"
a_eq 'mail attempts' 0 "$(attempts "$plain")"
a_re 'log: ok, with the age' "^....-..-..T..:..:..Z offsite ok: $GOOD, $SIZE bytes, 1 h 1[0-9] min old, listed with the same size on attempt 1$" "$(log_of stampok)"

heading '5b. an old nightly stamp under a fresh archive: a backup taken by hand cannot mask the missed night'
reset "$plain"; run stampold
a_eq 'exit code' 'rc=1' "$(rc_of stampold)"
a_re 'log: the stamp, its age and the limit' "offsite FAILED: the nightly stamp \($cases/stampold/backups/nightly\.stamp\) is 25 h 1[0-9] min old, more than 25: the nightly backup \(scripts/backup-db\.sh, cron 01:30 UTC\) did not run \(a backup taken by hand writes no stamp\)\. See docs/deploy/canli-ortam\.md\. Alert mail" "$(log_of stampold)"
a_eq 'mails delivered' 1 "$(delivered "$plain")"
first_mail "$plain"
stamp_old_pattern="Gecelik yedek damgası \(<code>nightly\.stamp</code>\) 25 saat 1[0-9] dakika eski \(sınır 25 saat\): gecelik yedek en az bir gecedir yapılmıyor; elle alınan yedek bu damgayı yazmaz\."
if printf '%s' "$html" | grep -qE "$stamp_old_pattern"; then ok 'mail: the stamp, its age and the limit'; else bad "mail text: $html"; fi

heading '5c. a nightly stamp that cannot be parsed: fail closed, even though the archive is fresh enough for the old rule'
reset "$plain"; run badstamp
a_eq 'exit code' 'rc=1' "$(rc_of badstamp)"
a_re 'log: the stamp is not a timestamp' "offsite FAILED: the nightly stamp \($cases/badstamp/backups/nightly\.stamp\) is not an ISO-8601 UTC timestamp: not-a-timestamp\. See docs/deploy/canli-ortam\.md\. Alert mail" "$(log_of badstamp)"
a_eq 'mails delivered' 1 "$(delivered "$plain")"
first_mail "$plain"
a_has 'mail: the stamp could not be read' 'Gecelik yedek damgası (<code>nightly.stamp</code>) okunamadı: ISO-8601 UTC zaman damgası değil.'

heading '6. archive younger than three minutes'
reset "$plain"; run young
a_eq 'exit code' 'rc=1' "$(rc_of young)"
a_eq 'mails delivered' 1 "$(delivered "$plain")"
first_mail "$plain"
a_has 'mail: why' "<code>$GOOD</code> üç dakikadan genç; henüz yazılıyor olabilir."
a_re 'log' 'offsite FAILED: the newest backup is less than 3 minutes old and may still be written; run again in a few minutes\.' "$(log_of young)"

heading '7. the Worker refuses the upload (HTTP 400, the name is no archive name)'
reset "$plain"; run upload
a_eq 'exit code' 'rc=1' "$(rc_of upload)"
a_re 'log: the original failure' 'offsite FAILED: the upload of obikargo-db-old\.tar\.gz answered HTTP 400: \{"error":"Geçersiz yedek adı"\}\. Alert mail' "$(log_of upload)"
a_eq 'mails delivered' 1 "$(delivered "$plain")"
first_mail "$plain"
a_has 'mail: the archive and the step' '<code>obikargo-db-old.tar.gz</code> arşivi yüklenemedi (HTTP 400).'

heading '8. the Worker is unreachable: the mail cannot go either, the log keeps both'
reset "$plain"; run unreachable
a_eq 'exit code' 'rc=1' "$(rc_of unreachable)"
a_eq 'mails delivered' 0 "$(delivered "$plain")"
a_count 'log: one line' 1 'offsite FAILED' "$(log_of unreachable)"
a_re 'log: the original failure' "offsite FAILED: no backup in $cases/unreachable/backups .* has produced nothing\. See docs/deploy/canli-ortam\.md\." "$(log_of unreachable)"
a_re 'log: and that the mail did not go, with the reason' 'Alert mail to taylanekin01@gmail.com: NOT sent \(curl exit 7, HTTP 000: curl: \(7\) [^)]*\)$' "$(log_of unreachable)"
a_eq 'temporary files left behind' clean "$(tmp_of unreachable)"

heading '9. a wrong key: nothing can be authorised, the mail included'
reset "$plain"; run wrongkey
a_eq 'exit code' 'rc=1' "$(rc_of wrongkey)"
a_eq 'mails delivered' 0 "$(delivered "$plain")"
a_re 'log: the original failure, then the refused mail' "offsite FAILED: no backup in $cases/wrongkey/backups .* Alert mail to taylanekin01@gmail.com: NOT sent \(curl exit 0, HTTP 403: Yetkisiz\)$" "$(log_of wrongkey)"

# --- the e-mail call itself failing ------------------------------------------------------------------------------
heading '10. the e-mail call fails (Worker 502): the original failure is not hidden'
reset "$nomail"; run nomail
a_eq 'exit code still non-zero' 'rc=1' "$(rc_of nomail)"
a_eq 'exactly one attempt, no retry' 1 "$(attempts "$nomail")"
a_eq 'mails delivered' 0 "$(delivered "$nomail")"
a_re 'log: the original failure' "offsite FAILED: no backup in $cases/nomail/backups .* has produced nothing\. See docs/deploy/canli-ortam\.md\." "$(log_of nomail)"
a_re 'log: why the mail did not go' 'Alert mail to taylanekin01@gmail.com: NOT sent \(curl exit 0, HTTP 502: \{"error":"E-posta gönderilemedi","code":"E_RECIPIENT_PLAN_RESTRICTED"\}\)$' "$(log_of nomail)"

heading '11. ALERT_TO: an override, and an invalid one'
reset "$plain"; run alertto 'ALERT_TO=ops@example.com'
a_eq 'exit code' 'rc=1' "$(rc_of alertto)"
a_eq 'recipient, overridden' 'ops@example.com' "$(j "$plain" 'd.sent[0].to')"
a_re 'log names the overridden recipient' 'Alert mail to ops@example.com: sent \(' "$(log_of alertto)"
reset "$plain"; run badto 'ALERT_TO=not-an-address'
a_eq 'exit code' 'rc=1' "$(rc_of badto)"
a_eq 'mails delivered' 0 "$(delivered "$plain")"
a_re 'log: the original failure is still there' "offsite FAILED: no backup in $cases/badto/backups" "$(log_of badto)"
a_re 'log: the Worker refused the address' 'Alert mail to not-an-address: NOT sent \(curl exit 0, HTTP 400: \{"error":"Geçersiz alan\(lar\): to"\}\)$' "$(log_of badto)"

heading '12. no key to mail with'
reset "$plain"; run noenv
a_eq 'exit code' 'rc=1' "$(rc_of noenv)"
a_eq 'mail attempts' 0 "$(attempts "$plain")"
a_re 'log: the values are missing, so no mail could go' "offsite FAILED: CF_EMAIL_ENDPOINT and CF_EMAIL_SECRET must both be set in $cases/noenv/app/\.env\. See docs/deploy/canli-ortam\.md\. Alert mail to taylanekin01@gmail.com: NOT sent \(CF_EMAIL_ENDPOINT or CF_EMAIL_SECRET is not set in $cases/noenv/app/\.env\)$" "$(log_of noenv)"
reset "$plain"; run noenvfile
a_eq 'exit code, no .env at all' 'rc=1' "$(rc_of noenvfile)"
a_re 'log' "offsite FAILED: $cases/noenvfile/app/\.env is missing\. Alert mail to taylanekin01@gmail.com: NOT sent \(CF_EMAIL_ENDPOINT or CF_EMAIL_SECRET is not set" "$(log_of noenvfile)"

heading '13. a failure no check saw coming (MAX_AGE_HOURS=abc): still one line and one mail'
reset "$plain"; run unexpected 'MAX_AGE_HOURS=abc'
a_eq 'exit code' 'rc=1' "$(rc_of unexpected)"
a_re 'log: the step, the code, the mail' "offsite FAILED: the script stopped unexpectedly while checking the age of $GOOD \(exit code 1\)\. Alert mail to taylanekin01@gmail.com: sent \(" "$(log_of unexpected)"
a_eq 'mails delivered' 1 "$(delivered "$plain")"
first_mail "$plain"
a_has 'mail: the step and the code' "<code>checking the age of $GOOD</code> adımında beklenmedik bir hatayla durdu (çıkış kodu 1)."
a_eq 'temporary files left behind' clean "$(tmp_of unexpected)"

heading '14. odd characters reach the mail intact (bash 5.2 reads an & in a replacement as the match)'
reset "$plain"; run oddname
a_eq 'mails delivered, the Worker accepted the JSON' 1 "$(delivered "$plain")"
first_mail "$plain"
a_has 'name: HTML-escaped in the mail, the JSON around it intact' '<code>obikargo-db-a&amp;b&lt;c&gt;&quot;d.tar.gz</code> arşivi yüklenemedi (HTTP 400).'
reset "$plain"; run quotedir "BACKUP_DIR=$cases/quotedir/back\"up\\x"
a_eq 'mails delivered, with a quote and a backslash in the path' 1 "$(delivered "$plain")"
first_mail "$plain"
a_has 'path: intact in the mail' "<code>$cases/quotedir/back&quot;up\\x</code> içinde arşiv yok"
a_re 'the log is where BACKUP_DIR says' 'offsite FAILED: no backup .* Alert mail to taylanekin01@gmail.com: sent' "$cases/quotedir/back\"up\\x/offsite.log"

# --- successes: no mail at all -----------------------------------------------------------------------------------
heading '15. a good night run by hand: no mail, one ok line, nothing on stderr'
reset "$plain"; run ok
a_eq 'exit code' 'rc=0' "$(rc_of ok)"
a_eq 'mail attempts' 0 "$(attempts "$plain")"
a_re 'log: ok, 1 h 11 min old' "^....-..-..T..:..:..Z offsite ok: $GOOD, $SIZE bytes, 1 h 1[0-9] min old, listed with the same size on attempt 1$" "$(log_of ok)"
a_nre 'log: no FAILED' 'FAILED' "$(log_of ok)"
a_eq 'stderr is empty' 0 "$(wc -c < "$cases/ok/stderr" | tr -d ' ')"
a_eq 'temporary files left behind' clean "$(tmp_of ok)"

heading '16. a good night under the crontab line: one ok line'
reset "$plain"; run_cron cronok
a_eq 'exit code' 'rc=0' "$(rc_of cronok)"
a_count 'log: exactly one ok line' 1 'offsite ok' "$(log_of cronok)"
a_eq 'mail attempts' 0 "$(attempts "$plain")"

heading '17. the listing lags behind: asked again, no mail'
reset "$lag"; run lag
a_eq 'exit code' 'rc=0' "$(rc_of lag)"
a_eq 'mail attempts' 0 "$(attempts "$lag")"
a_re 'log: found on the second try' 'offsite ok: .* listed with the same size on attempt 2$' "$(log_of lag)"

heading '18. the listing never shows the archive'
reset "$never"; run never
a_eq 'exit code' 'rc=1' "$(rc_of never)"
a_eq 'mails delivered' 1 "$(delivered "$never")"
a_re 'log: the upload answered 200, the listing did not confirm it' "offsite FAILED: the upload of $GOOD answered 200, but the listing at http://127.0.0.1:$never/backups does not show it with $SIZE bytes after 6 attempts: \[\]\. Alert mail" "$(log_of never)"
first_mail "$never"
a_has 'mail: the upload went, the listing did not confirm it' "<code>$GOOD</code> arşivi yüklendi ama depo listesi onu $SIZE baytla göstermedi (6 deneme)."

printf '\n%d checks passed, %d failed\n' "$pass" "$failed"
[ "$failed" -eq 0 ]
