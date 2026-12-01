#!/usr/bin/env bash
# Shared settings and helpers for the demo scripts (sourced, not run).
# Ports: API 5299 (dotnet), web client 5173 (Vite). MailHog (:1025 / :8025) is never touched here.

DEMO_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
ROOT="$(cd "$DEMO_DIR/../.." && pwd)"
BACKEND="$ROOT/code/SAWP.Backend"
WEB="$ROOT/code/sawp-frontend"
API_PORT=5299
WEB_PORT=5173
LOG_DIR="${SAWP_LOG_DIR:-$HOME/.cache/sawp-demo}"
FAKETIME_LIB="${SAWP_FAKETIME_LIB:-$HOME/.local/share/sawp-faketime/root/usr/lib/x86_64-linux-gnu/faketime/libfaketimeMT.so.1}"
CHROME="${SAWP_CHROME:-/home/aika/programs/chromiums/chrome_linux_1422160/chrome}"
mkdir -p "$LOG_DIR"

# PIDs listening on a TCP port (empty when none).
listener_pids() { lsof -tiTCP:"$1" -sTCP:LISTEN 2>/dev/null || true; }

# Demo clock: school date (Vietnam) and the time of day. Override with SAWP_FAKE_DATE=YYYY-MM-DD.
FAKE_DATE="${SAWP_FAKE_DATE:-2026-12-01}"

# Offset in seconds (signed) that moves the libfaketime clock to FAKE_DATE at HH:MM school time (Vietnam, UTC+7).
faketime_offset() {
  TARGET="$1" DATE="$FAKE_DATE" python3 - <<'PY'
import os, datetime as d
vn = d.timezone(d.timedelta(hours=7))
now = d.datetime.now(vn)
y, mo, da = map(int, os.environ['DATE'].split('-'))
h, m = map(int, os.environ['TARGET'].split(':'))
target = d.datetime(y, mo, da, h, m, tzinfo=vn)
print('%+d' % int((target - now).total_seconds()))
PY
}

# Fails unless the libfaketime library unpacked by tests/system/scripts/install-faketime.sh exists.
require_faketime() {
  [ -f "$FAKETIME_LIB" ] || { echo "libfaketime missing ($FAKETIME_LIB): run tests/system/scripts/install-faketime.sh" >&2; exit 1; }
}

# Connection string: env ConnectionStrings__DefaultConnection, else appsettings.Local.json, else appsettings.Development.json.
connection_string() {
  if [ -n "${ConnectionStrings__DefaultConnection:-}" ]; then echo "$ConnectionStrings__DefaultConnection"; return; fi
  local f cs
  for f in "$BACKEND/API/appsettings.Local.json" "$BACKEND/API/appsettings.Development.json"; do
    [ -f "$f" ] || continue
    cs="$(python3 -c 'import json,sys; print(json.load(open(sys.argv[1], encoding="utf-8-sig")).get("ConnectionStrings", {}).get("DefaultConnection", ""))' "$f")"
    if [ -n "$cs" ]; then echo "$cs"; return; fi
  done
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
