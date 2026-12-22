#!/usr/bin/env bash
# Drops the SAWP database to get a fresh one. Does not start anything: run the API afterwards and it
# migrates and creates the demo accounts again. For the full demo data use start-fresh.sh instead.
# Stops only the API (dotnet, port 5299) first, because the database cannot be dropped while it is connected.
# MailHog and Vite are left running.
#
# Usage: docs/demo/reset-db.sh [-y]
#   -y  do not ask before dropping the database
set -euo pipefail
source "$(dirname "${BASH_SOURCE[0]}")/common.sh"

ASSUME_YES=0
for arg in "$@"; do
  case "$arg" in
    -y) ASSUME_YES=1 ;;
    *) echo "unknown argument: $arg (usage: reset-db.sh [-y])" >&2; exit 1 ;;
  esac
done

confirm_drop "$ASSUME_YES"

stop_port "API (dotnet)" "$API_PORT"
drop_database
echo "Done. Start the API to migrate and create the demo accounts; run seed_demo_via_api.py for the full demo data."
