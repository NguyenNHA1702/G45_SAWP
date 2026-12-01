#!/usr/bin/env bash
# Fresh demo environment: stops the API and Vite, drops SAWP_DB, then starts the API (migrations + demo seed)
# and Vite, then runs the full demo seeder (seed_demo_via_api.py). The school clock is moved through the dev
# clock endpoint (/api/dev/clock), not by faking the OS time. MailHog is not touched.
#
# Usage: scripts/demo/start-fresh.sh [HH:MM|real] [-y]
#   HH:MM  school time (Vietnam) on SAWP_FAKE_DATE (default 2026-12-01) the clock is set to after startup (default 07:30)
#   real   keep the real clock (the seeder then ends on 07:30 of the same date)
#   -y     do not ask before dropping the database
set -euo pipefail
source "$(dirname "$0")/common.sh"

TIME="07:30"; ASSUME_YES=0
for arg in "$@"; do
  case "$arg" in
    -y) ASSUME_YES=1 ;;
    real) TIME="real" ;;
    *) TIME="$arg" ;;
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

"$DEMO_DIR/stop-services.sh"

echo "Dropping database $DB ..."
"$SQLCMD" -S "$SERVER" -U "$USER" -P "$PWD" -C -Q "IF DB_ID('$DB') IS NOT NULL BEGIN ALTER DATABASE [$DB] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [$DB]; END"
rm -f "$ROOT/tests/system/results/.date-cursor"

echo "Starting the API (real OS clock) ..."
SAWP_LOG_DIR="$LOG_DIR" "$ROOT/tests/system/scripts/start-api.sh"

echo "Seeding the demo data through the API (school days 2026-10-05 .. 2026-11-30) ..."
python3 "$DEMO_DIR/seed_demo_via_api.py" --api "http://localhost:$API_PORT/api" \
  --demo-time "${FAKE_DATE}T$( [ "$TIME" = "real" ] && echo "07:30" || echo "$TIME" ):00" \
  || { echo "Seeding failed, see the output above." >&2; exit 1; }

echo "Starting the web client (vite) on :$WEB_PORT ..."
(
  cd "$WEB"
  nohup npm run dev -- --host localhost --port "$WEB_PORT" >"$LOG_DIR/vite.log" 2>&1 &
)
for _ in $(seq 1 60); do
  curl -fs -o /dev/null "http://localhost:$WEB_PORT/login" && break
  sleep 1
done
curl -fs -o /dev/null "http://localhost:$WEB_PORT/login" && echo "Web client ready: http://localhost:$WEB_PORT/login" \
  || { echo "Web client did not come up, see $LOG_DIR/vite.log" >&2; exit 1; }
echo "API:  http://localhost:$API_PORT/swagger/index.html   (log: $LOG_DIR/sawp-api.log)"
echo "Logs: $LOG_DIR"
echo "Clock: GET/POST/DELETE http://localhost:$API_PORT/api/dev/clock (POST {\"schoolTime\":\"2026-12-01T08:10:00\"}, DELETE resets)"
