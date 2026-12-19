# Demo seeder: direct IPv4 connection, proxy settings ignored

- **Written:** 18/12/2026, 12:15 UTC; moved to its own branch `fix/demo-seeder-direct-ipv4` (from `main` after pull
  request #121) on 19/12/2026.
- This note describes the app on that day. Where it disagrees with the code or with `srs-overrides.md`, they win.

## Problem

`docs/demo/seed_demo_via_api.py` (run by `docs/demo/start-fresh.sh`) sent its requests with `urllib.request.urlopen`,
which uses the proxy settings of the shell (`HTTP_PROXY`, `HTTPS_PROXY`, `ALL_PROXY`). On a computer with a proxy set,
the requests to the local API went to the proxy and failed. And `localhost` can resolve to the IPv6 address `::1`
first, which an API listening only on IPv4 does not answer.

## Decision

The seeder always talks to the API directly over IPv4 (18/12/2026).

## What changed

- `ipv4_address_url` replaces the host name of `--api` with its IPv4 address: `http://localhost:5299/api` becomes
  `http://127.0.0.1:5299/api`. An IPv4 address is kept.
- All requests go through `DIRECT_OPENER`, a urllib opener with an empty proxy handler, so no proxy setting is used.
- The script prints the address it uses: "API: http://127.0.0.1:5299/api (direct IPv4 connection, proxy settings
  ignored)".

## How it was tested

With `HTTP_PROXY` set to an address that does not answer and no `NO_PROXY`, a plain `urllib` request to a local test
server failed (it went to the proxy), while the seeder's client reached the same server at 127.0.0.1 and read its
answer.

On this branch (19/12/2026) the same check passed again, and the script compiles.
