#!/usr/bin/env bash
# Validates the Compose files the way the server uses them. CI runs this on every PR.
#
#   docker-compose.yml          local development: resolves with no .env thanks to development defaults
#   docker-compose.server.yml   server: no defaults, loopback-only ports, cloudflared connector
#
# Needs docker compose (2.24+ for the !override tag) and jq. No Docker daemon is required.
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
base="$root/docker-compose.yml"
server="$root/docker-compose.server.yml"
server_files=(-f "$base" -f "$server")

# Dummy values: what matters is that the server file demands them, not what they are.
secrets=(
  MSSQL_SA_PASSWORD=secret-sa
  JWT_SIGNING_KEY=secret-jwt
  SEED_SITE_ADMIN_PASSWORD=secret-site
  SEED_COMPANY_USER_PASSWORD=secret-company
  TUNNEL_TOKEN=secret-tunnel
)

fail() { echo "FAIL: $*" >&2; exit 1; }

# 1. The local development file alone must still resolve without any .env.
docker compose -f "$base" --profile full config --quiet \
  || fail "docker-compose.yml no longer resolves on its own"

# 2. The server file must refuse to start when any single secret is missing, and name it.
for missing in "${!secrets[@]}"; do
  name="${secrets[$missing]%%=*}"
  partial=()
  for i in "${!secrets[@]}"; do
    [ "$i" -eq "$missing" ] || partial+=("${secrets[$i]}")
  done
  if error="$(env "${partial[@]}" docker compose "${server_files[@]}" --profile full config --quiet 2>&1)"; then
    fail "the server stack started without $name"
  fi
  grep -q "$name" <<<"$error" \
    || fail "a missing $name is not reported. compose said: $error"
done

# 3. With every secret present the server stack has the shape the tunnel setup depends on:
#    the connector is there, the API runs in Production with the given key, nothing listens off loopback,
#    and the database is the ARM-native engine (SQL Server itself does not run under qemu emulation).
config="$(env "${secrets[@]}" docker compose "${server_files[@]}" --profile full config --format json)"
jq -e '
  (.services | has("cloudflared"))
  and (.services.cloudflared.environment.TUNNEL_TOKEN == "secret-tunnel")
  and (.services.api.environment.ASPNETCORE_ENVIRONMENT == "Production")
  and (.services.api.environment.Jwt__SigningKey == "secret-jwt")
  and ([.services[] | .ports[]? | select(.host_ip != "127.0.0.1")] | length == 0)
  and (.services.db.image == "mcr.microsoft.com/azure-sql-edge:latest")
  and (.services.db.platform == null)
  and (.services.db.healthcheck.test | join(" ") | contains("/dev/tcp/127.0.0.1/1433"))
' <<<"$config" >/dev/null \
  || fail "the server stack is not 'connector + Production API + loopback-only ports + ARM-native db'. Inspect it with: docker compose -f docker-compose.yml -f docker-compose.server.yml --profile full config"

echo "OK: compose files are valid"
