#!/usr/bin/env bash
# O3 — restore a backup made by scripts/backup.sh. THIS REPLACES THE CURRENT DATA.
#
#   docker compose stop api
#   docker compose run --rm -v "$PWD/backups:/backups" -v "$PWD/scripts:/scripts" --entrypoint bash backup \
#     /scripts/restore.sh /backups/awakenfit-2026-12-07T03-00-00Z.dump
#   docker compose start api
#
# Uses PGHOST/PGDATABASE/PGUSER/PGPASSWORD (or DATABASE_URL) like backup.sh.
set -euo pipefail
file="${1:?usage: restore.sh <file.dump>}"
[[ -f "$file" ]] || { echo "no such file: $file" >&2; exit 1; }
pg_restore --list "$file" > /dev/null
echo "Restoring $file — existing tables will be dropped and recreated."
read -r -p "Type RESTORE to continue: " answer
[[ "$answer" == "RESTORE" ]] || { echo "cancelled"; exit 1; }
if [[ -n "${DATABASE_URL:-}" ]]; then
  pg_restore --clean --if-exists --no-owner --no-privileges --single-transaction --dbname="$DATABASE_URL" "$file"
else
  pg_restore --clean --if-exists --no-owner --no-privileges --single-transaction --dbname="${PGDATABASE:-awakenfit}" "$file"
fi
echo "Restore finished. Start the API again; it applies any newer migrations on startup."
