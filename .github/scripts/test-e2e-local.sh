#!/usr/bin/env bash
# Starts the API and web app from the build output, runs the local E2E scenarios against them, then stops the apps.
set -euo pipefail

logs="$(mktemp -d)"
pids=()

cleanup() {
  for pid in "${pids[@]}"; do
    kill "$pid" 2>/dev/null || true
  done
  wait 2>/dev/null || true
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
  dotnet run --no-build --project "src/Dfe.ManageEntitlementFunding.$name" --launch-profile https \
    > "$logs/$name.log" 2>&1 &
  pids+=("$!")
done

wait_for Api https://localhost:7168/
wait_for Web https://localhost:7191/

(cd tests/Dfe.ManageEntitlementFunding.Tests.E2e && dotnet test --no-build --filter-not-trait "Category=deployed-identity")
