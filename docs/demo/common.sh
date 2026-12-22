#!/usr/bin/env bash
# Shared settings and helpers for the demo scripts (sourced, not run).
# Everything is resolved from the repository root (the folder that holds SAWP.Backend/ and sawp-frontend/),
# found from this file's own location, so the scripts work from any checkout and any current directory.
# Ports: API 5299 (dotnet), web client 5173 (Vite). MailHog (:1025 / :8025) is never touched here.

DEMO_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
ROOT="$(cd "$DEMO_DIR/../.." && pwd)"
BACKEND="$ROOT/SAWP.Backend"
API_DIR="$BACKEND/API"
WEB="$ROOT/sawp-frontend"
API_PORT=5299
WEB_PORT=5173
LOG_DIR="${SAWP_LOG_DIR:-${XDG_CACHE_HOME:-$HOME/.cache}/sawp-demo}"
# School date (Vietnam) the demo clock is set to. Override with SAWP_FAKE_DATE=YYYY-MM-DD.
FAKE_DATE="${SAWP_FAKE_DATE:-2026-12-01}"
mkdir -p "$LOG_DIR"

die() { echo "ERROR: $*" >&2; exit 1; }

# Fails with a detailed message unless the repository layout the scripts rely on is present.
check_layout() {
  local missing=()
  [ -d "$API_DIR" ] || missing+=("$API_DIR")
  [ -d "$WEB" ] || missing+=("$WEB")
  [ ${#missing[@]} -eq 0 ] && return 0
  {
    echo "ERROR: the repository layout was not found."
    echo "  Script location : $DEMO_DIR"
    echo "  Running from    : $(pwd)"
    echo "  Repository root : $ROOT  (two levels above the script folder)"
    echo "  Missing         : ${missing[*]}"
    echo "  Expected layout :"
    echo "    <repo>/SAWP.Backend/API/            (API.csproj, appsettings*.json)"
    echo "    <repo>/sawp-frontend/"
    echo "    <repo>/docs/demo/                   (these scripts)"
    echo "  How to fix      : run the scripts from a full checkout and keep them in docs/demo/;"
    echo "                    do not copy them elsewhere (use a symlink if you need a shortcut)."
  } >&2
  exit 1
}

# Prints the reason the connection string is missing and how to fix it, then exits.
explain_missing_config() {
  local f
  {
    echo "ERROR: no connection string found."
    echo "  Running from        : $(pwd)"
    echo "  Repository root     : $ROOT"
    echo "  Looked for (in order):"
    echo "    1. environment variable ConnectionStrings__DefaultConnection  -> not set"
    for f in appsettings.Local.json appsettings.Development.json; do
      if [ -f "$API_DIR/$f" ]; then
        echo "    - $API_DIR/$f  -> found, but has no ConnectionStrings:DefaultConnection value"
      else
        echo "    - $API_DIR/$f  -> not found"
      fi
    done
    echo "  Expected layout     : <repo>/SAWP.Backend/API/appsettings.Local.json  (git-ignored, one per developer)"
    echo "  How to fix (any one):"
    echo "    a) cp \"$API_DIR/appsettings.Local.example.json\" \"$API_DIR/appsettings.Local.json\""
    echo "       then edit ConnectionStrings:DefaultConnection to match your SQL Server."
    echo "    b) export ConnectionStrings__DefaultConnection='Server=localhost,1433;Database=SAWP_DB;User Id=sa;Password=...;TrustServerCertificate=True;'"
    echo "    c) put the connection string in $API_DIR/appsettings.Development.json"
  } >&2
  exit 1
}

# Connection string: env ConnectionStrings__DefaultConnection, else appsettings.Local.json, else appsettings.Development.json.
# Exits with a detailed message when none provides it.
connection_string() {
  check_layout
  if [ -n "${ConnectionStrings__DefaultConnection:-}" ]; then echo "$ConnectionStrings__DefaultConnection"; return; fi
  local f cs
  for f in "$API_DIR/appsettings.Local.json" "$API_DIR/appsettings.Development.json"; do
    [ -f "$f" ] || continue
    cs="$(python3 -c 'import json,sys; print(json.load(open(sys.argv[1], encoding="utf-8-sig")).get("ConnectionStrings", {}).get("DefaultConnection", ""))' "$f")" \
      || die "cannot parse $f as JSON"
    if [ -n "$cs" ]; then echo "$cs"; return; fi
  done
  explain_missing_config
}

# Prints "server<TAB>database<TAB>user<TAB>password" from the connection string.
parse_connection_string() {
  python3 -c '
import sys
parts = {}
for kv in sys.argv[1].split(";"):
    if "=" in kv:
        k, v = kv.split("=", 1)
        parts[k.strip().lower()] = v.strip()
server = parts.get("server") or parts.get("data source") or ""
db = parts.get("database") or parts.get("initial catalog") or ""
user = parts.get("user id") or parts.get("uid") or parts.get("user") or ""
pwd = parts.get("password") or parts.get("pwd") or ""
print("\t".join([server, db, user, pwd]))
' "$1"
}

# Finds sqlcmd (SQLCMD env, PATH, or the default mssql-tools locations); fails with install hints.
find_sqlcmd() {
  local c
  if [ -n "${SQLCMD:-}" ]; then echo "$SQLCMD"; return; fi
  for c in sqlcmd /opt/mssql-tools18/bin/sqlcmd /opt/mssql-tools/bin/sqlcmd; do
    if command -v "$c" >/dev/null 2>&1; then command -v "$c"; return; fi
  done
  die "sqlcmd not found. Install the SQL Server command-line tools (mssql-tools18) or set SQLCMD=/path/to/sqlcmd."
}

# Drops the database named in the connection string. Uses Windows authentication (-E) when it has no user id.
drop_database() {
  local cs server db user pwd sqlcmd auth=()
  cs="$(connection_string)"
  IFS=$'\t' read -r server db user pwd < <(parse_connection_string "$cs")
  [ -n "$server" ] && [ -n "$db" ] || die "connection string has no Server or Database: $cs"
  sqlcmd="$(find_sqlcmd)"
  if [ -n "$user" ]; then auth=(-U "$user" -P "$pwd"); else auth=(-E); fi
  echo "Dropping database $db on $server ..."
  "$sqlcmd" -S "$server" "${auth[@]}" -C \
    -Q "IF DB_ID('$db') IS NOT NULL BEGIN ALTER DATABASE [$db] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [$db]; END"
}

# Asks before dropping the database. $1 = 1 skips the question.
confirm_drop() {
  local cs server db user pwd answer
  [ "$1" -eq 1 ] && return 0
  cs="$(connection_string)"
  IFS=$'\t' read -r server db user pwd < <(parse_connection_string "$cs")
  read -r -p "This drops database '$db' on $server and all its data. Type 'yes' to continue: " answer </dev/tty
  [ "$answer" = "yes" ] || { echo "Aborted."; exit 1; }
}

# PIDs listening on a TCP port (empty when none).
listener_pids() {
  if command -v lsof >/dev/null 2>&1; then
    lsof -tiTCP:"$1" -sTCP:LISTEN 2>/dev/null || true
  elif command -v ss >/dev/null 2>&1; then
    ss -ltnp "sport = :$1" 2>/dev/null | sed -nE 's/.*pid=([0-9]+).*/\1/p' | sort -u
  else
    die "need lsof or ss to find the process listening on port $1."
  fi
}

# Stops whatever listens on a port: SIGTERM, then SIGKILL after 10 s.
stop_port() {
  local name="$1" port="$2" pids
  pids="$(listener_pids "$port")"
  if [ -z "$pids" ]; then echo "$name: nothing listening on :$port"; return; fi
  echo "$name: stopping pid(s) $pids on :$port"
  kill $pids 2>/dev/null || true
  for _ in $(seq 1 10); do
    [ -z "$(listener_pids "$port")" ] && { echo "$name: stopped"; return; }
    sleep 1
  done
  echo "$name: still running after 10 s, killing with SIGKILL"
  kill -9 $(listener_pids "$port") 2>/dev/null || true
}

# Builds the API and starts it in Development on $API_PORT (real OS clock), waits until swagger answers.
start_api() {
  local dll log="$LOG_DIR/sawp-api.log"
  command -v dotnet >/dev/null 2>&1 || die "dotnet SDK not found (.NET 8 is required)."
  echo "Building the API ..."
  ( cd "$BACKEND" && dotnet build API/API.csproj -v q -nologo >/dev/null ) || die "dotnet build failed (run it by hand in $BACKEND for details)."
  dll="$(ls "$API_DIR"/bin/Debug/net*/API.dll 2>/dev/null | head -1)"
  [ -n "$dll" ] || die "API.dll not found under $API_DIR/bin/Debug after the build."
  # Without a log line per SQL query the seeding is faster and the log stays small. The name of this setting has dots,
  # which only `env` accepts in a variable name.
  ( cd "$API_DIR" && ASPNETCORE_ENVIRONMENT=Development ASPNETCORE_URLS="http://localhost:$API_PORT" \
      nohup env "Logging__LogLevel__Microsoft.EntityFrameworkCore.Database.Command=Warning" \
      dotnet "$dll" >"$log" 2>&1 & )
  for _ in $(seq 1 90); do
    curl -fs -o /dev/null "http://localhost:$API_PORT/swagger/index.html" && { echo "API ready (log: $log)"; return; }
    sleep 2
  done
  die "API did not come up, see $log"
}
