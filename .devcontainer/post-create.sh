#!/usr/bin/env bash
set -euo pipefail

just init

just migrations update
