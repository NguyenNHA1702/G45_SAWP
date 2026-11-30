#!/usr/bin/env bash
# Drops the SAWP database to get a fresh one. Does not start anything: run the API afterwards and it
# migrates and seeds the demo data again.
# Stops only the API (dotnet, port 5299) first, because the database cannot be dropped while it is connected.
# MailHog and Vite are left running.
#
# Usage: scripts/demo/reset-db.sh [-y]
#   -y  do not ask before dropping the database
set -euo pipefail
source "$(dirname "$0")/common.sh"

ASSUME_YES=0
for arg in "$@"; do
  case "$arg" in
    -y) ASSUME_YES=1 ;;
    *) echo "unknown argument: $arg (usage: reset-db.sh [-y])" >&2; exit 1 ;;
  esac
done

CS="$(connection_string)"
[ -n "$CS" ] || { echo "No connection string: create $BACKEND/API/appsettings.Local.json (see the demo guide, section 0.1)." >&2; exit 1; }
IFS=$'\t' read -r SERVER DB USER PWD < <(parse_connection_string "$CS")
SQLCMD="${SQLCMD:-$(command -v sqlcmd || echo /opt/mssql-tools18/bin/sqlcmd)}"

if [ "$ASSUME_YES" -ne 1 ]; then
  read -r -p "This drops database '$DB' on $SERVER and all its data. Type 'yes' to continue: " answer </dev/tty
  [ "$answer" = "yes" ] || { echo "Aborted."; exit 1; }
fi

PIDS="$(listener_pids "$API_PORT")"
if [ -n "$PIDS" ]; then
  echo "Stopping the API on :$API_PORT (pid $PIDS) ..."
  kill $PIDS 2>/dev/null || true
  for _ in $(seq 1 10); do [ -z "$(listener_pids "$API_PORT")" ] && break; sleep 1; done
  [ -z "$(listener_pids "$API_PORT")" ] || { kill -9 $(listener_pids "$API_PORT") 2>/dev/null || true; sleep 1; }
else
  echo "API is not running on :$API_PORT"
fi

echo "Dropping database $DB on $SERVER ..."
"$SQLCMD" -S "$SERVER" -U "$USER" -P "$PWD" -C -Q "IF DB_ID('$DB') IS NOT NULL BEGIN ALTER DATABASE [$DB] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [$DB]; END"
rm -f "$ROOT/tests/system/results/.date-cursor"
echo "Done. Start the API to migrate and seed a fresh database."
