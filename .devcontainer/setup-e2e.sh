#!/usr/bin/env bash
set -euo pipefail

configuration="${1:-Debug}"

if ! command -v certutil >/dev/null; then
  sudo -A apt-get update
  sudo -A apt-get install -y --no-install-recommends libnss3-tools
fi

# Chromium on Linux uses the NSS store rather than the .NET trust store.
nssdb="sql:${HOME}/.pki/nssdb"
mkdir -p "${HOME}/.pki/nssdb"
[ -f "${HOME}/.pki/nssdb/cert9.db" ] || certutil -d "${nssdb}" -N --empty-password
dev_cert="$(mktemp)"
trap 'rm -f "$dev_cert"' EXIT
dotnet dev-certs https --export-path "${dev_cert}" --format Pem
certutil -d "${nssdb}" -A -t "P,," -n aspnet-dev-cert -i "${dev_cert}"
certutil -d "${nssdb}" -A -t "P,," -n mock-oidc -i .devcontainer/certs/mock-oidc.crt

pwsh -File "artifacts/bin/Dfe.ManageEntitlementFunding.Tests.E2e/${configuration,,}/playwright.ps1" install --with-deps chromium
