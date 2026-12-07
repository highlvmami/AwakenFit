#!/usr/bin/env bash
# O3 — PostgreSQL backup: one compressed custom-format dump per day, older ones removed after BACKUP_KEEP_DAYS (14).
#
#   scripts/backup.sh            take one backup now (uses PGHOST/PGPORT/PGDATABASE/PGUSER/PGPASSWORD or DATABASE_URL)
#   scripts/backup.sh --loop     run forever, one backup a day at BACKUP_TIME (HH:MM, container time) — used by docker-compose
set -euo pipefail

DIR="${BACKUP_DIR:-/backups}"
KEEP="${BACKUP_KEEP_DAYS:-14}"
AT="${BACKUP_TIME:-03:00}"

backup_once() {
  mkdir -p "$DIR"
  local stamp file
  stamp="$(date -u +%Y-%m-%dT%H-%M-%SZ)"
  file="$DIR/awakenfit-$stamp.dump"
  echo "[backup] writing $file"
  if [[ -n "${DATABASE_URL:-}" ]]; then
    pg_dump --format=custom --compress=9 --no-owner --no-privileges --file="$file.part" "$DATABASE_URL"
  else
    pg_dump --format=custom --compress=9 --no-owner --no-privileges --file="$file.part"
  fi
  # A half-written file never looks like a good backup.
  mv "$file.part" "$file"
  pg_restore --list "$file" > /dev/null   # fails loudly when the dump is unreadable
  find "$DIR" -maxdepth 1 -name 'awakenfit-*.dump' -mtime +"$((KEEP - 1))" -print -delete
  echo "[backup] done ($(du -h "$file" | cut -f1)), keeping $KEEP days"
}

if [[ "${1:-}" != "--loop" ]]; then
  backup_once
  exit 0
fi

echo "[backup] daily at $AT, keeping $KEEP days"
# Take one right away if today's is missing (fresh install, container restart).
if ! find "$DIR" -maxdepth 1 -name "awakenfit-$(date -u +%Y-%m-%d)*.dump" 2>/dev/null | grep -q .; then backup_once || echo "[backup] FAILED"; fi
while true; do
  now=$(date +%s)
  next=$(date -d "today $AT" +%s)
  (( next <= now )) && next=$(date -d "tomorrow $AT" +%s)
  sleep $((next - now))
  backup_once || echo "[backup] FAILED"
done
