#!/bin/sh
# Puts a backup back: restore.sh ledenportaal-20270115-030000.dump
# Stop the app, api and backup services first, and start everything again afterwards.
# The current database isn't deleted but renamed to <name>_old, in case you picked the wrong backup.
set -eu
file="/backups/${1:?Which backup? Give the file name.}"
database=$PGDATABASE
[ -f "$file" ] || { echo "Not found: $file" >&2; ls /backups >&2; exit 1; }

query() { psql --no-psqlrc --quiet --set ON_ERROR_STOP=1 --dbname postgres "$@"; }

echo "Restoring $1 ..."
dropdb --if-exists --maintenance-db=postgres "${database}_restore" 2> /dev/null
createdb --maintenance-db=postgres "${database}_restore"
pg_restore --exit-on-error --no-owner --no-privileges --dbname "${database}_restore" "$file"

query --command "DROP DATABASE IF EXISTS ${database}_old" 2> /dev/null
query --command "ALTER DATABASE $database RENAME TO ${database}_old"
query --command "ALTER DATABASE ${database}_restore RENAME TO $database"
echo "Done. Start everything again. The previous database is kept as ${database}_old until the next restore."

# Whoever was removed after this backup was made, is back now.
removed=$(query --dbname "${database}_old" --tuples-only --no-align --command "SELECT string_agg(member_id::text, ',') FROM audit_log WHERE action = 'removed'" 2> /dev/null) || true
if [ -n "$removed" ]; then
  back=$(query --dbname "$database" --tuples-only --no-align --command "SELECT id || ' ' || first_name || ' ' || last_name FROM members WHERE id IN ($removed) ORDER BY id")
  [ -z "$back" ] || printf '\nIMPORTANT: these members had asked to be removed. Remove them again in the portal:\n%s\n' "$back"
fi
