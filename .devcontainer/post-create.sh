#!/usr/bin/env bash
set -euo pipefail

just restore

just migrations update

dotnet build tests/Dfe.ManageEntitlementFunding.Tests.E2e/Dfe.ManageEntitlementFunding.Tests.E2e.csproj
just setup-e2e
