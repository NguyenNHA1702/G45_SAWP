#!/usr/bin/env bash
# Stops the API (dotnet, port 5299) and the Vite web client (port 5173). MailHog is left running.
# Usage: scripts/demo/stop-services.sh
set -euo pipefail
source "$(dirname "$0")/common.sh"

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

stop_port "API (dotnet)" "$API_PORT"
stop_port "Web client (vite)" "$WEB_PORT"
