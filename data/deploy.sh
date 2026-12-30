#!/bin/sh
# Brings the database up to date with the SQL files in this folder.
#
#   schema/     structure: each file runs once, in order. Never edit one that has run: add a new file.
#   reference/  fixed lists: a file runs again whenever it changed.
#   testdata/   fictional club: runs once, and only with LOAD_TESTDATA=true on a database without members.
#
# Connects with the usual PGHOST, PGUSER, PGPASSWORD and PGDATABASE.
# API_DB_PASSWORD is the password for the limited account that the API uses.
set -eu
cd "$(dirname "$0")"

query() { psql --no-psqlrc --quiet --tuples-only --no-align --set ON_ERROR_STOP=1 "$@"; }

checksum() { sha256sum "$1" | cut -d ' ' -f 1; }

deployed_checksum() { query --command "SELECT checksum FROM deployed_files WHERE path = '$1'"; }

# Runs a file and records it in one transaction, so a file that fails leaves nothing behind.
run_file() {
  echo "  $1"
  query --single-transaction --file "$1" --command "
    INSERT INTO deployed_files (path, checksum) VALUES ('$1', '$(checksum "$1")')
    ON CONFLICT (path) DO UPDATE SET checksum = EXCLUDED.checksum, deployed_at = now()" > /dev/null
}

query <<'SQL'
SET client_min_messages = warning;
CREATE TABLE IF NOT EXISTS deployed_files (
    path        text        PRIMARY KEY,
    checksum    text        NOT NULL,
    deployed_at timestamptz NOT NULL DEFAULT now()
);
SQL

echo "Structure:"
for file in schema/*.sql; do
  known=$(deployed_checksum "$file")
  if [ -z "$known" ]; then
    run_file "$file"
  elif [ "$known" != "$(checksum "$file")" ]; then
    echo "STOPPED: $file was changed after it had run. Undo that change and put the new change in a new file." >&2
    exit 1
  fi
done

echo "Fixed lists:"
for file in reference/*.sql; do
  [ "$(deployed_checksum "$file")" = "$(checksum "$file")" ] || run_file "$file"
done

if [ "${LOAD_TESTDATA:-false}" = "true" ]; then
  echo "Test data:"
  for file in testdata/*.sql; do
    [ -z "$(deployed_checksum "$file")" ] || continue
    if [ "$(query --command "SELECT count(*) FROM members")" != "0" ]; then
      echo "STOPPED: this database already has members, so $file wasn't loaded. Set LOAD_TESTDATA=false." >&2
      exit 1
    fi
    run_file "$file"
  done
fi

# The API can read and change data, but can't change the structure or read other databases.
query --set api_password="${API_DB_PASSWORD:?Set API_DB_PASSWORD}" <<'SQL'
SELECT 'CREATE ROLE ledenportaal_api LOGIN' WHERE NOT EXISTS (SELECT FROM pg_roles WHERE rolname = 'ledenportaal_api') \gexec
ALTER ROLE ledenportaal_api PASSWORD :'api_password';
GRANT USAGE ON SCHEMA public TO ledenportaal_api;
GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA public TO ledenportaal_api;
REVOKE ALL ON deployed_files FROM ledenportaal_api;
REVOKE UPDATE ON audit_log FROM ledenportaal_api;
SQL

echo "The database is up to date."
