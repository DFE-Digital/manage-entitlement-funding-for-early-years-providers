#!/usr/bin/env bash
# Starts the API and web app from the build output, runs the local E2E scenarios against them, then stops the apps.
set -euo pipefail

configuration="${1:-Debug}"

if [ ! -f .devcontainer/.env ]; then
  echo "Missing .devcontainer/.env; run just deps-up or initialize the devcontainer first." >&2
  exit 1
fi
# shellcheck source=/dev/null
source .devcontainer/.env
: "${MSSQL_SA_PASSWORD:?The local SQL Server password is missing}"
export ConnectionStrings__Funding="${ConnectionStrings__Funding:-Server=localhost;Database=Funding;User ID=sa;Password=$MSSQL_SA_PASSWORD;Encrypt=True;TrustServerCertificate=True}"
if [ "${GITHUB_ACTIONS:-}" = true ]; then
  echo "::add-mask::$MSSQL_SA_PASSWORD"
  echo "::add-mask::$ConnectionStrings__Funding"
fi
export SSL_CERT_DIR="$HOME/.aspnet/dev-certs/trust:/usr/lib/ssl/certs:$PWD/.devcontainer/certs${SSL_CERT_DIR:+:$SSL_CERT_DIR}"

just migrations update "$configuration" --no-build

logs="$(mktemp -d)"
pids=()

cleanup() {
  for pid in "${pids[@]}"; do
    kill "$pid" 2>/dev/null || true
  done
  wait 2>/dev/null || true
  rm -rf "$logs"
}
trap cleanup EXIT

wait_for() {
  local name="$1" url="$2"
  for _ in {1..60}; do
    if curl --silent --output /dev/null "$url"; then
      return 0
    fi
    sleep 2
  done
  echo "::error::$name did not start; log follows." >&2
  cat "$logs/$name.log" >&2
  return 1
}

for name in Api Web; do
  dotnet run --no-build --no-restore --configuration "$configuration" --project "src/Dfe.ManageEntitlementFunding.$name" --launch-profile https \
    > "$logs/$name.log" 2>&1 &
  pids+=("$!")
done

wait_for Api https://localhost:7168/
wait_for Web https://localhost:7191/

(cd tests/Dfe.ManageEntitlementFunding.Tests.E2e && dotnet test --configuration "$configuration" --no-build --no-restore --filter-not-trait "Category=deployed-identity")
