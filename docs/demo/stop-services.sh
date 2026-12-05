#!/usr/bin/env bash
# Stops the API (dotnet, port 5299) and the Vite web client (port 5173). MailHog is left running.
# Usage: docs/demo/stop-services.sh
set -euo pipefail
source "$(dirname "${BASH_SOURCE[0]}")/common.sh"

stop_port "API (dotnet)" "$API_PORT"
stop_port "Web client (vite)" "$WEB_PORT"
