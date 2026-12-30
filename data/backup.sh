#!/bin/sh
# Makes a backup every night in /backups and deletes the ones older than BACKUP_KEEP_DAYS.
# "backup.sh now" makes one backup straight away.
# Connects with the usual PGHOST, PGUSER, PGPASSWORD and PGDATABASE.
set -eu
folder=/backups
keep_days=${BACKUP_KEEP_DAYS:-30}
time=${BACKUP_TIME:-03:00}

# Every step returns on failure, so old backups are only deleted after a good new one.
backup() {
  file="$folder/ledenportaal-$(date +%Y%m%d-%H%M%S).dump"
  umask 077
  pg_dump --format=custom --file="$file.tmp" || { rm -f "$file.tmp"; return 1; }
  pg_restore --list "$file.tmp" > /dev/null || { rm -f "$file.tmp"; return 1; }
  chown "$(stat -c %u:%g "$folder")" "$file.tmp" || return 1  # belongs to whoever owns the folder on the NAS
  mv "$file.tmp" "$file" || return 1
  find "$folder" -name 'ledenportaal-*.dump' -mtime "+$keep_days" -delete
  # Shown to admins on the start page.
  psql --no-psqlrc --quiet --command "
    INSERT INTO settings (key, value) VALUES ('last_backup_at', to_char(now() AT TIME ZONE 'UTC', 'YYYY-MM-DD\"T\"HH24:MI:SS\"Z\"'))
    ON CONFLICT (key) DO UPDATE SET value = EXCLUDED.value" || return 1
  echo "$(date '+%Y-%m-%d %H:%M') Backup made: $(basename "$file") ($(du -h "$file" | cut -f 1))"
}

if [ "${1:-}" = "now" ]; then
  backup
  exit
fi

echo "A backup is made every night at $time and kept for $keep_days days."
while true; do
  now=$(date +%s)
  next=$(date -d "$time" +%s)
  [ "$next" -gt "$now" ] || next=$((next + 86400))
  sleep $((next - now))
  backup || echo "$(date '+%Y-%m-%d %H:%M') BACKUP FAILED. The next attempt is tomorrow at $time." >&2
done
