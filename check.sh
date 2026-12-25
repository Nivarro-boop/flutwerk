#!/bin/bash
# Typprüfung, Tests und Balancing-Lauf nebeneinander: bash check.sh [Tage]
cd "$(dirname "$0")"; L=node_modules/.chk; mkdir -p $L
(node node_modules/typescript/bin/tsc --noEmit > $L/tsc 2>&1; echo "tsc $?" >> $L/tsc) &
(timeout 90 node node_modules/vitest/vitest.mjs run > $L/vt 2>&1) &
(node node_modules/vite/bin/vite.js build --ssr tests/balance.ts --outDir node_modules/.bal --logLevel error > $L/b0 2>&1; timeout 60 node node_modules/.bal/balance.*js ${1:-120} > $L/bal 2>&1) & wait
head -30 $L/tsc; tail -45 $L/vt; cat $L/b0 $L/bal
