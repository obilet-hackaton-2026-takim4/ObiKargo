#!/usr/bin/env bash
# Regenerates docs/api/openapi.json from the API and the TypeScript types of both React apps.
# Needs no database: the API is started with migrations and seeding switched off.
# Run it after every change to a controller or DTO and commit the result with that change.
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
port="${OPENAPI_EXPORT_PORT:-8099}"
log="$(mktemp)"

dotnet build "$root/api/src/ObiKargo.Api" -c Debug --nologo -v quiet

# Production hides Swagger and the contract (C13), so the export boots the same environment with the document
# switched back on; the app itself is never exposed and migrations and seeding stay off.
ASPNETCORE_ENVIRONMENT=Production \
ASPNETCORE_URLS="http://127.0.0.1:$port" \
Jwt__SigningKey="contract-export-only-key-32-bytes-minimum" \
Database__AutoMigrate=false Database__Seed=false Simulation__Enabled=false \
OpenApi__Enabled=true \
  dotnet run --project "$root/api/src/ObiKargo.Api" --no-build --no-launch-profile >"$log" 2>&1 &
pid=$!
trap 'kill "$pid" 2>/dev/null || true; rm -f "$log"' EXIT

for _ in $(seq 1 40); do
  if curl -fsS -o /dev/null "http://127.0.0.1:$port/health" 2>/dev/null; then break; fi
  if ! kill -0 "$pid" 2>/dev/null; then echo "API failed to start:" >&2; cat "$log" >&2; exit 1; fi
  sleep 0.5
done

mkdir -p "$root/docs/api"
curl -fsS "http://127.0.0.1:$port/openapi/v1.json" | python3 -m json.tool --no-ensure-ascii >"$root/docs/api/openapi.json"
echo "Wrote docs/api/openapi.json"

for app in web admin; do
  if [ -d "$root/$app/node_modules" ]; then
    (cd "$root/$app" && npm run --silent gen:api)
    echo "Wrote $app/src/api/schema.d.ts"
  else
    echo "Skipped $app (run 'npm ci' in $app first)"
  fi
done
