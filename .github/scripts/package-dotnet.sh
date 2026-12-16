#!/usr/bin/env bash
set -euo pipefail

: "${GITHUB_SHA:?GITHUB_SHA is required}"
: "${GITHUB_RUN_ID:?GITHUB_RUN_ID is required}"
: "${GITHUB_RUN_ATTEMPT:?GITHUB_RUN_ATTEMPT is required}"

package_dir="$(mktemp -d)"
trap 'rm -rf "$package_dir"' EXIT

# Snapshot the tested application assemblies before any packaging tools run.
for name in Api Web; do
  sha256sum artifacts/bin/Dfe.ManageEntitlementFunding."$name"/release/Dfe.ManageEntitlementFunding.*.dll
done > "$package_dir/tested-assemblies.sha256"

for name in Api Web; do
  project="Dfe.ManageEntitlementFunding.$name"
  dotnet publish "src/$project" --configuration Release --no-build --no-restore \
    --output "$package_dir/$name"

  for assembly in "$package_dir/$name"/Dfe.ManageEntitlementFunding.*.dll; do
    cmp "artifacts/bin/$project/release/$(basename "$assembly")" "$assembly"
  done
  (cd "$package_dir/$name" && zip -qr "../$name.zip" .)
done

dotnet tool restore
dotnet ef migrations bundle \
  --project src/Dfe.ManageEntitlementFunding.Api \
  --configuration Release --no-build \
  --self-contained --target-runtime linux-x64 --output "$package_dir/efbundle"

# EF builds separate migration-host dependencies; the tested outputs must stay unchanged.
sha256sum --check "$package_dir/tested-assemblies.sha256"

output=artifacts/deployment
mkdir -p "$output"
cp "$package_dir/Api.zip" "$package_dir/Web.zip" "$package_dir/efbundle" "$output/"

jq -n \
  --arg commit "$GITHUB_SHA" \
  --arg run_id "$GITHUB_RUN_ID" \
  --arg run_attempt "$GITHUB_RUN_ATTEMPT" \
  '{commit: $commit, run_id: $run_id, run_attempt: $run_attempt, configuration: "Release"}' \
  > "$output/build-metadata.json"

(cd "$output" && sha256sum Api.zip Web.zip efbundle build-metadata.json > SHA256SUMS)
