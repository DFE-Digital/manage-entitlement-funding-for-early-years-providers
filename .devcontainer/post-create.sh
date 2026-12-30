#!/usr/bin/env bash
set -euo pipefail

just init

# Chromium on Linux trusts the NSS store rather than the .NET dev cert, so the E2E tests need these imported.
nssdb="sql:${HOME}/.pki/nssdb"
mkdir -p "${HOME}/.pki/nssdb"
[ -f "${HOME}/.pki/nssdb/cert9.db" ] || certutil -d "${nssdb}" -N --empty-password
dev_cert="$(mktemp)"
dotnet dev-certs https --export-path "${dev_cert}" --format Pem
certutil -d "${nssdb}" -A -t "P,," -n aspnet-dev-cert -i "${dev_cert}"
rm -f "${dev_cert}"
certutil -d "${nssdb}" -A -t "P,," -n mock-oidc -i .devcontainer/certs/mock-oidc.crt

just migrations update

dotnet build tests/Dfe.ManageEntitlementFunding.Tests.E2e/Dfe.ManageEntitlementFunding.Tests.E2e.csproj
pwsh -File artifacts/bin/Dfe.ManageEntitlementFunding.Tests.E2e/debug/playwright.ps1 install --with-deps chromium
