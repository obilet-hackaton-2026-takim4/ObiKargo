#!/usr/bin/env bash
# Cold backup of the live database volume. Runs from cron on the server; see docs/deploy/canli-ortam.md.
#
# The database image ships no sqlcmd, and a file copy of running database files is not consistent, so the
# stack is stopped for the few seconds the archive takes and started again afterwards, whatever happens
# in between.
#
#   backup-db.sh               take a backup now
#   KEEP_DAYS=7 backup-db.sh   keep one week of backups (default: 14)
#   NIGHTLY=1 backup-db.sh     the cron run: after success, also write $BACKUP_DIR/nightly.stamp
set -euo pipefail

app_dir="${APP_DIR:-$HOME/ObiKargo}"
backup_dir="${BACKUP_DIR:-$HOME/obikargo-backups}"
keep_days="${KEEP_DAYS:-14}"
image="${ARCHIVE_IMAGE:-alpine:3.20}"
# How long to wait for a clean stop before Docker ends the containers (seconds).
stop_timeout="${STOP_TIMEOUT:-20}"
# Always ask for the host's own architecture: a stale image of another architecture may be cached locally.
platform="linux/$(dpkg --print-architecture 2>/dev/null || uname -m)"

cd "$app_dir"
test -f docker-compose.yml || { echo "ERROR: $app_dir/docker-compose.yml is missing; is this the deploy directory?" >&2; exit 1; }
mkdir -p "$backup_dir"
chmod 700 "$backup_dir"

db_container="$(docker compose ps -q db)"
[ -n "$db_container" ] || { echo "ERROR: the db container was not found." >&2; exit 1; }
volume="$(docker inspect "$db_container" --format '{{range .Mounts}}{{if eq .Destination "/var/opt/mssql"}}{{.Name}}{{end}}{{end}}')"
[ -n "$volume" ] || { echo "ERROR: the data volume of the db container was not found." >&2; exit 1; }

stack_restarted=no
start_stack() {
  if docker compose --progress quiet --profile full up -d >/dev/null 2>&1; then
    stack_restarted=yes
  else
    echo "ERROR: the stack could not be started again; do it by hand: cd $app_dir && docker compose --profile full up -d" >&2
  fi
}
trap start_stack EXIT

started=$(date +%s)
file="$backup_dir/obikargo-db-$(date -u +%Y%m%dT%H%M%SZ).tar.gz"

# The database container does not exit on SIGTERM within a minute, so waiting longer only prolongs the outage.
# Docker ends it after the timeout and SQL Server recovers from its transaction log on the next start, exactly as
# after a power cut (measured on the server: healthy again 12 s later, same row counts).
docker compose --progress quiet stop -t "$stop_timeout" api db >/dev/null 2>&1
stopped=$(date +%s)
docker run --rm -q --platform "$platform" -v "$volume":/data:ro -v "$backup_dir":/backup "$image" tar -C /data -czf "/backup/$(basename "$file")" .
archived=$(date +%s)

# An archive that is empty or unreadable is worse than no archive: check it before keeping it.
size="$(wc -c < "$file" | tr -d ' ')"
entries="$(docker run --rm -q --platform "$platform" -v "$backup_dir":/backup:ro "$image" sh -c "tar -tzf '/backup/$(basename "$file")' | wc -l")"
if [ "$size" -lt 1000000 ] || [ "$entries" -lt 5 ]; then
  rm -f "$file"
  echo "ERROR: the archive is not usable (size=$size bytes, entries=$entries); it was removed." >&2
  exit 1
fi

start_stack
trap - EXIT

# The nightly run leaves a stamp for backup-offsite.sh, which judges freshness by that stamp, not by the
# newest archive's mtime: a run by hand (no NIGHTLY=1) writes no stamp and cannot make a missed night look
# like a passed one. Only a finished run writes it: archive validated, stack back up. The write is atomic
# (to a temporary name, then renamed), so a reader never sees half of it.
if [ "${NIGHTLY:-0}" = 1 ] && [ "$stack_restarted" = yes ]; then
  stamp_tmp="$backup_dir/nightly.stamp.$$"
  printf '%s\n' "$(date -u '+%Y-%m-%dT%H:%M:%SZ')" > "$stamp_tmp" && mv "$stamp_tmp" "$backup_dir/nightly.stamp"
fi

find "$backup_dir" -name 'obikargo-db-*.tar.gz' -mtime +"$keep_days" -delete
echo "$(date -u '+%Y-%m-%dT%H:%M:%SZ') backup ok: $(basename "$file"), $((size / 1048576)) MB, $entries entries, $(( $(date +%s) - started )) s of downtime (stop $((stopped - started)) s, archive $((archived - stopped)) s), kept $keep_days days"
