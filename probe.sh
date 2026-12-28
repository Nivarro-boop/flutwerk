#!/bin/bash
# Automatischer Probelauf der Desktop-Version: bash probe.sh bench|play
cd "$(dirname "$0")"; W="$(cygpath -w "$PWD/node_modules/.chk")"
FLUTWERK_CITY="$W\\big.json" FLUTWERK_TEST="$W\\$1.json" timeout 85 node_modules/electron/dist/electron.exe . 2>&1 | grep -v -e '^$' -e 'Security' -e 'security' -e command_buffer | head -${2:-60}
